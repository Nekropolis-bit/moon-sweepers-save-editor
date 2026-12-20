using System.Collections;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using MoonSweeperEditor.Core;

namespace MoonSweeperEditor;

public sealed record BackupItem(string Path, string Name, string When, string Size, bool Complete)
{
    public string Badge => Loc.T(Complete ? "BackupFull" : "BackupOld");
    public string Accent => Complete ? GameArt.Green : GameArt.Gold;
    public string Icon => Complete ? "backup" : "warning";
}

public partial class MainWindow : Window
{
    const decimal MaxBalance = 1_000_000_000_000m;

    readonly AppSettings settings = AppSettings.Load();
    readonly DispatcherTimer gameTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    SaveStore store;

    readonly ObservableCollection<WalletRow> walletRows = [];
    readonly ObservableCollection<StatRow> statRows = [];
    readonly ObservableCollection<ToolRow> toolRows = [];
    readonly ObservableCollection<NodeRow> nodeRows = [];
    readonly ObservableCollection<CanisterRow> canisterRows = [];
    readonly ObservableCollection<HotbarSlotRow> hotbarRows = [];
    readonly ObservableCollection<VehicleRow> vehicleRows = [];
    readonly ObservableCollection<ObjectRow> objectRows = [];
    ResearchBoard? research;
    IReadOnlyList<ResearchRow> ResearchRows => research?.Rows ?? [];
    ResearchRow? shownProject;
    // The same rows in titled groups, as the pages show them.
    List<SectionVm> toolSections = [], nodeSections = [], researchSections = [];
    readonly OverviewVm overview = new();
    readonly AchievementsVm achievements = new();

    SaveSlot? current;
    bool loading, dirty, gameRunning, gameChecked, closeConfirmed;

    // Avalonia raises TextChanged after the fact (posted), so a balance shown by the editor itself is recognised by its text.
    string? balanceShown;

    /// <summary>Choices for the hotbar slots ("" = empty).</summary>
    public ObservableCollection<Choice> ToolChoices { get; } = [];

    static CultureInfo Culture => Loc.Instance.Culture;

    public MainWindow()
    {
        var language = App.LanguageOverride switch
        {
            "de" => UiLanguage.German,
            "en" => UiLanguage.English,
            _ => settings.ResolveLanguage(),
        };
        Loc.Instance.SetLanguage(language);
        ApplyCulture();
        store = new SaveStore(App.ResolveRoot(settings));

        InitializeComponent();

        WalletItems.ItemsSource = walletRows;
        StatItems.ItemsSource = statRows;
        HotbarItems.ItemsSource = hotbarRows;
        VehicleItems.ItemsSource = vehicleRows;
        OverviewPage.DataContext = WorldCard.DataContext = overview;
        AchievementsPage.DataContext = achievements;
        VersionText.Text = "SAVEGAME EDITOR · v" + typeof(App).Assembly.GetName().Version?.ToString(3);
        TreeAllLevel.ItemsSource = Enumerable.Range(0, GameData.Nodes.Max(n => n.Max) + 1).ToList();
        TreeAllLevel.SelectedItem = 5;

        Row.AnyChanged += () =>
        {
            MarkDirty();
            UpdateCanisterSummary();
            UpdateObjectSummary();
            HotbarChanged();
            QueueOverview();
        };
        Opened += (_, _) =>
        {
            ApplyLanguageVisuals();
            CheckGame();
            LoadSlots(null);
            if (App.SnapshotDir is { } dir) Dispatcher.UIThread.Post(() => _ = Snapshot(dir), DispatcherPriority.Background);
        };
        Closing += Window_Closing;
        gameTimer.Tick += (_, _) => CheckGame();
        gameTimer.Start();
    }

    // ---------------------------------------------------------------- language

    static void ApplyCulture()
    {
        CultureInfo.CurrentCulture = Culture;
        CultureInfo.CurrentUICulture = Culture;
        CultureInfo.DefaultThreadCurrentCulture = Culture;
    }

    void LanguageGerman_Click(object? sender, RoutedEventArgs e) => ChangeLanguage(UiLanguage.German);
    void LanguageEnglish_Click(object? sender, RoutedEventArgs e) => ChangeLanguage(UiLanguage.English);

    void ChangeLanguage(UiLanguage language)
    {
        if (language == Loc.Instance.Language) return;

        // Keep the typed balance: parse it in the old format, show it in the new one.
        bool hadBalance = TryGetBalance(out decimal balance, out _);

        Loc.Instance.SetLanguage(language);
        if (App.SnapshotDir is null)
        {
            settings.Language = AppSettings.Code(language);
            settings.Save();
        }
        ApplyCulture();

        bool wasLoading = loading;
        loading = true;
        Row.Frozen = true;
        try
        {
            if (hadBalance && current?.CanEdit == true) ShowBalance(balance);

            // Choice / KindChoice names are computed, so the lists get new instances.
            var equipped = EquippedBox.SelectedItem as Choice;
            var choices = ToolChoices.Select(c => c.Id).ToList();
            ToolChoices.Clear();
            foreach (string id in choices) ToolChoices.Add(new Choice(id));
            EquippedBox.ItemsSource = ToolChoices.Where(c => c.Id != "").ToList();
            EquippedBox.SelectedItem = equipped is null ? null : new Choice(equipped.Id);

            int filter = CanisterFilter.SelectedIndex;
            CanisterFilter.ItemsSource = (CanisterFilter.ItemsSource as IEnumerable<KindChoice>)?.Select(k => new KindChoice(k.KindKey, k.Count)).ToList();
            CanisterFilter.SelectedIndex = filter;
            int objectFilter = ObjectFilter.SelectedIndex;
            ObjectFilter.ItemsSource = (ObjectFilter.ItemsSource as IEnumerable<ObjectKindChoice>)?.Select(k => new ObjectKindChoice(k.Kind, k.Count)).ToList();
            ObjectFilter.SelectedIndex = objectFilter;

            if (SelectedSlotBox.ItemsSource is not null)
            {
                int index = SelectedSlotBox.SelectedIndex;
                SelectedSlotBox.ItemsSource = SlotLabels(hotbarRows.Count);
                SelectedSlotBox.SelectedIndex = index;
            }

            // Rebuilding the item containers re-creates their bindings with the new culture and texts.
            foreach (var rows in new IEnumerable<Row>[] { walletRows, statRows, toolRows, nodeRows, canisterRows, hotbarRows, vehicleRows, vehicleRows.SelectMany(v => v.Upgrades), objectRows, ResearchRows, toolSections, nodeSections, researchSections })
                foreach (var row in rows) row.RaiseAll();
            foreach (var items in new ItemsControl[] { WalletItems, StatItems, ToolItems, NodeItems, ResearchStages, HotbarItems, VehicleItems, CanisterItems, ObjectItems, SlotList })
            {
                var selected = (items as SelectingItemsControl)?.SelectedItem;
                IEnumerable? source = items.ItemsSource;
                items.ItemsSource = null;
                items.ItemsSource = source;
                if (items is SelectingItemsControl s) s.SelectedItem = selected;
            }

            achievements.Refresh();
            ShowHeader(current);
            UpdateOverview();
            if (current?.Data is { } data)
            {
                InfoBox.Text = BuildInfo(current, data);
                VehiclesNone.Text = Text.Of(data.VehiclesUnread ? "VehiclesUnread" : "VehiclesNone");
            }
            FillDifficulty((DifficultyBox.SelectedItem as DifficultyChoice)?.Level);
            RefreshBackups();
            UpdateCanisterSummary();
            UpdateObjectSummary();
            ApplyLanguageVisuals();
            if (current is not null)
                SetStatus(dirty ? Text.Of("Unsaved") : Text.Of("SlotLoaded", current.Title), dirty ? StatusKind.Warn : StatusKind.Neutral);
        }
        finally
        {
            Row.Frozen = false;
            loading = wasLoading;
        }
    }

