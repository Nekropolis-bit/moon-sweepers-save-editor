using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MoonSweeperEditor;
using MoonSweeperEditor.Core;

// Edits a copy of a save through the real Linux window (headless) and checks what ends up on disk.
// Never point this at the real save folder.
var seen = new HashSet<string>();
if (args.Length != 1 || !Directory.Exists(Path.Combine(args[0], "MoonSessions")))
{
    Console.WriteLine("usage: LinuxUiTest <copy of the MoonSweepers folder>");
    return 2;
}
string root = args[0];
// The case from a user report: belts at Mk 4 (Belt Motors 3). Finishing the belt research must make the faster ones usable.
{
    var store = new SaveStore(root);
    var first = store.LoadSlots().First(s => s.CanEdit);
    var d = first.Data!.Reread();
    if (d.Research is { Enabled: true } r)
    {
        r.SetDone(GameData.Research.ToDictionary(p => p.Id, p => p.Id is "brushes" or "packaging" or "junctions" or "energy" or "chamber" or "robots1" or "robots2" or "junctions3"));
        d.SetNodeLevel("logi.belts", 3);
        d.SetNodeLevel("gear.belt", 2);
        store.Save(first, d);
    }
}
// Own Wine registry file and Steam folder: this test must never touch the real progress.
var steam = new FakeSteam(Path.Combine(root, "fake-steam"));
Achievements.Override = (new WinePrefs(steam.Registry), steam.Folder);
App.ParseArgs(["--root", root, "--lang", "en"]);
AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions()).SetupWithoutStarting();

int failures = 0;
void Check(bool ok, string what)
{
    Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}");
    if (!ok) failures++;
}
void Pump() => Dispatcher.UIThread.RunJobs();
void Click(Button b) { b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump(); }

var window = new MainWindow();
window.Show();
Pump();
T Named<T>(string name) where T : Control => window.FindControl<T>(name) ?? throw new InvalidOperationException(name);
IEnumerable<T> All<T>(Control under) => under.GetVisualDescendants().OfType<T>();
var save = Named<Button>("SaveButton");
var discard = Named<Button>("DiscardButton");
var tabs = Named<TabControl>("Tabs");

var slot = (SaveSlot)Named<ComboBox>("SlotList").SelectedItem!;
var before = slot.Data!;
Check(!discard.IsEnabled, "nothing is unsaved after loading");

// Language switch must not count as a change.
Click(Named<Button>("FlagDe"));
Check(!discard.IsEnabled, "switch to German keeps the editor clean");
Check(Named<TextBox>("BalanceBox").Text!.Contains(','), $"balance shown in German format ({Named<TextBox>("BalanceBox").Text})");
Click(Named<Button>("FlagEn"));
Check(!discard.IsEnabled, "switch back to English keeps the editor clean");

// Money: balance and first statistic value.
Named<TextBox>("BalanceBox").Text = "5,000,000.25";
Pump();
Check(discard.IsEnabled && save.IsEnabled, "typing a balance marks the editor dirty");
tabs.SelectedIndex = 1; Pump();
var statBox = All<TextBox>(Named<ItemsControl>("StatItems")).First();
statBox.Focus(); statBox.Text = "1,234.50"; save.Focus(); Pump();

// Tools: hand brush to level 1, hotbar slot 2 = toothbrush (also if another slot had it before).
tabs.SelectedIndex = 4; Pump();
var toolRow = All<ContentPresenter>(Named<ItemsControl>("ToolItems")).First(p => p.DataContext is ToolRow { Id: "hand_brush" });
All<LevelBar>(toolRow).First().Value = 1;
var hotbarCombo = All<ComboBox>(Named<ItemsControl>("HotbarItems")).ElementAt(1);
hotbarCombo.SelectedItem = new Choice("toothbrush");
Pump();
var hotbar = Named<ItemsControl>("HotbarItems").Items.OfType<HotbarSlotRow>().ToList();
bool slotWasLocked = hotbar[5].Locked;
All<ComboBox>(Named<ItemsControl>("HotbarItems")).ElementAt(5).SelectedItem = new Choice("toothbrush"); Pump();
Check(hotbar[5].Tool == "toothbrush" && hotbar.Count(h => h.Tool == "toothbrush") == 1, "a tool moves to the new slot instead of being there twice");
Check(!hotbar[5].Locked, $"slot 6 usable (was locked: {slotWasLocked}), Tool Belt raised");
hotbarCombo.SelectedItem = new Choice("toothbrush"); Pump();
All<LevelBar>(All<ContentPresenter>(Named<ItemsControl>("ToolItems")).First(p => p.DataContext is ToolRow { Id: "toothbrush" })).First().Value = 0; Pump();
Named<ComboBox>("EquippedBox").SelectedItem = new Choice("toothbrush"); Pump();
Check(Named<ComboBox>("SelectedSlotBox").SelectedIndex == 1, "the tool in hand is the one in the active slot");

