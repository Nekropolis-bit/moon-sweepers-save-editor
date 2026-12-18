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

// Tools: hand brush to level 1, hotbar slot 2 = toothbrush.
tabs.SelectedIndex = 4; Pump();
var toolRow = All<ContentPresenter>(Named<ItemsControl>("ToolItems")).First(p => p.DataContext is ToolRow { Id: "hand_brush" });
All<LevelBar>(toolRow).First().Value = 1;
var hotbarCombo = All<ComboBox>(Named<ItemsControl>("HotbarItems")).ElementAt(1);
hotbarCombo.SelectedItem = new Choice("toothbrush");
Pump();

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
    var researchItem = All<ContentPresenter>(Named<ItemsControl>("ResearchItems")).Last(p => p.DataContext is ResearchRow { Done: false } && All<CheckBox>(p).Any());
    project = ((ResearchRow)researchItem.DataContext!).Id;
    var box = All<CheckBox>(researchItem).First();
    box.IsChecked = true; box.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump();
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