    void ApplyLanguageVisuals()
    {
        bool german = Loc.Instance.Language == UiLanguage.German;
        FlagDe.Classes.Set("active", german);
        FlagEn.Classes.Set("active", !german);
        ToolTip.SetTip(FlagDe, Text.Of("LanguageGerman"));
        ToolTip.SetTip(FlagEn, Text.Of("LanguageEnglish"));

        foreach (var button in QuickAmounts.Children.OfType<Button>())
        {
            string tag = (string)button.Tag!;
            bool set = tag.StartsWith('=');
            decimal value = decimal.Parse(set ? tag[1..] : tag, CultureInfo.InvariantCulture);
            button.Content = value switch
            {
                1_000_000 when !set => Text.Of("AddMillion"),
                10_000_000 when !set => Text.Of("AddTenMillion"),
                _ => (set ? "= " : "+ ") + value.ToString("N0", Culture),
            };
        }
    }

    static List<string> SlotLabels(int count) => Enumerable.Range(1, count).Select(n => Text.Of("HotbarSlot", n)).ToList();

    // ---------------------------------------------------------------- slots

    void LoadSlots(string? selectName)
    {
        loading = true;
        try
        {
            var slots = store.LoadSlots();
            SlotList.ItemsSource = slots;
            var pick = slots.FirstOrDefault(s => s.Key == selectName) ?? slots.FirstOrDefault(s => s.CanEdit) ?? slots.FirstOrDefault();
            SlotList.SelectedItem = pick;
            ShowSlot(pick);
            if (pick is null)
            {
                HeaderPath.Text = App.ShowPath(store.SessionsDir);
                SetStatus(Text.Of("NoSavesFoundHint"), StatusKind.Error);
            }
        }
        finally { loading = false; }
    }