// Tree: "+" on the first node.
tabs.SelectedIndex = 3; Pump();
var firstNode = All<ContentPresenter>(Named<ItemsControl>("NodeItems")).First(p => p.DataContext is NodeRow);
var node = (NodeRow)firstNode.DataContext!;
int oldLevel = node.Level;
Click(All<Button>(firstNode).First(b => (string?)b.Tag == "+1"));

// Research: finish the first open project of the last material; everything it needs is finished with it.
string? project = null;
if (before.Research is { Enabled: true })
{
    tabs.SelectedIndex = 2; Pump();
    var stages = Named<ListBox>("ResearchStages");
    Check(stages.Items.OfType<SectionVm>().Sum(s => s.Rows.Count) == GameData.Research.Count, "all projects are in the tree");
    int nodesShown = 0;
    for (int i = 0; i < stages.ItemCount; i++)
    {
        stages.SelectedIndex = i; Pump();
        nodesShown += All<ListBoxItem>(Named<ListBox>("ResearchTree")).Count(n => n.Bounds is { Width: > 80, Height: > 40 });
        var boxes = All<ListBoxItem>(Named<ListBox>("ResearchTree")).Select(n => n.Bounds).ToList();
        Check(!boxes.SelectMany((a, x) => boxes.Skip(x + 1).Select(b => a.Intersects(b))).Any(hit => hit), $"stage {i + 1}: no boxes on top of each other");
    }
    Check(nodesShown == GameData.Research.Count, $"{nodesShown} boxes drawn");
    Button Toggle(string id) => All<Button>(All<ListBoxItem>(Named<ListBox>("ResearchTree")).First(n => n.DataContext is ResearchRow r && r.Id == id)).First();
    var belts = nodeSections().SelectMany(s => s.Rows).OfType<NodeRow>().First(n => n.Id == "logi.belts");
    Check(belts.Level == 3, "belts start at Mk 4");
    // Research finished earlier, upgrade missing: the details say so and fix it with one click.
    var upgrades = nodeSections().SelectMany(s => s.Rows).OfType<NodeRow>().ToDictionary(n => n.Id);
    // Every upgrade that research unlocks, set back to what is free from the start.
    var linked = GameData.Research.SelectMany(p => GameData.NodeLevelsOf(p.Id)).GroupBy(u => u.Id).ToDictionary(g => g.Key, g => g.Max(u => u.Level));
    Check(linked.Count == 20 && linked.All(u => upgrades[u.Key].Max == u.Value), $"{linked.Count} upgrades hang on research, up to their highest level");
    foreach (string id in linked.Keys) upgrades[id].Level = 0;
    belts.Level = 1; Pump();
    Named<ListBox>("ResearchStages").SelectedIndex = 1; Pump();
    Named<ListBox>("ResearchTree").SelectedItem = Named<ListBox>("ResearchTree").Items.OfType<ResearchRow>().First(r => r.Id == "junctions3"); Pump();
    var details = (ResearchRow)Named<HudCard>("ResearchDetails").DataContext!;
    Check(details is { Id: "junctions3", UpgradesMissing: true }, "details warn: " + details.UpgradeText);
    Click(All<Button>(Named<HudCard>("ResearchDetails")).First(b => (string?)b.Content == Text.Of("UpgradesBuy")));
    Check(belts.Level == 3 && !details.UpgradesMissing, "one click raises Belt Motors to 3");
    Named<ListBox>("ResearchStages").SelectedIndex = 5; Pump();
    project = "hyper";
    Click(Toggle(project));
    Check(belts.Level == 7, $"finishing Hyper belts raises Belt Motors to {belts.Level}");
    Click(Toggle(project));
    Check(belts.Level == 6, $"taking it back leaves {belts.Level} for Express belts");
    // Switched off: research only.
    var also = Named<CheckBox>("ResearchUpgrades");
    also.IsChecked = false; also.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
    Click(Named<Button>("QuickResearch"));
    Check(belts.Level == 3 && upgrades["gear.jetpack"].Level == 0, "switched off: upgrades stay as they were");
    also.IsChecked = true; also.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
    Check(belts.Level == 7, "\"Research everything\" raises Belt Motors to 7");
    // Projects finished in the save before are not touched, except through the button; so leave those out here.
    var fromNow = window.FindControl<ListBox>("ResearchStages")!.Items.OfType<SectionVm>().SelectMany(s => s.Rows).OfType<ResearchRow>().Where(r => r.Changed).SelectMany(r => GameData.NodeLevelsOf(r.Id)).ToList();
    var missing = fromNow.Where(u => upgrades[u.Id].Level < u.Level).ToList();
    Check(missing.Count == 0 && fromNow.Count > 15, $"{fromNow.Count} upgrades set with their research" + string.Concat(missing.Select(m => " MISSING " + m.Id)));
    Named<ListBox>("ResearchTree").SelectedItem = Named<ListBox>("ResearchTree").Items.OfType<ResearchRow>().First(r => r.Id == project); Pump();
    Check(Named<HudCard>("ResearchDetails").DataContext is ResearchRow { Id: "hyper", UpgradesMissing: false }, "details show the chosen project");
    var jump = All<Button>(Named<HudCard>("ResearchDetails")).First(b => b.DataContext is ResearchRow { Id: "express" });
    Click(jump);
    Check(Named<ListBox>("ResearchTree").SelectedItem is ResearchRow { Id: "express" }, "link in the details jumps to that project");
    IEnumerable<SectionVm> nodeSections() => Named<ItemsControl>("NodeItems").Items.OfType<SectionVm>();
    Named<ComboBox>("DifficultyBox").SelectedItem = new DifficultyChoice(1); Pump();
}

