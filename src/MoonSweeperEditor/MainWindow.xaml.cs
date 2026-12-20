using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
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

    readonly SaveStore store = new(App.SaveRoot);
    readonly AppSettings settings = AppSettings.Load();
    readonly DispatcherTimer gameTimer = new() { Interval = TimeSpan.FromSeconds(2) };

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
    readonly ICollectionView canisterView, objectView;

    SaveSlot? current;
    bool loading, dirty, gameRunning;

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

        InitializeComponent();
        DataContext = this;

        WalletItems.ItemsSource = walletRows;
        StatItems.ItemsSource = statRows;
        HotbarItems.ItemsSource = hotbarRows;
        VehicleItems.ItemsSource = vehicleRows;
        OverviewPage.DataContext = WorldCard.DataContext = overview;
        AchievementsPage.DataContext = achievements;
        VersionText.Text = "SAVEGAME EDITOR · v" + typeof(App).Assembly.GetName().Version?.ToString(3);
        canisterView = CollectionViewSource.GetDefaultView(canisterRows);
        CanisterGrid.ItemsSource = canisterView;
        CanisterGrid.CellEditEnding += (_, _) => Dispatcher.BeginInvoke(UpdateCanisterSummary, DispatcherPriority.Background);
        objectView = CollectionViewSource.GetDefaultView(objectRows);
        ObjectGrid.ItemsSource = objectView;
        TreeAllLevel.ItemsSource = Enumerable.Range(0, GameData.Nodes.Max(n => n.Max) + 1).ToList();
        TreeAllLevel.SelectedItem = 5;

        Row.AnyChanged += MarkDirty;
        Row.AnyChanged += () => { if (!loading) { UpdateObjectSummary(); HotbarChanged(); QueueOverview(); } };
        CanisterGrid.CellEditEnding += (_, _) => QueueOverview();
        StateChanged += (_, _) => WindowFrame.BorderThickness = new Thickness(WindowState == WindowState.Maximized ? 0 : 1);
        SourceInitialized += (_, _) =>
        {
            UseDarkTitleBar();
            HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(WindowHook);
        };
        Loaded += (_, _) =>
        {
            ApplyLanguageVisuals();
            CheckGame();
            LoadSlots(null);
            if (App.SnapshotDir is { } dir) Dispatcher.BeginInvoke(() => Snapshot(dir), DispatcherPriority.ApplicationIdle);
        };
        Closing += Window_Closing;
        gameTimer.Tick += (_, _) => CheckGame();
        gameTimer.Start();
    }

    // ---------------------------------------------------------------- language

    void ApplyCulture()
    {
        CultureInfo.CurrentCulture = Culture;
        CultureInfo.DefaultThreadCurrentCulture = Culture;
        Language = XmlLanguage.GetLanguage(Culture.IetfLanguageTag);
    }

    void LanguageGerman_Click(object sender, RoutedEventArgs e) => ChangeLanguage(UiLanguage.German);
    void LanguageEnglish_Click(object sender, RoutedEventArgs e) => ChangeLanguage(UiLanguage.English);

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
            if (hadBalance && current?.CanEdit == true) BalanceBox.Text = balance.ToString("N2", Culture);

            // Rebuilding the item containers re-creates their bindings with the new culture and texts.
            foreach (var rows in new IEnumerable<Row>[] { walletRows, statRows, toolRows, nodeRows, canisterRows, hotbarRows, vehicleRows, vehicleRows.SelectMany(v => v.Upgrades), objectRows, ResearchRows, toolSections, nodeSections, researchSections })
                foreach (var row in rows) row.RaiseAll();
            foreach (var items in new ItemsControl[] { WalletItems, StatItems, ToolItems, NodeItems, ResearchStages, VehicleItems, HotbarItems, CanisterGrid, ObjectGrid, SlotList })
            {
                var selected = (items as Selector)?.SelectedItem;
                IEnumerable? source = items.ItemsSource;
                items.ItemsSource = null;
                items.ItemsSource = source;
                if (items is Selector s) s.SelectedItem = selected;
            }

            EquippedBox.Items.Refresh();
            CanisterFilter.Items.Refresh();
            ObjectFilter.Items.Refresh();
            UpdateObjectSummary();
            if (SelectedSlotBox.ItemsSource is not null)
            {
                int index = SelectedSlotBox.SelectedIndex;
                SelectedSlotBox.ItemsSource = SlotLabels(hotbarRows.Count);
                SelectedSlotBox.SelectedIndex = index;
            }

            achievements.Refresh();
            ShowHeader(current);
            UpdateOverview();
            if (current?.Data is { } data)
            {
                InfoBox.Text = BuildInfo(current, data);
                VehiclesNone.Text = Loc.T(data.VehiclesUnread ? "VehiclesUnread" : "VehiclesNone");
            }
            FillDifficulty((DifficultyBox.SelectedItem as DifficultyChoice)?.Level);
            RefreshBackups();
            UpdateCanisterSummary();
            ApplyLanguageVisuals();
            if (current is not null)
                SetStatus(dirty ? Loc.T("Unsaved") : Loc.T("SlotLoaded", current.Title), dirty ? StatusKind.Warn : StatusKind.Neutral);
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
        FlagDe.Tag = german ? "active" : null;
        FlagEn.Tag = german ? null : "active";
        FlagDe.ToolTip = Loc.T("LanguageGerman");
        FlagEn.ToolTip = Loc.T("LanguageEnglish");

        foreach (var button in QuickAmounts.Children.OfType<Button>())
        {
            string tag = (string)button.Tag;
            bool set = tag.StartsWith('=');
            decimal value = decimal.Parse(set ? tag[1..] : tag, CultureInfo.InvariantCulture);
            button.Content = value switch
            {
                1_000_000 when !set => Loc.T("AddMillion"),
                10_000_000 when !set => Loc.T("AddTenMillion"),
                _ => (set ? "= " : "+ ") + value.ToString("N0", Culture),
            };
        }
    }

    static List<string> SlotLabels(int count) => Enumerable.Range(1, count).Select(n => Loc.T("HotbarSlot", n)).ToList();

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
            if (pick is null) SetStatus(Loc.T("NoSavesFound", App.ShowPath(store.SessionsDir)), StatusKind.Error);
        }
        finally { loading = false; }
    }

    void SlotList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (loading || SlotList.SelectedItem is not SaveSlot slot || slot == current) return;
        if (dirty && !ConfirmDiscard())
        {
            loading = true;
            SlotList.SelectedItem = current;
            loading = false;
            return;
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
            BalanceBox.Text = ""; BalanceError.Text = ""; InfoBox.Text = "";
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
                SetStatus(Loc.T(hasBackups ? "OnlyBackups" : "CannotEdit", slot.Error ?? ""), StatusKind.Error);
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
            SetStatus(Loc.T("SlotLoaded", slot.Title), StatusKind.Neutral);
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
        BalanceBox.Text = (data.Team?.Dollars ?? 0).ToString("N2", Culture);
        foreach (var w in data.Wallet) walletRows.Add(new WalletRow(w));
        foreach (var s in data.Stats) statRows.Add(new StatRow(s));
        StatsMissing.Visibility = data.Stats.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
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
        EquippedBox.SelectedValue = levels?.Equipped;
        EquippedBox.IsEnabled = levels is not null;

        if (bar is not null)
        {
            for (int i = 0; i < bar.Slots.Count; i++) hotbarRows.Add(new HotbarSlotRow(i, bar.Slots[i], hotbarRows, nodeRows.FirstOrDefault(n => n.Id == "gear.belt")));
            SelectedSlotBox.ItemsSource = SlotLabels(bar.Slots.Count);
            SelectedSlotBox.SelectedIndex = Math.Clamp(bar.Selected, 0, Math.Max(0, bar.Slots.Count - 1));
        }
        else SelectedSlotBox.ItemsSource = null;
        SelectedSlotBox.IsEnabled = bar is not null;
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
        ResearchNone.Text = usable ? "" : Loc.T(data.ResearchUnread ? "ResearchUnread" : data.IsModern ? "ResearchOpen" : "ResearchOld");
        ResearchNoneCard.Visibility = !usable ? Visibility.Visible : Visibility.Collapsed;
        ResearchButtons.Visibility = usable ? Visibility.Visible : Visibility.Collapsed;
        ResearchBody.Visibility = usable ? Visibility.Visible : Visibility.Collapsed;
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
        Dispatcher.BeginInvoke(() => { overviewQueued = false; UpdateOverview(); }, DispatcherPriority.Background);
    }

    void UpdateOverview()
    {
        var o = overview;
        var data = current?.Data;
        o.World = current?.Title ?? Loc.T("NoSlot");
        o.Badge = current?.Badge ?? "–";
        o.BadgeAccent = current?.BadgeAccent ?? GameArt.Grey;
        o.Difficulty = (DifficultyBox.SelectedItem as DifficultyChoice)?.Name ?? "";
        o.LastPlayed = Loc.T("OvLastPlayed", current?.LastPlayedText ?? "–");
        o.PlayTime = current?.PlayTimeText ?? "–";
        o.Money = current?.CanEdit == true && TryGetBalance(out decimal balance, out _) ? Format.Money(balance) : current?.BalanceText ?? "–";
        o.Cleaned = current?.Cleaned ?? 0;
        // Rounded down, so that 100 % really means finished.
        o.CleanedText = data is { RegionTotal: > 0 } ? (Math.Floor(o.Cleaned * 10000) / 10000).ToString("P2", Culture) : "–";
        o.Regions = data is { RegionTotal: > 0 } ? Loc.T("OvRegions", current!.RegionsText, data.RegionTotal.ToString("N0", Culture)) : "";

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
        o.StorageHint = data is null ? "" : Loc.T("OvStorageHint", canisterRows.Sum(c => c.Capacity).ToString("N0", Culture));
        o.State = current is null ? "–" : Loc.T(dirty ? "Unsaved" : "OvAllSaved");
        o.StateAccent = current is null ? GameArt.Grey : dirty ? GameArt.Gold : GameArt.Green;
        o.RaiseAll();

        ResearchRing.Fraction = o.Research;
        ResearchSummary.Text = projects == 0 ? "" : Loc.T("ResearchSummary", researched, projects);
        TreeRing.Fraction = o.Upgrades;
        TreeSummary.Text = o.UpgradesText;
        foreach (var s in toolSections.Concat(nodeSections).Concat(researchSections)) s.RaiseAll();
    }

    void FillVehicles(SessionData data)
    {
        foreach (var v in data.Vehicles) vehicleRows.Add(new VehicleRow(v));
        VehiclesNone.Text = Loc.T(data.VehiclesUnread ? "VehiclesUnread" : "VehiclesNone");
        VehiclesNone.Visibility = vehicleRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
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
        UpdateObjectSummary();
    }

    void FillCanisters(SessionData data)
    {
        foreach (var c in data.Canisters) canisterRows.Add(new CanisterRow(c));
        var kinds = new List<KindChoice> { new("", canisterRows.Count) };
        kinds.AddRange(canisterRows.GroupBy(r => r.KindKey).Select(g => new KindChoice(g.Key, g.Count())));
        CanisterFilter.ItemsSource = kinds;
        CanisterFilter.SelectedIndex = 0;
        UpdateCanisterSummary();
    }

    static string BuildInfo(SaveSlot slot, SessionData data)
    {
        var sb = new StringBuilder();
        void Line(string key, object value) => sb.AppendLine($"{Loc.T(key) + ":",-24}{value}");
        Line("InfoSlotDir", App.ShowPath(slot.SlotDir));
        sb.AppendLine($"{"session.moon:",-24}{App.ShowPath(slot.SessionPath)}");
        Line("InfoAccount", App.ShowPath(Path.GetFileName(Path.GetDirectoryName(slot.SessionPath)) ?? ""));
        Line("InfoSize", $"{data.Raw.Length.ToString("N0", Culture)} {Loc.T("Bytes")}");
        sb.AppendLine($"{"SHA256:",-24}{MoonContainer.Hash(data.Raw)}");
        Line("InfoBlock", $"0x{data.Start:X} – 0x{data.End:X} ({(data.End - data.Start).ToString("N0", Culture)} {Loc.T("Bytes")})");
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
            .Select(g => $"{g.Count()} × {GameData.FindObjectKind(g.Key)?.Name ?? Loc.T("ObjectUnknown", g.Key)}")));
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
        BackupsNone.Visibility = backups.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---------------------------------------------------------------- state / status

    enum StatusKind { Neutral, Good, Warn, Error }

    void SetStatus(string text, StatusKind kind)
    {
        StatusText.Text = text;
        string key = kind switch { StatusKind.Good => "Good", StatusKind.Warn => "Warn", StatusKind.Error => "Bad", _ => "Muted" };
        StatusDot.Fill = (Brush)FindResource(key);
        StatusText.Foreground = kind == StatusKind.Neutral ? (Brush)FindResource("Muted") : (Brush)FindResource(key);
    }

    void MarkDirty()
    {
        if (loading || current is null) return;
        if (!dirty) SetStatus(Loc.T("Unsaved"), StatusKind.Warn);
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
        if (running == gameRunning && IsLoaded) return;
        gameRunning = running;
        GameRunningBanner.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        if (!running && !dirty && current is not null) SetStatus(Loc.T("GameClosed"), StatusKind.Good);
        UpdateButtons();
    }

    bool ConfirmDiscard() => Dialog.Ask(this, Loc.T("DiscardQuestion"), Loc.T("DiscardTitle"));

    void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (dirty && App.SnapshotDir is null && !ConfirmDiscard()) e.Cancel = true;
    }

    // ---------------------------------------------------------------- money

    void BalanceBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (loading) return;
        BalanceError.Text = TryGetBalance(out _, out string? error) ? "" : error;
        MarkDirty();
    }

    bool TryGetBalance(out decimal value, out string? error)
    {
        error = null;
        if (!Format.TryParseDecimal(BalanceBox.Text, out value)) { error = Loc.T("ErrNumber"); return false; }
        if (value < 0) { error = Loc.T("ErrNegative"); return false; }
        if (value > MaxBalance) { error = Loc.T("ErrTooLarge", MaxBalance.ToString("N0", Culture)); return false; }
        value = Math.Round(value, 2);
        return true;
    }

    void AddMoney_Click(object sender, RoutedEventArgs e)
    {
        string tag = (string)((Button)sender).Tag;
        decimal now = TryGetBalance(out decimal v, out _) ? v : 0;
        decimal next = tag.StartsWith('=') ? decimal.Parse(tag[1..], CultureInfo.InvariantCulture) : now + decimal.Parse(tag, CultureInfo.InvariantCulture);
        BalanceBox.Text = Math.Clamp(next, 0, MaxBalance).ToString("N2", Culture);
    }

    // ---------------------------------------------------------------- tools

    void UnlockAllTools_Click(object sender, RoutedEventArgs e)
    {
        foreach (var r in toolRows.Where(r => r.CanToggle && IsGameTool(r))) r.Owned = true;
    }

    void MaxAllTools_Click(object sender, RoutedEventArgs e)
    {
        foreach (var r in toolRows.Where(r => r.Upgradable && IsGameTool(r))) r.Level = GameData.MaxToolLevel;
    }

    // Bulk buttons only touch the game's own tools and nodes; entries added by mods are changed one by one.
    static bool IsGameTool(ToolRow r) => !r.IsMod;
    static bool IsGameNode(NodeRow r) => !r.IsMod;

    void AnyCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => MarkDirty();

    // In the game the tool in hand is always the one in the active slot.
    bool syncingHand;

    void SelectedSlotBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        MarkDirty();
        HandFromSlot();
    }

    void HandFromSlot()
    {
        if (loading || syncingHand || Row.Frozen || hotbarRows.ElementAtOrDefault(SelectedSlotBox.SelectedIndex)?.Tool is not { Length: > 0 } tool) return;
        syncingHand = true;
        EquippedBox.SelectedValue = tool;
        syncingHand = false;
    }

    /// <summary>After a change in the hotbar: the active slot follows a tool in hand that was moved to another slot.</summary>
    void HotbarChanged()
    {
        if (loading || syncingHand || Row.Frozen) return;
        if (hotbarRows.ElementAtOrDefault(SelectedSlotBox.SelectedIndex)?.Tool is "" && (EquippedBox.SelectedValue as string) is { Length: > 0 } held
            && hotbarRows.ToList().FindIndex(r => r.Tool == held) is >= 0 and var slot)
        {
            syncingHand = true;
            SelectedSlotBox.SelectedIndex = slot;
            syncingHand = false;
        }
        HandFromSlot();
    }

    void EquippedBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        MarkDirty();
        if (loading || syncingHand || Row.Frozen || (EquippedBox.SelectedValue as string) is not { Length: > 0 } tool) return;
        syncingHand = true;
        int slot = hotbarRows.ToList().FindIndex(r => r.Tool == tool);
        if (slot >= 0) SelectedSlotBox.SelectedIndex = slot;
        else if (hotbarRows.ElementAtOrDefault(SelectedSlotBox.SelectedIndex) is { } active) active.Tool = tool;
        syncingHand = false;
    }

    // ---------------------------------------------------------------- tree

    void NodeStep_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: NodeRow row, Tag: string tag }) row.Level += int.Parse(tag, CultureInfo.InvariantCulture);
    }

    void TreeAll_Click(object sender, RoutedEventArgs e)
    {
        int delta = int.Parse((string)((Button)sender).Tag, CultureInfo.InvariantCulture);
        foreach (var r in nodeRows.Where(IsGameNode)) r.Level += delta;
    }

    void TreeSetAll_Click(object sender, RoutedEventArgs e)
    {
        if (TreeAllLevel.SelectedItem is int level)
            foreach (var r in nodeRows.Where(IsGameNode)) r.Level = level;
    }

    void TreeMax_Click(object sender, RoutedEventArgs e)
    {
        foreach (var r in nodeRows.Where(IsGameNode)) r.Level = r.Max;
    }

    // ---------------------------------------------------------------- research

    void ResearchStages_SelectionChanged(object sender, SelectionChangedEventArgs e) => ShowStage();

    /// <summary>Draws the tree of the chosen stage.</summary>
    void ShowStage()
    {
        var rows = (ResearchStages.SelectedItem as SectionVm)?.Rows.Cast<ResearchRow>().ToList() ?? [];
        ResearchLines.Rows = rows;
        ResearchTree.ItemsSource = rows;
        ResearchTree.SelectedItem = shownProject is not null && rows.Contains(shownProject) ? shownProject : rows.FirstOrDefault(r => r.Open) ?? rows.FirstOrDefault();
    }

    void ResearchTree_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ResearchTree.SelectedItem is not ResearchRow row) return;
        shownProject = row;
        ResearchDetails.DataContext = row;
        ResearchLines.Selected = row;
    }

    /// <summary>Shows a project that may be in another stage.</summary>
    void ResearchJump_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: ResearchRow row }) return;
        shownProject = row;
        ResearchStages.SelectedItem = researchSections.First(s => s.Rows.Contains(row));
        ResearchTree.SelectedItem = row;
    }

    void ResearchToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: ResearchRow row }) research?.Set(row, !row.Done);
    }

    void ResearchBuy_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: ResearchRow row }) ResearchBoard.BuyUpgrades(row);
    }

    void ResearchUpgrades_Click(object sender, RoutedEventArgs e)
    {
        if (research is not null) research.RaiseUpgrades = ResearchUpgrades.IsChecked == true;
    }

    void ResearchAll_Click(object sender, RoutedEventArgs e) =>
        research?.SetAll(ResearchRows, (string)((Button)sender).Tag == "all");

    /// <summary>Finishes one stage together with everything it builds on.</summary>
    void ResearchStage_Click(object sender, RoutedEventArgs e) => research?.SetAll(ResearchLines.Rows, true);

    // The details move below the tree when the window is too narrow for both.
    void ResearchBody_SizeChanged(object sender, SizeChangedEventArgs e)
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

    void QuickTools_Click(object sender, RoutedEventArgs e)
    {
        UnlockAllTools_Click(sender, e);
        MaxAllTools_Click(sender, e);
    }

    void QuickStorage_Click(object sender, RoutedEventArgs e)
    {
        foreach (var r in canisterRows) r.Amount = r.Capacity;
        UpdateCanisterSummary();
    }

    // ---------------------------------------------------------------- vehicles

    void VehicleStep_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: VehicleUpgradeRow row, Tag: string tag }) row.Level += int.Parse(tag, CultureInfo.InvariantCulture);
    }

    void VehicleMax_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: VehicleRow row }) row.MaxAll();
    }

    void VehiclesMaxAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var row in vehicleRows) row.MaxAll();
    }

    // ---------------------------------------------------------------- world objects

    void ObjectFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        int? kind = (ObjectFilter.SelectedItem as ObjectKindChoice)?.Kind;
        objectView.Filter = kind is not { } k ? null : o => ((ObjectRow)o).Kind == k;
        UpdateObjectSummary();
    }

    void ObjectBulk_Click(object sender, RoutedEventArgs e)
    {
        bool mark = (string)((Button)sender).Tag == "mark";
        foreach (ObjectRow r in mark ? objectView.Cast<ObjectRow>() : objectRows) r.Delete = mark;
        UpdateObjectSummary();
    }

    void UpdateObjectSummary()
    {
        if (ObjectSummary is null) return;
        ObjectSummary.Text = Loc.T("ObjectSummary", objectView.Cast<ObjectRow>().Count(), objectRows.Count(r => r.Delete));
    }

    // ---------------------------------------------------------------- canisters

    void CanisterFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        string kind = (CanisterFilter.SelectedItem as KindChoice)?.KindKey ?? "";
        canisterView.Filter = kind.Length == 0 ? null : o => ((CanisterRow)o).KindKey == kind;
        UpdateCanisterSummary();
    }

    void CanisterBulk_Click(object sender, RoutedEventArgs e)
    {
        CanisterGrid.CommitEdit(DataGridEditingUnit.Row, true);
        bool fill = (string)((Button)sender).Tag == "fill";
        foreach (CanisterRow r in canisterView) r.Amount = fill ? r.Capacity : 0;
        UpdateCanisterSummary();
    }

    void UpdateCanisterSummary()
    {
        var rows = canisterView.Cast<CanisterRow>().ToList();
        double amount = rows.Sum(r => r.Amount), capacity = rows.Sum(r => r.Capacity);
        CanisterSummary.Text = Loc.T("StorageSummary", rows.Count, amount.ToString("N0", Culture), capacity.ToString("N0", Culture));
    }

    // ---------------------------------------------------------------- achievements

    // Read again whenever the page is opened: the game may have run in between.
    void Tabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.OriginalSource == Tabs && Tabs.SelectedItem == AchievementsTab) LoadAchievements();
    }

    void AchievementsReload_Click(object sender, RoutedEventArgs e) => LoadAchievements();

    void LoadAchievements()
    {
        achievements.Load(Achievements.For(store.Root));
        if (achievements.Failed) SetStatus(achievements.ProblemText, StatusKind.Warn);
        else SetStatus(Loc.T("AchLoaded", achievements.UnlockedCount, achievements.Rows.Count), StatusKind.Neutral);
    }

    void AchievementUnlock_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: AchievementRow row }) ChangeAchievements([row.Id], true, row.Name);
    }

    void AchievementBack_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: AchievementRow row }) ChangeAchievements([row.Id], false);
    }

    void AchievementsBack_Click(object sender, RoutedEventArgs e) => ChangeAchievements(achievements.QueuedIds, false);

    void AchievementsAll_Click(object sender, RoutedEventArgs e)
    {
        var locked = achievements.LockedIds;
        if (locked.Count > 0 && Dialog.Ask(this, Loc.T("AchAskAll", locked.Count), Loc.T("AchAllTitle")))
            ChangeAchievements(locked, true, locked.Count.ToString(Culture));
    }

    void ChangeAchievements(IReadOnlyList<string> ids, bool unlock, string what = "")
    {
        try
        {
            var source = Achievements.For(store.Root);
            source.Change(ids, unlock);
            achievements.Load(source);
            SetStatus(unlock ? Loc.T("AchMarked", what) : Loc.T("AchTakenBack"), StatusKind.Good);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    // ---------------------------------------------------------------- save

    void Discard_Click(object sender, RoutedEventArgs e)
    {
        if (current is not null && ConfirmDiscard()) ShowSlot(current);
    }

    void Save_Click(object sender, RoutedEventArgs e)
    {
        if (current?.Data is not { } loaded) return;
        CanisterGrid.CommitEdit(DataGridEditingUnit.Row, true);

        if (!TryGetBalance(out decimal balance, out string? error))
        {
            Dialog.Error(this, Loc.T("BalancePrefix", error ?? ""), Loc.T("InvalidInput"));
            return;
        }

        var removals = vehicleRows.Where(v => v.Delete).Select(v => v.Name)
            .Concat(objectRows.Where(o => o.Delete).GroupBy(o => o.Name).Select(g => $"{g.Count()} × {g.Key}"))
            .ToList();
        if (removals.Count > 0 && !Dialog.Ask(this, Loc.T("ConfirmRemove", string.Join("\n", removals.Select(r => "• " + r))), Loc.T("ConfirmRemoveTitle"), warning: true))
            return;

        try
        {
            Cursor = System.Windows.Input.Cursors.Wait;
            var fresh = loaded.Reread();
            Apply(fresh, balance);
            string backup = store.Save(current, fresh);
            dirty = false;
            LoadSlots(current.Key);
            SetStatus(Loc.T("Saved", Path.GetFileName(backup)), StatusKind.Good);
        }
        catch (Exception ex)
        {
            SetStatus(Loc.T("SaveFailedStatus", ex.Message), StatusKind.Error);
            Dialog.Error(this, ex.Message, Loc.T("SaveFailed"));
        }
        finally { Cursor = null; }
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
            string equipped = (EquippedBox.SelectedValue as string) ?? levels.Equipped;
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

        // Vehicle upgrades (rows were created in file order)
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

    void BackupNow_Click(object sender, RoutedEventArgs e)
    {
        if (current is null) return;
        try
        {
            string dir = store.Backup(current);
            RefreshBackups();
            SetStatus(Loc.T("BackupCreated", Path.GetFileName(dir)), StatusKind.Good);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    void RestoreBackup_Click(object sender, RoutedEventArgs e)
    {
        if (current is null || sender is not Button { DataContext: BackupItem item }) return;
        if (!Dialog.Ask(this, Loc.T("RestoreQuestion", current.Title, item.When), Loc.T("RestoreTitle"))) return;
        try
        {
            var check = store.CheckBackup(current, item.Path);
            if (check is { Missing: > 0, Unusable: false } && !Dialog.Ask(this, Loc.T("RestoreIncomplete", check.Missing, check.Total), Loc.T("RestoreTitle"), warning: true)) return;
            store.Backup(current);
            store.Restore(current, item.Path);
            dirty = false;
            LoadSlots(current.Key);
            SetStatus(Loc.T("Restored", item.When), StatusKind.Good);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    void OpenBackupFolder_Click(object sender, RoutedEventArgs e)
    {
        string dir = current is null ? store.BackupRoot : Path.Combine(store.BackupRoot, current.Key);
        Directory.CreateDirectory(dir);
        OpenFolder(dir);
    }

    void OpenSaveFolder_Click(object sender, RoutedEventArgs e)
    {
        string dir = current?.IsMars == true ? store.MarsSessionsDir : store.SessionsDir;
        OpenFolder(Directory.Exists(dir) ? dir : store.Root);
    }

    void Reload_Click(object sender, RoutedEventArgs e)
    {
        if (dirty && !ConfirmDiscard()) return;
        dirty = false;
        LoadSlots(current?.Key);
    }

    static void OpenFolder(string dir) => Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });

    // ---------------------------------------------------------------- raw import / export

    void ExportRaw_Click(object sender, RoutedEventArgs e)
    {
        if (current?.Data is not { } data) return;
        var dlg = new SaveFileDialog
        {
            Filter = Loc.T("RawFilter"),
            FileName = $"{current.Key}-session-{DateTime.Now:yyyyMMdd-HHmmss}.bin",
        };
        if (dlg.ShowDialog(this) != true) return;
        File.WriteAllBytes(dlg.FileName, data.Raw);
        SetStatus(Loc.T("Exported", App.ShowPath(dlg.FileName)), StatusKind.Good);
    }

    void ImportRaw_Click(object sender, RoutedEventArgs e)
    {
        if (current?.Data is not { } data) return;
        var dlg = new OpenFileDialog { Filter = Loc.T("RawFilterAll") };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            byte[] raw = File.ReadAllBytes(dlg.FileName);
            // Must still contain a readable player block (a 1.1 save also needs the files next to it).
            SessionData.Parse(raw, SessionData.PartsIn(Path.GetDirectoryName(current.SessionPath)!));
            if (!Dialog.Ask(this, Loc.T("ImportQuestion", Path.GetFileName(dlg.FileName), raw.Length, current.Title), Loc.T("ImportTitle"))) return;
            string backup = store.WriteRaw(current, raw, data.Raw);
            dirty = false;
            LoadSlots(current.Key);
            SetStatus(Loc.T("Imported", Path.GetFileName(backup)), StatusKind.Good);
        }
        catch (Exception ex) { ShowError(ex); }
    }

    void ShowError(Exception ex)
    {
        SetStatus(ex.Message, StatusKind.Error);
        Dialog.Error(this, ex.Message, Loc.T("Error"));
    }

    // ---------------------------------------------------------------- snapshot (--snapshot)

    async void Snapshot(string dir)
    {
        Directory.CreateDirectory(dir);
        if (App.SwitchLanguage is { } lang)
            ChangeLanguage(lang == "de" ? UiLanguage.German : UiLanguage.English);
        for (int i = 0; i < Tabs.Items.Count; i++)
        {
            Tabs.SelectedIndex = i;
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            SavePng(Path.Combine(dir, $"tab{i}.png"));

            // Long tabs: a second picture scrolled to the end (mod entries are listed last).
            if (Tabs.SelectedContent is DependencyObject tab && FindScroller(tab) is { ScrollableHeight: > 0 } scroller)
            {
                scroller.ScrollToEnd();
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
                SavePng(Path.Combine(dir, $"tab{i}-end.png"));
            }
        }
        Close();
    }

    void SavePng(string path)
    {
        var content = (FrameworkElement)Content;
        var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(
            (int)content.ActualWidth, (int)content.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(content);
        var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
        png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
        using var fs = File.Create(path);
        png.Save(fs);
    }

    static ScrollViewer? FindScroller(DependencyObject root)
    {
        if (root is ScrollViewer sv && sv.IsVisible) return sv;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            if (FindScroller(VisualTreeHelper.GetChild(root, i)) is { } found) return found;
        return null;
    }

    // ---------------------------------------------------------------- window chrome

    void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    void Maximize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    void Close_Click(object sender, RoutedEventArgs e) => Close();

    // A window without the system frame would cover the taskbar when maximized: limit it to the work area of its monitor.
    static IntPtr WindowHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int GetMinMaxInfo = 0x24, NearestMonitor = 2;
        if (message != GetMinMaxInfo) return IntPtr.Zero;
        var monitor = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(MonitorFromWindow(hwnd, NearestMonitor), ref monitor)) return IntPtr.Zero;
        var info = Marshal.PtrToStructure<MinMaxInfo>(lParam);
        info.MaxPosition = new NativePoint { X = monitor.Work.Left - monitor.Monitor.Left, Y = monitor.Work.Top - monitor.Monitor.Top };
        info.MaxSize = new NativePoint { X = monitor.Work.Right - monitor.Work.Left, Y = monitor.Work.Bottom - monitor.Work.Top };
        info.MaxTrackSize = new NativePoint { X = Math.Max(info.MaxTrackSize.X, info.MaxSize.X), Y = Math.Max(info.MaxTrackSize.Y, info.MaxSize.Y) };
        Marshal.StructureToPtr(info, lParam, false);
        return IntPtr.Zero; // not handled: WPF still applies the minimum size
    }

#pragma warning disable CS0649 // filled by Windows
    struct NativePoint { public int X, Y; }
    struct NativeRect { public int Left, Top, Right, Bottom; }
    struct MinMaxInfo { public NativePoint Reserved, MaxSize, MaxPosition, MinTrackSize, MaxTrackSize; }
    struct MonitorInfo { public int Size; public NativeRect Monitor, Work; public int Flags; }
#pragma warning restore CS0649

    [DllImport("user32.dll")]
    static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    void UseDarkTitleBar()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        int on = 1;
        DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int));        // DWMWA_USE_IMMERSIVE_DARK_MODE
        int caption = 0x22 << 16 | 0x19 << 8 | 0x16;                 // COLORREF 0x00BBGGRR of #161922
        DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));   // DWMWA_CAPTION_COLOR (Windows 11)
    }
}