    async void SlotList_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (loading || SlotList.SelectedItem is not SaveSlot slot || slot == current) return;
        if (dirty)
        {
            loading = true;
            SlotList.SelectedItem = current;
            loading = false;
            if (!await ConfirmDiscard()) return;
            loading = true;
            SlotList.SelectedItem = slot;
            loading = false;
        }
        loading = true;
        try { ShowSlot(slot); }
        finally { loading = false; }
    }

    void ShowHeader(SaveSlot? slot)
    {
        HeaderPath.Text = App.ShowPath(slot?.SessionPath ?? slot?.SlotDir);
    }

    void ShowSlot(SaveSlot? slot)
    {
        bool wasLoading = loading;
        loading = true;
        try
        {
            current = slot;
            walletRows.Clear(); statRows.Clear(); toolRows.Clear(); nodeRows.Clear();
            canisterRows.Clear(); hotbarRows.Clear(); vehicleRows.Clear(); objectRows.Clear(); research = null; ToolChoices.Clear();
            toolSections = nodeSections = researchSections = [];
            ShowSections();
            CanisterItems.ItemsSource = null;
            ObjectItems.ItemsSource = null;
            balanceShown = BalanceBox.Text = ""; BalanceError.Text = ""; InfoBox.Text = "";
            BackupList.ItemsSource = null;
            dirty = false;
            ShowHeader(slot);
            UpdateOverview();

            if (slot is null)
            {
                // Achievements do not need a save.
                EnableTabs(false, backups: false);
                Tabs.IsEnabled = true;
                Tabs.SelectedItem = AchievementsTab;
                return;
            }
            RefreshBackups();

            if (!slot.CanEdit || slot.Data is not { } data)
            {
                // Backups stay reachable: a broken save is exactly when they are needed.
                bool hasBackups = store.ListBackups(slot).Count > 0;
                EnableTabs(false, hasBackups);
                Tabs.IsEnabled = true;
                if (Tabs.SelectedItem != AchievementsTab) Tabs.SelectedItem = hasBackups ? BackupsTab : AchievementsTab;
                SetStatus(Text.Of(hasBackups ? "OnlyBackups" : "CannotEdit", slot.Error ?? ""), StatusKind.Error);
                return;
            }

            FillMoney(data);
            FillTree(data);
            FillTools(data);
            FillResearch(data);
            FillVehicles(data);
            FillObjects(data);
            FillCanisters(data);
            InfoBox.Text = BuildInfo(slot, data);
            ShowSections();
            UpdateOverview();

            EnableTabs(true);
            Tabs.IsEnabled = true;
            SetStatus(Text.Of("SlotLoaded", slot.Title), StatusKind.Neutral);
        }
        finally
        {
            loading = wasLoading;
            UpdateButtons();
        }
    }

    void EnableTabs(bool all, bool backups = true)
    {
        foreach (var tab in Tabs.Items.OfType<TabItem>()) tab.IsEnabled = all || tab == AchievementsTab || (backups && tab == BackupsTab);
    }

    static T? Pick<T>(List<T> list, Func<T, string> owner) where T : class =>
        list.FirstOrDefault(x => owner(x) == "local") ?? list.FirstOrDefault();

    void FillMoney(SessionData data)
    {
        ShowBalance(data.Team?.Dollars ?? 0);
        foreach (var w in data.Wallet) walletRows.Add(new WalletRow(w));
        foreach (var s in data.Stats) statRows.Add(new StatRow(s));
        StatsMissing.IsVisible = data.Stats.Count == 0;
    }

    void FillTools(SessionData data)
    {
        var levels = Pick(data.ToolLevels, l => l.Owner);
        var bar = Pick(data.Hotbars, h => h.Owner);

        var known = GameData.Tools.Where(t => data.IsModern || !t.IsNew).ToList();
        var withLevel = data.ToolLevels.SelectMany(s => s.Levels).Select(l => l.Id).ToHashSet();
        foreach (string id in data.Inventories.SelectMany(i => i.Tools).Select(t => t.Id).Concat(withLevel).Distinct().ToList())
            if (known.All(k => k.Id != id)) known.Add(new ToolInfo(id, id, id, withLevel.Contains(id), false));

        foreach (var t in known)
        {
            var row = new ToolRow { Id = t.Id, Upgradable = t.Upgradable, AlwaysOwned = t.AlwaysOwned };
            row.InitState(t.AlwaysOwned || data.OwnsTool(t.Id), data.ToolContainerLevel(t.Id));
            toolRows.Add(row);
        }
        toolSections = SectionVm.Group(toolRows, GameArt.ToolSections, r => GameArt.ToolSection(r.Id), r => (r.Owned ? 1 : 0, 1));

        ToolChoices.Add(new Choice(""));
        foreach (var r in toolRows) ToolChoices.Add(new Choice(r.Id));

        EquippedBox.ItemsSource = ToolChoices.Where(c => c.Id != "").ToList();
        EquippedBox.SelectedItem = levels is null ? null : new Choice(levels.Equipped);
        EquippedBox.IsEnabled = levels is not null;

        if (bar is not null)
        {
            for (int i = 0; i < bar.Slots.Count; i++) hotbarRows.Add(new HotbarSlotRow(i, bar.Slots[i], hotbarRows, nodeRows.FirstOrDefault(n => n.Id == "gear.belt")));
            SelectedSlotBox.ItemsSource = SlotLabels(bar.Slots.Count);
            SelectedSlotBox.SelectedIndex = Math.Clamp(bar.Selected, 0, Math.Max(0, bar.Slots.Count - 1));
        }
        else SelectedSlotBox.ItemsSource = null;
        SelectedSlotBox.IsEnabled = bar is not null;

        // Containers of the hotbar were created before ToolChoices was filled; rebuild them.
        HotbarItems.ItemsSource = null;
        HotbarItems.ItemsSource = hotbarRows;
    }

    void FillTree(SessionData data)
    {
        var known = GameData.Nodes.Where(n => data.IsModern || !n.IsNew).ToList();
        foreach (var n in data.Trees.SelectMany(t => t.Nodes).Where(n => !ResearchState.IsResearchNode(n.Id))) // research has its own tab
            if (known.All(k => k.Id != n.Id)) known.Add(new NodeInfo(n.Id, "CatMod", n.Id, n.Id, GameData.NodeMax(n.Id)));

        foreach (var n in known)
        {
            var row = new NodeRow { Id = n.Id, CategoryKey = n.Category };
            row.InitLevel(data.NodeLevel(n.Id));
            nodeRows.Add(row);
        }
        nodeSections = SectionVm.Group(nodeRows, GameArt.NodeSections, r => r.IsMod ? "CatMod" : r.CategoryKey, r => r.IsMod ? (0, 0) : (Math.Min(r.Level, r.Max), r.Max));
    }

    void FillResearch(SessionData data)
    {
        research = data.Research is { Enabled: true } state ? new ResearchBoard(state, nodeRows) { RaiseUpgrades = ResearchUpgrades.IsChecked == true } : null;
        shownProject = null;
        researchSections = SectionVm.Group(ResearchRows, GameArt.ResearchSections, r => r.MaterialKey, r => (r.Done ? 1 : 0, 1));
        bool usable = research is not null;
        ResearchNone.Text = usable ? "" : Text.Of(data.ResearchUnread ? "ResearchUnread" : data.IsModern ? "ResearchOpen" : "ResearchOld");
        ResearchNoneCard.IsVisible = !usable;
        ResearchButtons.IsVisible = usable;
        ResearchBody.IsVisible = usable;
        QuickResearch.IsEnabled = usable;
        FillDifficulty(usable ? data.Difficulty : null);
    }

    void FillDifficulty(byte? level)
    {
        DifficultyBox.ItemsSource = level is null ? null : new byte[] { 1, 0, 2 }.Select(l => new DifficultyChoice(l)).ToList();
        DifficultyBox.SelectedItem = level is { } l ? new DifficultyChoice(l) : null;
        DifficultyBox.IsEnabled = level is not null;
    }

    // ---------------------------------------------------------------- overview

    /// <summary>Puts the groups on their pages.</summary>
    void ShowSections()
    {
        ToolItems.ItemsSource = toolSections;
        NodeItems.ItemsSource = nodeSections;
        ResearchStages.ItemsSource = researchSections;
        // Start where there is still something to do.
        ResearchStages.SelectedItem = researchSections.FirstOrDefault(s => s.Fraction < 1) ?? researchSections.FirstOrDefault();
        ShowStage();
    }

    bool overviewQueued;

    /// <summary>Bulk edits change many rows at once; the key figures are recalculated once afterwards.</summary>
    void QueueOverview()
    {
        if (overviewQueued) return;
        overviewQueued = true;
        Dispatcher.UIThread.Post(() => { overviewQueued = false; UpdateOverview(); }, DispatcherPriority.Background);
    }

    void UpdateOverview()
    {
        var o = overview;
        var data = current?.Data;
        o.World = current?.Title ?? Text.Of("NoSlot");
        o.Badge = current?.Badge ?? "–";
        o.BadgeAccent = current?.BadgeAccent ?? GameArt.Grey;
        o.Difficulty = (DifficultyBox.SelectedItem as DifficultyChoice)?.Name ?? "";
        o.LastPlayed = Text.Of("OvLastPlayed", current?.LastPlayedText ?? "–");
        o.PlayTime = current?.PlayTimeText ?? "–";
        o.Money = current?.CanEdit == true && TryGetBalance(out decimal balance, out _) ? Format.Money(balance) : current?.BalanceText ?? "–";
        o.Cleaned = current?.Cleaned ?? 0;
        // Rounded down, so that 100 % really means finished.
        o.CleanedText = data is { RegionTotal: > 0 } ? (Math.Floor(o.Cleaned * 10000) / 10000).ToString("P2", Culture) : "–";
        o.Regions = data is { RegionTotal: > 0 } ? Text.Of("OvRegions", current!.RegionsText, data.RegionTotal.ToString("N0", Culture)) : "";

        static double Share(int done, int of) => of == 0 ? 0 : (double)done / of;
        int projects = ResearchRows.Count, researched = ResearchRows.Count(r => r.Done);
        o.Research = Share(researched, projects);
        o.ResearchText = projects == 0 ? "–" : $"{researched} / {projects}";
        var nodes = nodeRows.Where(n => !n.IsMod).ToList();
        int level = nodes.Sum(n => Math.Min(n.Level, n.Max)), levels = nodes.Sum(n => n.Max);
        o.Upgrades = Share(level, levels);
        o.UpgradesText = levels == 0 ? "–" : $"{level} / {levels}";
        var tools = toolRows.Where(t => !t.IsMod).ToList();
        o.Tools = Share(tools.Count(t => t.Owned), tools.Count);
        o.ToolsText = tools.Count == 0 ? "–" : $"{tools.Count(t => t.Owned)} / {tools.Count}";
        o.Vehicles = data is null ? "–" : vehicleRows.Count(v => !v.Delete).ToString("N0", Culture);
        o.Objects = data is null ? "–" : objectRows.Count(r => !r.Delete).ToString("N0", Culture);
        o.Launched = statRows.Count > 0 ? statRows[^1].Value.ToString("N0", Culture) + " kg" : "–";
        o.Storage = data is null ? "–" : canisterRows.Sum(c => c.Amount).ToString("N0", Culture) + " kg";
        o.StorageHint = data is null ? "" : Text.Of("OvStorageHint", canisterRows.Sum(c => c.Capacity).ToString("N0", Culture));
        o.State = current is null ? "–" : Text.Of(dirty ? "Unsaved" : "OvAllSaved");
        o.StateAccent = current is null ? GameArt.Grey : dirty ? GameArt.Gold : GameArt.Green;
        o.RaiseAll();

        ResearchRing.Fraction = o.Research;
        ResearchSummary.Text = projects == 0 ? "" : Text.Of("ResearchSummary", researched, projects);
        TreeRing.Fraction = o.Upgrades;
        TreeSummary.Text = o.UpgradesText;
        foreach (var s in toolSections.Concat(nodeSections).Concat(researchSections)) s.RaiseAll();
    }

    void FillVehicles(SessionData data)
    {
        foreach (var v in data.Vehicles) vehicleRows.Add(new VehicleRow(v));
        VehiclesNone.Text = Text.Of(data.VehiclesUnread ? "VehiclesUnread" : "VehiclesNone");
        VehiclesNone.IsVisible = vehicleRows.Count == 0;
        VehiclesMaxAllButton.IsEnabled = QuickVehicles.IsEnabled = vehicleRows.Any(v => v.HasUpgrades);
    }

    void FillObjects(SessionData data)
    {
        // Removable kinds first, then by kind; within a kind in save order.
        foreach (var row in data.Objects.Select(o => new ObjectRow(o, data.CanRemoveObjects)).OrderBy(r => !r.CanDelete).ThenBy(r => r.Kind))
            objectRows.Add(row);
        var kinds = new List<ObjectKindChoice> { new(null, objectRows.Count) };
        kinds.AddRange(objectRows.GroupBy(r => r.Kind).OrderByDescending(g => g.Count()).Select(g => new ObjectKindChoice(g.Key, g.Count())));
        ObjectFilter.ItemsSource = kinds;
        ObjectFilter.SelectedIndex = 0;
        ApplyObjectFilter();
    }

    void FillCanisters(SessionData data)
    {
        foreach (var c in data.Canisters) canisterRows.Add(new CanisterRow(c));
        var kinds = new List<KindChoice> { new("", canisterRows.Count) };
        kinds.AddRange(canisterRows.GroupBy(r => r.KindKey).Select(g => new KindChoice(g.Key, g.Count())));
        CanisterFilter.ItemsSource = kinds;
        CanisterFilter.SelectedIndex = 0;
        ApplyCanisterFilter();
    }

    static string BuildInfo(SaveSlot slot, SessionData data)
    {
        var sb = new StringBuilder();
        void Line(string key, object value) => sb.AppendLine($"{Text.Of(key) + ":",-24}{value}");
        Line("InfoSlotDir", App.ShowPath(slot.SlotDir));
        sb.AppendLine($"{"session.moon:",-24}{App.ShowPath(slot.SessionPath)}");
        Line("InfoAccount", App.ShowPath(Path.GetFileName(Path.GetDirectoryName(slot.SessionPath)) ?? ""));
        Line("InfoSize", $"{data.Raw.Length.ToString("N0", Culture)} {Text.Of("Bytes")}");
        sb.AppendLine($"{"SHA256:",-24}{MoonContainer.Hash(data.Raw)}");
        Line("InfoBlock", $"0x{data.Start:X} – 0x{data.End:X} ({(data.End - data.Start).ToString("N0", Culture)} {Text.Of("Bytes")})");
        Line("InfoStats", data.Stats.Count);
        Line("InfoAccounts", data.Wallet.Count);
        Line("InfoPiles", data.PileCount.ToString("N0", Culture));
        Line("InfoBuildings", data.BuildingCount.ToString("N0", Culture));
        Line("InfoConveyors", data.ConveyorCount.ToString("N0", Culture));
        Line("InfoStorage", data.Canisters.Count.ToString("N0", Culture));
        Line("InfoNodes", data.Trees.Sum(t => t.Nodes.Count));
        if (data.Research is { Enabled: true } research)
            Line("InfoResearch", $"{GameData.Research.Count(p => research.IsDone(p.Id))} / {GameData.Research.Count}");
        Line("InfoVehicles", data.Vehicles.Count);
        Line("InfoObjects", string.Join(", ", data.Objects.GroupBy(o => o.Kind).OrderBy(g => g.Key)
            .Select(g => $"{g.Count()} × {GameData.FindObjectKind(g.Key)?.Name ?? Text.Of("ObjectUnknown", g.Key)}")));
        return sb.ToString();
    }

    void RefreshBackups()
    {
        if (current is null) { BackupList.ItemsSource = null; return; }
        var backups = store.ListBackups(current).Select(dir =>
        {
            string name = Path.GetFileName(dir);
            string when = DateTime.TryParseExact(name, "yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)
                ? t.ToString("G", Culture) : name;
            return new BackupItem(dir, name, when, (store.BackupSize(current, dir) / 1024.0).ToString("N0", Culture) + " KB", SaveStore.IsCompleteBackup(dir));
        }).ToList();
        BackupList.ItemsSource = backups;
        BackupsNone.IsVisible = backups.Count == 0;
    }

    // ---------------------------------------------------------------- state / status

    enum StatusKind { Neutral, Good, Warn, Error }

    void SetStatus(string text, StatusKind kind)
    {
        StatusText.Text = text;
        string key = kind switch { StatusKind.Good => "Good", StatusKind.Warn => "Warn", StatusKind.Error => "Bad", _ => "Muted" };
        var brush = (IBrush)this.FindResource(key)!;
        StatusDot.Fill = brush;
        StatusText.Foreground = kind == StatusKind.Neutral ? (IBrush)this.FindResource("Muted")! : brush;
    }

    void MarkDirty()
    {
        if (loading || current is null) return;
        if (!dirty) SetStatus(Text.Of("Unsaved"), StatusKind.Warn);
        dirty = true;
        UpdateButtons();
        QueueOverview();
    }

    void UpdateButtons()
    {
        SaveButton.IsEnabled = dirty && !gameRunning && current?.CanEdit == true;
        DiscardButton.IsEnabled = dirty;
    }

    void CheckGame()
    {
        bool running = SaveStore.IsGameRunning();
        if (running == gameRunning && gameChecked) return;
        gameChecked = true;
        gameRunning = running;
        GameRunningBanner.IsVisible = running;
        if (!running && !dirty && current is not null) SetStatus(Text.Of("GameClosed"), StatusKind.Good);
        UpdateButtons();
    }

    Task<bool> ConfirmDiscard() => Dialog.Ask(this, Text.Of("DiscardQuestion"), Text.Of("DiscardTitle"));

    async void Window_Closing(object? sender, WindowClosingEventArgs e)
    {
        if (!dirty || closeConfirmed || App.SnapshotDir is not null) return;
        e.Cancel = true;
        if (!await ConfirmDiscard()) return;
        closeConfirmed = true;
        Close();
    }

    // ---------------------------------------------------------------- money

    void BalanceBox_TextChanged(object? sender, TextChangedEventArgs e)
    {
        BalanceError.Text = TryGetBalance(out _, out string? error) || string.IsNullOrEmpty(BalanceBox.Text) ? "" : error;
        if (!loading && BalanceBox.Text != balanceShown) MarkDirty();
    }

    void ShowBalance(decimal value) => balanceShown = BalanceBox.Text = value.ToString("N2", Culture);

    bool TryGetBalance(out decimal value, out string? error)
    {
        error = null;
        if (!Format.TryParseDecimal(BalanceBox.Text ?? "", out value)) { error = Text.Of("ErrNumber"); return false; }
        if (value < 0) { error = Text.Of("ErrNegative"); return false; }
        if (value > MaxBalance) { error = Text.Of("ErrTooLarge", MaxBalance.ToString("N0", Culture)); return false; }
        value = Math.Round(value, 2);
        return true;
    }

    void AddMoney_Click(object? sender, RoutedEventArgs e)
    {
        string tag = (string)((Button)sender!).Tag!;
        decimal now = TryGetBalance(out decimal v, out _) ? v : 0;
        decimal next = tag.StartsWith('=') ? decimal.Parse(tag[1..], CultureInfo.InvariantCulture) : now + decimal.Parse(tag, CultureInfo.InvariantCulture);
        BalanceBox.Text = Math.Clamp(next, 0, MaxBalance).ToString("N2", Culture);
    }

    // ---------------------------------------------------------------- tools

    void UnlockAllTools_Click(object? sender, RoutedEventArgs e)
    {
        foreach (var r in toolRows.Where(r => r.CanToggle && IsGameTool(r))) r.Owned = true;
    }

    void MaxAllTools_Click(object? sender, RoutedEventArgs e)
    {
        foreach (var r in toolRows.Where(r => r.Upgradable && IsGameTool(r))) r.Level = GameData.MaxToolLevel;
    }

    // Bulk buttons only touch the game's own tools and nodes; entries added by mods are changed one by one.
    static bool IsGameTool(ToolRow r) => !r.IsMod;
    static bool IsGameNode(NodeRow r) => !r.IsMod;

    void AnyCombo_SelectionChanged(object? sender, SelectionChangedEventArgs e) => MarkDirty();

    // In the game the tool in hand is always the one in the active slot.
    bool syncingHand;

    void SelectedSlotBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        MarkDirty();
        HandFromSlot();
    }

    void HandFromSlot()
    {
        if (loading || syncingHand || Row.Frozen || hotbarRows.ElementAtOrDefault(SelectedSlotBox.SelectedIndex)?.Tool is not { Length: > 0 } tool) return;
        syncingHand = true;
        EquippedBox.SelectedItem = new Choice(tool);
        syncingHand = false;
    }

    /// <summary>After a change in the hotbar: the active slot follows a tool in hand that was moved to another slot.</summary>
    void HotbarChanged()
    {
        if (loading || syncingHand || Row.Frozen) return;
        if (hotbarRows.ElementAtOrDefault(SelectedSlotBox.SelectedIndex)?.Tool is "" && (EquippedBox.SelectedItem as Choice)?.Id is { Length: > 0 } held
            && hotbarRows.ToList().FindIndex(r => r.Tool == held) is >= 0 and var slot)
        {
            syncingHand = true;
            SelectedSlotBox.SelectedIndex = slot;
            syncingHand = false;
        }
        HandFromSlot();
    }

    void EquippedBox_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        MarkDirty();
        if (loading || syncingHand || Row.Frozen || (EquippedBox.SelectedItem as Choice)?.Id is not { Length: > 0 } tool) return;
        syncingHand = true;
        int slot = hotbarRows.ToList().FindIndex(r => r.Tool == tool);
        if (slot >= 0) SelectedSlotBox.SelectedIndex = slot;
        else if (hotbarRows.ElementAtOrDefault(SelectedSlotBox.SelectedIndex) is { } active) active.Tool = tool;
        syncingHand = false;
    }

    // ---------------------------------------------------------------- tree

    void NodeStep_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: NodeRow row, Tag: string tag }) row.Level += int.Parse(tag, CultureInfo.InvariantCulture);
    }

    void TreeAll_Click(object? sender, RoutedEventArgs e)
    {
        int delta = int.Parse((string)((Button)sender!).Tag!, CultureInfo.InvariantCulture);
        foreach (var r in nodeRows.Where(IsGameNode)) r.Level += delta;
    }

    void TreeSetAll_Click(object? sender, RoutedEventArgs e)
    {
        if (TreeAllLevel.SelectedItem is int level)
            foreach (var r in nodeRows.Where(IsGameNode)) r.Level = level;
    }

    void TreeMax_Click(object? sender, RoutedEventArgs e)
    {
        foreach (var r in nodeRows.Where(IsGameNode)) r.Level = r.Max;
    }

    // ---------------------------------------------------------------- research

    void ResearchStages_SelectionChanged(object? sender, SelectionChangedEventArgs e) => ShowStage();

    /// <summary>Draws the tree of the chosen stage.</summary>
    void ShowStage()
    {
        var rows = (ResearchStages.SelectedItem as SectionVm)?.Rows.Cast<ResearchRow>().ToList() ?? [];
        ResearchLines.Rows = rows;
        ResearchTree.ItemsSource = rows;
        ResearchTree.SelectedItem = shownProject is not null && rows.Contains(shownProject) ? shownProject : rows.FirstOrDefault(r => r.Open) ?? rows.FirstOrDefault();
    }

    void ResearchTree_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (ResearchTree.SelectedItem is not ResearchRow row) return;
        shownProject = row;
        ResearchDetails.DataContext = row;
        ResearchLines.Selected = row;
    }

    /// <summary>Shows a project that may be in another stage.</summary>
    void ResearchJump_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: ResearchRow row }) return;
        shownProject = row;
        ResearchStages.SelectedItem = researchSections.First(s => s.Rows.Contains(row));
        ResearchTree.SelectedItem = row;
    }

    void ResearchToggle_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: ResearchRow row }) research?.Set(row, !row.Done);
    }

    void ResearchBuy_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: ResearchRow row }) ResearchBoard.BuyUpgrades(row);
    }

    void ResearchUpgrades_Click(object? sender, RoutedEventArgs e)
    {
        if (research is not null) research.RaiseUpgrades = ResearchUpgrades.IsChecked == true;
    }

    void ResearchAll_Click(object? sender, RoutedEventArgs e) =>
        research?.SetAll(ResearchRows, (string)((Button)sender!).Tag! == "all");

    /// <summary>Finishes one stage together with everything it builds on.</summary>
    void ResearchStage_Click(object? sender, RoutedEventArgs e) => research?.SetAll(ResearchLines.Rows, true);

    // The details move below the tree when the window is too narrow for both.
    void ResearchBody_SizeChanged(object? sender, SizeChangedEventArgs e)
    {
        bool below = e.NewSize.Width < 900;
        Grid.SetRow(ResearchDetails, below ? 2 : 1);
        Grid.SetColumn(ResearchDetails, below ? 0 : 1);
        Grid.SetColumnSpan(ResearchTreeCard, below ? 2 : 1);
        Grid.SetColumnSpan(ResearchDetails, below ? 2 : 1);
        ResearchDetails.Margin = below ? new Thickness(0, 14, 0, 0) : new Thickness(14, 0, 0, 0);
        ResearchDetails.Width = below ? double.NaN : 310;
    }

    // ---------------------------------------------------------------- quick actions

    void QuickTools_Click(object? sender, RoutedEventArgs e)
    {
        UnlockAllTools_Click(sender, e);
        MaxAllTools_Click(sender, e);
    }

    void QuickStorage_Click(object? sender, RoutedEventArgs e)
    {
        foreach (var r in canisterRows) r.Amount = r.Capacity;
        UpdateCanisterSummary();
    }

    // ---------------------------------------------------------------- vehicles

    void VehicleStep_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: VehicleUpgradeRow row, Tag: string tag }) row.Level += int.Parse(tag, CultureInfo.InvariantCulture);
    }

    void VehicleMax_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: VehicleRow row }) row.MaxAll();
    }

    void VehiclesMaxAll_Click(object? sender, RoutedEventArgs e)
    {
        foreach (var row in vehicleRows) row.MaxAll();
    }

    // ---------------------------------------------------------------- world objects

    IEnumerable<ObjectRow> FilteredObjects
    {
        get
        {
            int? kind = (ObjectFilter.SelectedItem as ObjectKindChoice)?.Kind;
            return kind is not { } k ? objectRows : objectRows.Where(r => r.Kind == k);
        }
    }

    void ObjectFilter_SelectionChanged(object? sender, SelectionChangedEventArgs e) => ApplyObjectFilter();

    void ApplyObjectFilter()
    {
        ObjectItems.ItemsSource = FilteredObjects.ToList();
        UpdateObjectSummary();
    }

    void ObjectBulk_Click(object? sender, RoutedEventArgs e)
    {
        bool mark = (string)((Button)sender!).Tag! == "mark";
        foreach (var r in (mark ? FilteredObjects : objectRows).ToList()) r.Delete = mark;
        UpdateObjectSummary();
    }

    void UpdateObjectSummary()
    {
        if (ObjectSummary is null) return;
        ObjectSummary.Text = Text.Of("ObjectSummary", FilteredObjects.Count(), objectRows.Count(r => r.Delete));
    }

    // ---------------------------------------------------------------- canisters

    IEnumerable<CanisterRow> FilteredCanisters
    {
        get
        {
            string kind = (CanisterFilter.SelectedItem as KindChoice)?.KindKey ?? "";
            return kind.Length == 0 ? canisterRows : canisterRows.Where(r => r.KindKey == kind);
        }
    }

    void CanisterFilter_SelectionChanged(object? sender, SelectionChangedEventArgs e) => ApplyCanisterFilter();

    void ApplyCanisterFilter()
    {
        CanisterItems.ItemsSource = FilteredCanisters.ToList();
        UpdateCanisterSummary();
    }

    void CanisterBulk_Click(object? sender, RoutedEventArgs e)
    {
        CommitFocusedEdit();
        bool fill = (string)((Button)sender!).Tag! == "fill";
        foreach (var r in FilteredCanisters) r.Amount = fill ? r.Capacity : 0;
        UpdateCanisterSummary();
    }

    void UpdateCanisterSummary()
    {
        var rows = FilteredCanisters.ToList();
        double amount = rows.Sum(r => r.Amount), capacity = rows.Sum(r => r.Capacity);
        CanisterSummary.Text = Text.Of("StorageSummaryShort", rows.Count, amount.ToString("N0", Culture), capacity.ToString("N0", Culture));
    }

    /// <summary>Text boxes write on lost focus; move the focus so a value typed last is not lost.</summary>
    void CommitFocusedEdit()
    {
        if (FocusManager?.GetFocusedElement() is TextBox) SaveButton.Focus();
    }

    // ---------------------------------------------------------------- achievements

    // Read again whenever the page is opened: the game may have run in between.
    void Tabs_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.Source == Tabs && Tabs.SelectedItem == AchievementsTab) LoadAchievements();
    }

    void AchievementsReload_Click(object? sender, RoutedEventArgs e) => LoadAchievements();

    void LoadAchievements()
    {
        achievements.Load(Achievements.For(store.Root));
        if (achievements.Failed) SetStatus(achievements.ProblemText, StatusKind.Warn);
        else SetStatus(Text.Of("AchLoaded", achievements.UnlockedCount, achievements.Rows.Count), StatusKind.Neutral);
    }

    void AchievementUnlock_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: AchievementRow row }) ChangeAchievements([row.Id], true, row.Name);
    }

    void AchievementBack_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: AchievementRow row }) ChangeAchievements([row.Id], false);
    }

    void AchievementsBack_Click(object? sender, RoutedEventArgs e) => ChangeAchievements(achievements.QueuedIds, false);

    async void AchievementsAll_Click(object? sender, RoutedEventArgs e)
    {
        var locked = achievements.LockedIds;
        if (locked.Count > 0 && await Dialog.Ask(this, Text.Of("AchAskAll", locked.Count), Text.Of("AchAllTitle")))
            ChangeAchievements(locked, true, locked.Count.ToString(Culture));
    }

    async void ChangeAchievements(IReadOnlyList<string> ids, bool unlock, string what = "")
    {
        try
        {
            var source = Achievements.For(store.Root);
            source.Change(ids, unlock);
            achievements.Load(source);
            SetStatus(unlock ? Text.Of("AchMarked", what) : Text.Of("AchTakenBack"), StatusKind.Good);
        }
        catch (Exception ex) { await ShowError(ex); }
    }

    // ---------------------------------------------------------------- save

    async void Discard_Click(object? sender, RoutedEventArgs e)
    {
        if (current is not null && await ConfirmDiscard()) ShowSlot(current);
    }

    async void Save_Click(object? sender, RoutedEventArgs e)
    {
        CommitFocusedEdit();
        if (current?.Data is not { } loaded) return;

        if (!TryGetBalance(out decimal balance, out string? error))
        {
            await Dialog.Info(this, Text.Of("BalancePrefix", error ?? ""), Text.Of("InvalidInput"));
            return;
        }

        var removals = vehicleRows.Where(v => v.Delete).Select(v => v.Name)
            .Concat(objectRows.Where(o => o.Delete).GroupBy(o => o.Name).Select(g => $"{g.Count()} × {g.Key}"))
            .ToList();
        if (removals.Count > 0 && !await Dialog.Ask(this, Text.Of("ConfirmRemove", string.Join("\n", removals.Select(r => "• " + r))),
                Text.Of("ConfirmRemoveTitle")))
            return;

        try
        {
            var fresh = loaded.Reread();
            Apply(fresh, balance);
            string backup = store.Save(current, fresh);
            dirty = false;
            LoadSlots(current.Key);
            SetStatus(Text.Of("Saved", Path.GetFileName(backup)), StatusKind.Good);
        }
        catch (Exception ex)
        {
            SetStatus(Text.Of("SaveFailedStatus", ex.Message), StatusKind.Error);
            await Dialog.Info(this, ex.Message, Text.Of("SaveFailed"));
        }
    }

    void Apply(SessionData d, decimal balance)
    {
        // Wallet
        foreach (var row in walletRows)
        {
            var entry = d.Wallet.First(w => w.Owner == row.Owner);
            entry.Dollars = row.IsTeam ? balance : row.Dollars;
            entry.PendingKilograms = row.PendingKilograms;
        }

        // Statistics
        foreach (var row in statRows)
            d.Stats.First(s => s.Offset == row.Offset).Value = row.Value;

        // Tools and their containers
        foreach (var row in toolRows.Where(r => r.CanToggle)) d.SetToolOwned(row.Id, row.Owned);
        foreach (var row in toolRows.Where(r => r.Upgradable && r.LevelChanged)) d.SetToolContainerLevel(row.Id, row.Level);

        // Hotbar and tool in hand
        bool Owned(string id) => toolRows.FirstOrDefault(r => r.Id == id)?.Owned == true;
        var levels = Pick(d.ToolLevels, l => l.Owner);
        if (levels is not null)
        {
            string equipped = (EquippedBox.SelectedItem as Choice)?.Id ?? levels.Equipped;
            levels.Equipped = Owned(equipped) ? equipped : toolRows.FirstOrDefault(r => r.Owned)?.Id ?? levels.Equipped;
        }
        if (Pick(d.Hotbars, h => h.Owner) is { } bar)
        {
            for (int i = 0; i < bar.Slots.Count && i < hotbarRows.Count; i++)
            {
                string tool = hotbarRows[i].Tool;
                bar.Slots[i] = tool.Length > 0 && !Owned(tool) ? "" : tool;
            }
            if (SelectedSlotBox.SelectedIndex >= 0) bar.Selected = SelectedSlotBox.SelectedIndex;
            if (levels is not null && bar.Slots.ElementAtOrDefault(bar.Selected) is { Length: > 0 } inHand) levels.Equipped = inHand;
        }

        // Upgrades, research and difficulty
        foreach (var row in nodeRows.Where(r => r.LevelChanged)) d.SetNodeLevel(row.Id, row.Level);
        if (research is not null) d.Research?.SetDone(research.Changes);
        if (d.Difficulty is not null && DifficultyBox.SelectedItem is DifficultyChoice difficulty) d.Difficulty = difficulty.Level;

        // Vehicle upgrades and removal (rows were created in file order)
        for (int i = 0; i < d.Vehicles.Count && i < vehicleRows.Count; i++)
        {
            var v = d.Vehicles[i];
            if (v.Kind != vehicleRows[i].Kind) continue;
            var ups = vehicleRows[i].Upgrades;
            for (int k = 0; k < v.Levels.Length && k < ups.Count; k++)
                if (ups[k].LevelChanged) v.Levels[k] = (byte)ups[k].Level;
            v.Delete = vehicleRows[i].Delete;
        }

        // World objects marked for removal
        var remove = objectRows.Where(r => r.Delete).Select(r => r.Id).ToHashSet();
        foreach (var o in d.Objects) o.Delete = remove.Contains(o.Id) && GameData.FindObjectKind(o.Kind)?.CanDelete == true;

        // Canisters (rows were created in file order)
        for (int i = 0; i < d.Canisters.Count && i < canisterRows.Count; i++)
            if (d.Canisters[i].Key == canisterRows[i].Key) d.Canisters[i].Amount = canisterRows[i].Amount;
    }

    // ---------------------------------------------------------------- backups

    async void BackupNow_Click(object? sender, RoutedEventArgs e)
    {
        if (current is null) return;
        try
        {
            string dir = store.Backup(current);
            RefreshBackups();
            SetStatus(Text.Of("BackupCreated", Path.GetFileName(dir)), StatusKind.Good);
        }
        catch (Exception ex) { await ShowError(ex); }
    }

    async void RestoreBackup_Click(object? sender, RoutedEventArgs e)
    {
        if (current is null || sender is not Button { DataContext: BackupItem item }) return;
        if (!await Dialog.Ask(this, Text.Of("RestoreQuestion", current.Title, item.When), Text.Of("RestoreTitle"))) return;
        try
        {
            var check = store.CheckBackup(current, item.Path);
            if (check is { Missing: > 0, Unusable: false } &&
                !await Dialog.Ask(this, Text.Of("RestoreIncomplete", check.Missing, check.Total), Text.Of("RestoreTitle"))) return;
            store.Backup(current);
            store.Restore(current, item.Path);
            dirty = false;
            LoadSlots(current.Key);
            SetStatus(Text.Of("Restored", item.When), StatusKind.Good);
        }
        catch (Exception ex) { await ShowError(ex); }
    }

    void OpenBackupFolder_Click(object? sender, RoutedEventArgs e)
    {
        string dir = current is null ? store.BackupRoot : Path.Combine(store.BackupRoot, current.Key);
        Directory.CreateDirectory(dir);
        OpenFolder(dir);
    }

    void OpenSaveFolder_Click(object? sender, RoutedEventArgs e)
    {
        string dir = current?.IsMars == true ? store.MarsSessionsDir : store.SessionsDir;
        OpenFolder(Directory.Exists(dir) ? dir : store.Root);
    }

    async void Reload_Click(object? sender, RoutedEventArgs e)
    {
        if (dirty && !await ConfirmDiscard()) return;
        dirty = false;
        LoadSlots(current?.Key);
    }

    async void ChooseSaveFolder_Click(object? sender, RoutedEventArgs e)
    {
        if (dirty && !await ConfirmDiscard()) return;
        try
        {
            var start = Directory.Exists(store.Root) ? await StorageProvider.TryGetFolderFromPathAsync(store.Root) : null;
            var picked = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = Text.Of("ChooseSaveFolderTitle"),
                SuggestedStartLocation = start,
            });
            if (picked.Count == 0 || picked[0].TryGetLocalPath() is not { } path) return;

            // Accept the MoonSweepers folder itself or its MoonSessions subfolder.
            if (Path.GetFileName(path.TrimEnd('/', '\\')) == "MoonSessions") path = Path.GetDirectoryName(path.TrimEnd('/', '\\'))!;
            if (!Directory.Exists(Path.Combine(path, "MoonSessions")))
            {
                await Dialog.Info(this, Text.Of("NotASaveFolder"), Text.Of("Error"));
                return;
            }

            settings.SaveRoot = path;
            settings.Save();
            store = new SaveStore(path);
            dirty = false;
            current = null;
            LoadSlots(null);
        }
        catch (Exception ex) { await ShowError(ex); }
    }

    static void OpenFolder(string dir)
    {
        try
        {
            var start = OperatingSystem.IsWindows()
                ? new ProcessStartInfo("explorer.exe", $"\"{dir}\"")
                : new ProcessStartInfo("xdg-open") { ArgumentList = { dir } };
            Process.Start(start);
        }
        catch (Exception) { /* no file manager available */ }
    }

    // ---------------------------------------------------------------- raw import / export

    /// <summary>"Name|*.bin|Name2|*.*" (the Windows dialog format of the shared texts) as Avalonia file types.</summary>
    static List<FilePickerFileType> FileTypes(string key)
    {
        string[] parts = Text.Of(key).Split('|');
        var types = new List<FilePickerFileType>();
        for (int i = 0; i + 1 < parts.Length; i += 2)
            types.Add(new FilePickerFileType(parts[i]) { Patterns = [parts[i + 1]] });
        return types;
    }

    async void ExportRaw_Click(object? sender, RoutedEventArgs e)
    {
        if (current?.Data is not { } data) return;
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                SuggestedFileName = $"{current.Key}-session-{DateTime.Now:yyyyMMdd-HHmmss}.bin",
                DefaultExtension = "bin",
                FileTypeChoices = FileTypes("RawFilter"),
            });
            if (file?.TryGetLocalPath() is not { } path) return;
            File.WriteAllBytes(path, data.Raw);
            SetStatus(Text.Of("Exported", App.ShowPath(path)), StatusKind.Good);
        }
        catch (Exception ex) { await ShowError(ex); }
    }

    async void ImportRaw_Click(object? sender, RoutedEventArgs e)
    {
        if (current?.Data is not { } data) return;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                AllowMultiple = false,
                FileTypeFilter = FileTypes("RawFilterAll"),
            });
            if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path) return;

            byte[] raw = File.ReadAllBytes(path);
            // Must still contain a readable player block (a 1.1 save also needs the files next to it).
            SessionData.Parse(raw, SessionData.PartsIn(Path.GetDirectoryName(current.SessionPath)!));
            if (!await Dialog.Ask(this, Text.Of("ImportQuestion", Path.GetFileName(path), raw.Length, current.Title), Text.Of("ImportTitle"))) return;
            string backup = store.WriteRaw(current, raw, data.Raw);
            dirty = false;
            LoadSlots(current.Key);
            SetStatus(Text.Of("Imported", Path.GetFileName(backup)), StatusKind.Good);
        }
        catch (Exception ex) { await ShowError(ex); }
    }

    async Task ShowError(Exception ex)
    {
        SetStatus(ex.Message, StatusKind.Error);
        await Dialog.Info(this, ex.Message, Text.Of("Error"));
    }

    // ---------------------------------------------------------------- snapshot (--snapshot)

    async Task Snapshot(string dir)
    {
        Directory.CreateDirectory(dir);
        for (int i = 0; i < Tabs.ItemCount; i++)
        {
            Tabs.SelectedIndex = i;
            await Task.Delay(400);
            var size = new PixelSize((int)Bounds.Width, (int)Bounds.Height);
            using var bmp = new RenderTargetBitmap(size);
            bmp.Render(this);
            bmp.Save(Path.Combine(dir, $"tab{i}.png"));
        }
        Close();
    }
}