// Vehicles: "−" on the first upgrade of the first vehicle.
tabs.SelectedIndex = 5; Pump();
var vehicleCard = All<ContentPresenter>(Named<ItemsControl>("VehicleItems")).FirstOrDefault(p => p.DataContext is VehicleRow);
int vehicleLevel = -1;
if (vehicleCard is not null)
{
    var firstUpgrade = ((VehicleRow)vehicleCard.DataContext!).Upgrades[0];
    var upgradeRow = All<ContentPresenter>(vehicleCard).First(p => p.DataContext == firstUpgrade);
    Click(All<Button>(upgradeRow).First(b => (string?)b.Tag == "-1"));
    vehicleLevel = firstUpgrade.Level;
}

// World: tick the first removable object.
tabs.SelectedIndex = 6; Pump();
var objectItem = All<ListBoxItem>(Named<ListBox>("ObjectItems")).FirstOrDefault(i => i.DataContext is ObjectRow { CanDelete: true });
int removedId = -1;
if (objectItem is not null)
{
    All<CheckBox>(objectItem).First().IsChecked = true; Pump();
    removedId = ((ObjectRow)objectItem.DataContext!).Id;
    Check(((ObjectRow)objectItem.DataContext!).Delete, $"object {removedId} marked for removal");
}

// Achievements: not part of the save, so nothing here may mark the editor as changed or wait for "Save".
{
    string status() => Named<TextBlock>("StatusText").Text ?? "";
    var page = (AchievementsVm)Named<StackPanel>("AchievementsPage").DataContext!;
    string backups = Path.Combine(root, "EditorBackups", "achievements");

    // The last used account has no progress yet; the other one on this computer does.
    tabs.SelectedItem = Named<TabItem>("AchievementsTab"); Pump();
    Check(page.Failed && page.ProblemText.Contains("has not stored any progress"), "no progress stored: " + status());
    steam.WriteRegistry("1|12.5|16|3|1|100.5|50|ACH_DUST_10KG,ACH_FROM_AN_UPDATE");
    string registryBefore = File.ReadAllText(steam.Registry);
    Click(All<Button>(Named<StackPanel>("AchievementsPage")).First(b => (string?)b.Content == Text.Of("AchRetry")));
    Check(page is { Loaded: true, Failed: false, UnlockedCount: 1, QueuedCount: 1 } && page.Rows.Count == 6, "list after trying again: " + page.CountText + ", " + page.QueuedText);
    Check(page.Sections.Select(s => s.Key).SequenceEqual(["AchClean", "AchFun", "AchOther"]), "sections, with one for achievements the editor does not know");
    Check(page.Sections[0].Rows.Cast<AchievementRow>().Select(r => r.Id).SequenceEqual(["ACH_DUST_10KG", "ACH_DUST_100KG", "ACH_DUST_1000KG", "ACH_DUST_10000KG"]), "10 kg before 100 kg");
    Button[] buttons(string key) => [.. All<Button>(Named<ItemsControl>("AchievementItems")).Where(b => b.IsEffectivelyVisible && (string?)b.Content == Text.Of(key))];
    Check(buttons("AchUnlock").Length == 4 && buttons("AchTakeBack").Length == 1, "each achievement has the button that fits");

    Click(buttons("AchUnlock").First(b => b.DataContext is AchievementRow { Id: "ACH_DUST_1000KG" }));
    Check(steam.Progress == "1|12.5|16|3|1|100.5|50|ACH_DUST_10KG,ACH_FROM_AN_UPDATE,ACH_DUST_100KG,ACH_DUST_1000KG", "marks the goal and the lower one, counters untouched: " + status());
    Check(Directory.GetFiles(backups).Length == 1 && File.ReadAllText(Directory.GetFiles(backups)[0]).EndsWith("ACH_FROM_AN_UPDATE"), "old progress is backed up");
    Click(buttons("AchTakeBack").First(b => b.DataContext is AchievementRow { Id: "ACH_DUST_100KG" }));
    Check(steam.Progress.EndsWith("|ACH_DUST_10KG,ACH_FROM_AN_UPDATE"), "taking the lower goal back takes the higher one along");
    Check(File.ReadAllText(steam.Registry) == registryBefore, "the rest of the registry file is unchanged, byte for byte");

    Named<ListBox>("AchievementFilters").SelectedIndex = 1; Pump();
    Check(page.Sections.Sum(s => s.Rows.Count) == 4 && buttons("AchUnlock").Length == 4, "filter: locked");
    Click(Named<Button>("FlagDe"));
    Check(page.Filters[1].Name == "Gesperrt" && Named<ListBox>("AchievementFilters").SelectedIndex == 1
          && page.Rows.First(r => r.Id == "ACH_FINE_PRINT").Description.StartsWith("Füll"), "German texts after the switch, filter kept");
    Click(Named<Button>("FlagEn"));

    Button Answer(string key) => All<Button>(window.OwnedWindows.First()).First(b => (string?)b.Content == Text.Of(key));
    string unchanged = steam.Progress;
    Click(Named<Button>("AchievementsAll")); Click(Answer("No"));
    Check(steam.Progress == unchanged, "\"No\" marks nothing");
    Click(Named<Button>("AchievementsAll")); Click(Answer("Yes"));
    Check(steam.Progress.Split('|')[^1].Split(',').Order().SequenceEqual(FakeSteam.Ids.Order()) && !Named<Button>("AchievementsAll").IsEnabled, "\"Unlock all\" marks the rest, nothing twice");
    Click(Named<Button>("AchievementsBack"));
    Check(steam.Progress.EndsWith("|ACH_DUST_10KG") && page is { QueuedCount: 0, UnlockedCount: 1 }, "take all back: only what Steam has stays");
}

// Storage: robot/2 contents = 10.
tabs.SelectedIndex = 7; Pump();
var canisterRow = All<ListBoxItem>(Named<ListBox>("CanisterItems")).First(i => i.DataContext is CanisterRow { Key: "robot/2" });
var amountBox = All<TextBox>(canisterRow).First();
amountBox.Focus(); amountBox.Text = "10"; save.Focus(); Pump();

Click(save);
if (removedId >= 0)
{
    // Saving asks before removing anything.
    var ask = window.OwnedWindows.FirstOrDefault();
    Check(ask is not null, "removal is confirmed before saving");
    if (ask is not null) Click(All<Button>(ask).First(b => (string?)b.Content == Text.Of("Yes")));
    Pump();
}
Check(!discard.IsEnabled, "saved without error (" + Named<TextBlock>("StatusText").Text + ")");

var after = SessionData.Load(slot.SessionPath!);
Check(after.Team!.Dollars == 5_000_000.25m, $"balance on disk = {after.Team.Dollars}");
// 1234.5 is less than what was launched and is still pending; the editor must not write a save the game refuses.
double backed = after.Stats.Count == 0 ? 0 : Math.Max(1234.5, after.Stats[^1].Value + (double)after.Wallet.Sum(w => w.PendingKilograms));
Check(after.Stats.Count == 0 || after.Stats[0].Value == backed, $"delivered kg on disk = {after.Stats.FirstOrDefault()?.Value}");
if (project is not null)
{
    void AllDone(string id)
    {
        Check(after.Research!.IsDone(id), $"research {id} on disk");
        foreach (string need in GameData.Research.First(p => p.Id == id).Needs) if (!seen.Contains(need)) { seen.Add(need); AllDone(need); }
    }
    AllDone(project);
    Check(after.Difficulty == 1, "difficulty on disk");
}
var levels = after.ToolLevels.First(l => l.Owner == "local");
Check(levels.Levels.First(l => l.Id == "hand_brush").Level == 1, "hand brush level 1");
Check(after.ToolContainerLevel("toothbrush") == 0, "toothbrush without container upgrade");
Check(levels.Equipped == "toothbrush" && after.Hotbars.First(h => h.Owner == "local").Selected == 1, "toothbrush in hand, slot 2 active");
if (project is not null)
{
    Check(after.NodeLevel("logi.belts") == 7, "Belt Motors 7 on disk");
    Check(!after.Research!.Queue.Any(after.Research.IsDone) && after.Research.Active == "", "lab is not working on finished projects");
}
Check(after.Problems().Count == 0, "nothing in the save that the game refuses: " + string.Join(", ", after.Problems()));
Check(after.Hotbars.First(h => h.Owner == "local").Slots[1] == "toothbrush", "hotbar slot 2 = toothbrush");
int expected = Math.Min(oldLevel + 1, node.Max);
Check(after.Trees.First(t => t.Owner == "local").Nodes.First(n => n.Id == node.Id).Level == expected, $"{node.Id} level {expected}");
Check(after.Canisters.First(c => c.Key == "robot/2").Amount == Math.Min(10, after.Canisters.First(c => c.Key == "robot/2").Capacity), "robot/2 = 10 kg");
var removed = before.Objects.FirstOrDefault(o => o.Id == removedId);
Check(after.Canisters.Where(c => c.Key != "robot/2").Select(c => c.Amount)
           .SequenceEqual(before.Canisters.Where(c => c.Key != "robot/2" && removed?.OwnsCanister(c.Key) != true).Select(c => c.Amount)), "other storage unchanged");
if (vehicleLevel >= 0) Check(after.Vehicles[0].Levels[0] == vehicleLevel, $"vehicle upgrade level {vehicleLevel} on disk");
if (removedId >= 0)
{
    Check(after.Objects.All(o => o.Id != removedId), $"object {removedId} removed on disk");
    Check(after.Objects.Count == before.Objects.Count - 1, "only that object removed");
}
// Entries added by mods: listed with the MOD tag and written back unchanged.
var modNodes = before.Trees.SelectMany(t => t.Nodes).Where(n => !GameData.IsGameNode(n.Id) && !ResearchState.IsResearchNode(n.Id)).Select(n => (n.Id, n.Level)).ToList();
if (modNodes.Count > 0)
{
    Check(after.Trees.SelectMany(t => t.Nodes).Where(n => !GameData.IsGameNode(n.Id) && !ResearchState.IsResearchNode(n.Id)).Select(n => (n.Id, n.Level)).SequenceEqual(modNodes),
          "mod upgrades kept: " + string.Join(", ", modNodes.Select(n => $"{n.Id}={n.Level}")));
    tabs.SelectedIndex = 3; Pump();
    Check(All<ContentPresenter>(Named<ItemsControl>("NodeItems")).Any(p => p.DataContext is NodeRow { IsMod: true }), "mod upgrade listed with MOD tag");
}
if (Directory.Exists(new SaveStore(root).MarsSessionsDir))
    Check(Named<ComboBox>("SlotList").Items.OfType<SaveSlot>().Any(s => s.IsMars), "Mars Sweepers slot listed");

Check(new SaveStore(root).ListBackups(slot).Count > 0, "backup written");
Check(File.ReadAllText(slot.SlotJsonPath).Contains("5000000.25"), "slot.json dollars updated");

// Restore through the store after the game cleaned up: same bytes as before the edit.
{
    var store = new SaveStore(root);
    var edited = store.LoadSlots().First(s => s.Key == slot.Key);
    store.Restore(edited, store.ListBackups(edited)[0]);
    Check(SessionData.Load(slot.SessionPath!).Raw.AsSpan().SequenceEqual(before.Raw), "backup restored");
}

window.Close();
Console.WriteLine(failures == 0 ? "ALL OK" : $"{failures} FAILED");
return failures == 0 ? 0 : 1;
