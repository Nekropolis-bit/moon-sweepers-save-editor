using MoonSweeperEditor.Core;

if (args.Length == 2 && args[0] == "--e2e") return EndToEnd(args[1]);
if (args.Length == 2 && args[0] == "--edit") return EditAndKeep(args[1]);
if (args.Length == 2 && args[0] == "--restore") return RestoreAfterCleanup(args[1]);
if (args.Length >= 2 && args[0] == "--kinds") return Kinds(args[1..]);
if (args.Length == 1 && args[0] == "--achievements") return ShowAchievements();
if (args.Length == 1 && args[0] == "--prefs") return Prefs();

// Read-only checks: every session.moon below the given folders must parse, round-trip byte-identically,
// and survive an edit + re-encode cycle (done in memory only).
int failures = 0, files = 0;
foreach (string root in args)
foreach (string path in Directory.EnumerateFiles(root, "session.moon*", SearchOption.AllDirectories))
{
    if (path.EndsWith(".editor-tmp")) continue;
    files++;
    try
    {
        byte[] raw = MoonContainer.ReadRaw(path);
        var parts = PartsFor(path);
        SessionData Parse(byte[] bytes, SessionData? from = null) =>
            SessionData.Parse(bytes, name => from?.NewParts.GetValueOrDefault(name) ?? parts(name));
        var data = Parse(raw);
        if (data.VehiclesUnread) throw new Exception("vehicle list not recognised");
        // Every level pattern must leave the list readable (1 0 0 0 at the end once looked like a second list).
        if (data.Vehicles.Count > 1)
            foreach (int on in Enumerable.Range(0, data.Vehicles[0].Levels.Length))
            {
                var probe = Parse(raw);
                foreach (var v in probe.Vehicles) for (int k = 0; k < v.Levels.Length; k++) v.Levels[k] = (byte)(k == on ? 1 : 0);
                if (Parse(probe.Build(), probe).Vehicles.Count != data.Vehicles.Count) throw new Exception($"vehicles lost with only upgrade {on} set");
            }
        if (data.NewParts.Count > 0) throw new Exception("unedited save has new files");
        void NoProblems(SessionData d, string when)
        {
            if (d.Problems() is { Count: > 0 } p) throw new Exception($"the game would refuse the save {when}: {string.Join(", ", p.Distinct())}");
        }
        NoProblems(data, "as it is");
        if (!data.CanRemoveObjects) throw new Exception("references to objects not recognised");
        ToolsAndUpgrades(Parse);
        ObjectReferences(raw, parts);

        void ToolsAndUpgrades(Func<byte[], SessionData?, SessionData> parse)
        {
            var d = parse(raw, null);
            // The same tool twice in the hotbar, and container level 0 (no upgrade).
            foreach (var bar in d.Hotbars) { bar.Slots[0] = bar.Slots[^1] = "toothbrush"; bar.Selected = bar.Slots.Count - 1; }
            d.SetToolOwned("nailbrush", false);
            d.SetToolOwned("wide_broom", true);
            d.SetToolContainerLevel("wide_broom", 2);
            d.SetToolContainerLevel("toothbrush", 0);
            d.SetNodeLevel("gear.belt", 5);
            d.SetNodeLevel("clean.width", 0);
            var e = parse(d.Build(), d);
            NoProblems(e, "after changing tools");
            if (e.Hotbars.Any(b => b.Slots[^1] != "toothbrush" || b.Slots.Count(s => s == "toothbrush") != 1)) throw new Exception("tool twice in the hotbar");
            if (e.OwnsTool("nailbrush") || !e.OwnsTool("wide_broom")) throw new Exception("owned tools wrong");
            if (e.ToolContainerLevel("wide_broom") != (d.ToolLevels.Count > 0 ? 2 : 0) || e.ToolContainerLevel("toothbrush") != 0) throw new Exception("container levels wrong");
            if (e.NodeLevel("gear.belt") != 5 || e.NodeLevel("clean.width") != 0) throw new Exception("upgrade levels wrong");
        }
        if (!data.Build().AsSpan().SequenceEqual(raw)) throw new Exception("round-trip differs");

        // Edit everything the UI can touch, then re-encode and parse again.
        data.Team!.Dollars = 123456789.12m;
        foreach (var s in data.Stats) s.Value += 1;
        foreach (var inv in data.Inventories)
            foreach (var t in GameData.Tools.Where(t => !t.AlwaysOwned))
                if (!inv.Tools.Any(x => x.Id == t.Id)) inv.Tools.Add(new OwnedTool { Id = t.Id });
        foreach (var set in data.ToolLevels)
        {
            foreach (var t in GameData.Tools.Where(t => t.Upgradable))
                if (!set.Levels.Any(l => l.Id == t.Id)) set.Levels.Add(new ToolLevel { Id = t.Id, Level = 1 });
            set.Levels.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            foreach (var l in set.Levels) l.Level = GameData.MaxToolLevel;
        }
        foreach (var tree in data.Trees)
            foreach (var n in GameData.Nodes)
                if (tree.Nodes.FirstOrDefault(x => x.Id == n.Id) is { } node) node.Level++;
                else tree.Nodes.Add(new TreeNode { Id = n.Id, Level = 1 });
        if (data.IsModern && data.Research is null) throw new Exception("research section not recognised");
        if (data.IsModern && data.Difficulty is null) throw new Exception("difficulty not recognised");
        foreach (var p in GameData.Research) data.Research?.SetDone(p.Id, true);
        if (data.Difficulty is not null) data.Difficulty = 2;
        foreach (var c in data.Canisters) c.Amount = c.Capacity;
        var vehicleLevels = new List<byte[]>();
        foreach (var v in data.Vehicles)
        {
            for (int k = 0; k < v.Levels.Length; k++) v.Levels[k] = (byte)(GameData.VehicleUpgradeMax(v.Kind, k) > 0 ? 1 : 0);
            vehicleLevels.Add([.. v.Levels]);
        }

        byte[] edited = data.Build();
        NoProblems(Parse(edited, data), "after editing everything");
        var again = Parse(MoonContainer.Decode(MoonContainer.Encode(edited)), data);
        if (data.IsModern && !GameData.Research.All(p => again.Research!.IsDone(p.Id))) throw new Exception("research not kept");
        if (again.Difficulty != data.Difficulty) throw new Exception("difficulty not kept");
        if (data.IsModern && !again.Build().AsSpan().SequenceEqual(edited)) throw new Exception("edited save does not round-trip");
        if (again.Team!.Dollars != 123456789.12m) throw new Exception("balance not kept");
        if (again.Stats.Count != data.Stats.Count || again.Stats.Zip(data.Stats).Any(p => p.First.Value != p.Second.Value)) throw new Exception("stats not kept");
        if (again.Trees.Count > 0 && again.Trees[0].Nodes.Count < GameData.Nodes.Count) throw new Exception("tree not kept");
        if (again.Vehicles.Count != data.Vehicles.Count) throw new Exception("vehicles not found again");
        for (int i = 0; i < again.Vehicles.Count; i++)
            if (!again.Vehicles[i].Levels.AsSpan().SequenceEqual(vehicleLevels[i])) throw new Exception("vehicle levels not kept");

        // Apart from the vehicle levels the tail must be untouched.
        byte[] tailNow = again.Stream.AsSpan(again.End).ToArray(), tailBefore = data.Stream.AsSpan(data.End).ToArray();
        if (tailNow.Length != tailBefore.Length) throw new Exception("tail length changed");
        foreach (var v in data.Vehicles)
            Array.Copy(tailNow, v.LevelsOffset - data.End, tailBefore, v.LevelsOffset - data.End, v.Levels.Length);
        if (!tailNow.AsSpan().SequenceEqual(tailBefore)) throw new Exception("tail changed");

        // Removing objects and a vehicle: exactly those records and their canisters disappear, nothing else.
        string removedInfo = "";
        {
            var del = Parse(raw);
            var gone = del.Objects.Where(o => GameData.FindObjectKind(o.Kind)?.CanDelete == true).ToList();
            foreach (var o in gone) o.Delete = true;
            var goneVehicle = del.Vehicles.LastOrDefault();
            if (goneVehicle is not null) goneVehicle.Delete = true;
            if (gone.Count > 0 || goneVehicle is not null)
            {
                var after = Parse(MoonContainer.Decode(MoonContainer.Encode(del.Build())), del);
                var keptIds = del.Objects.Where(o => !o.Delete).Select(o => o.Id).ToList();
                if (!after.Objects.Select(o => o.Id).SequenceEqual(keptIds)) throw new Exception("objects not removed correctly");
                NoProblems(after, "after removing objects");
                var expectCans = del.Canisters.Where(c => !gone.Any(o => o.OwnsCanister(c.Key)) && c.Key != goneVehicle?.HopperKey).Select(c => c.Key).ToList();
                if (!after.Canisters.Select(c => c.Key).SequenceEqual(expectCans)) throw new Exception("canisters not removed correctly");
                if (after.Canisters.Any(c => gone.Any(o => o.OwnsCanister(c.Key)))) throw new Exception("object canister left");
                var expectVeh = del.Vehicles.Where(v => !v.Delete).ToList();
                if (after.Vehicles.Count != expectVeh.Count && expectVeh.Count > 0) throw new Exception("vehicle not removed");
                for (int i = 0; i < after.Vehicles.Count; i++)
                    if (after.Vehicles[i].Kind != expectVeh[i].Kind || !after.Vehicles[i].Levels.AsSpan().SequenceEqual(expectVeh[i].Levels))
                        throw new Exception("other vehicles changed");
                // Tail: same as before minus the removed vehicle record, with the count lowered.
                byte[] t0 = del.Stream.AsSpan(del.End).ToArray(), t1 = after.Stream.AsSpan(after.End).ToArray();
                int removedBytes = goneVehicle?.RecordLength ?? 0;
                if (del.References.RobotsOff.Any(id => gone.Any(o => o.Id == id))) continue; // checked by ObjectReferences
                if (t1.Length != t0.Length - removedBytes) throw new Exception("tail length wrong");
                if (goneVehicle is not null)
                {
                    int at = goneVehicle.RecordOffset - del.End;
                    int countAt = del.Vehicles[0].RecordOffset - del.End - 4;
                    byte[] before0 = t0[..at], before1 = t1[..at];
                    if (BitConverter.ToInt32(before1, countAt) != del.Vehicles.Count - 1) throw new Exception("vehicle count not lowered");
                    Array.Copy(before0, countAt, before1, countAt, 4);
                    if (!before1.AsSpan().SequenceEqual(before0)) throw new Exception("tail before vehicle changed");
                    if (!t1.AsSpan(at).SequenceEqual(t0.AsSpan(at + removedBytes))) throw new Exception("tail after vehicle changed");
                }
                else if (!t1.AsSpan().SequenceEqual(t0)) throw new Exception("tail changed by object removal");
                removedInfo = $", removed {gone.Count} objects{(goneVehicle is null ? "" : " + 1 vehicle")}";
            }
        }

        Console.WriteLine($"OK   {path}\n     start=0x{data.Start:X} end=0x{data.End:X} size={raw.Length}, " +
            $"wallet={data.Team.Dollars}, tools={data.Inventories.Sum(i => i.Tools.Count)}, nodes={data.Trees.Sum(t => t.Nodes.Count)}, " +
            $"{(data.IsModern ? "1.1" : "1.0")}, canisters={data.Canisters.Count}, vehicles={string.Join(" ", data.Vehicles.Select(v => $"{v.Kind}:{string.Join("", data.Stream.AsSpan(v.LevelsOffset, v.Levels.Length).ToArray())}"))}, buildings={data.BuildingCount} ({string.Join(" ", data.Objects.GroupBy(o => o.Kind).Select(g => $"{g.Key}:{g.Count()}"))}), conveyors={data.ConveyorCount}{removedInfo}, stats={string.Join(" | ", data.Stats.Select(s => s.Label + "=" + s.Value))}");
    }
    catch (Exception ex)
    {
        failures++;
        Console.WriteLine($"FAIL {path}: {ex.Message}");
    }
}
Console.WriteLine($"{files} files, {failures} failures");
return failures == 0 ? 0 : 1;

// Puts everything into a 1.1 save that can refer to an object (its pose, something standing on it, an anchor resting on it,
// "robot switched off", its research settings), then removes those objects: the game refuses a save with such leftovers.
static void ObjectReferences(byte[] raw, Func<string, byte[]?> parts)
{
    if (!Manifest.IsManifest(raw)) return;
    var before = SessionData.Parse(raw, parts);
    var gone = before.Objects.Where(o => GameData.FindObjectKind(o.Kind)?.CanDelete == true).ToList();
    if (gone.Count == 0) return;
    var stays = before.Objects.First(o => !gone.Contains(o));

    var made = Manifest.Parse(raw, parts);
    byte[] Join(Action<BinaryWriter> write) { using var ms = new MemoryStream(); using (var w = new BinaryWriter(ms)) write(w); return ms.ToArray(); }
    void Pose(BinaryWriter w, int id, int support) { w.Write(id); w.Write(0f); w.Write(0f); w.Write(0f); w.Write(1f); w.Write(support); }
    made.Replace(15, Join(w => { w.Write(gone.Count + 1); foreach (var o in gone) Pose(w, o.Id, 0); Pose(w, stays.Id, gone[0].Id); }));
    var robots = before.Objects.Where(o => GameData.IsRobot(o.Kind)).ToList();
    byte[] s16 = made.Read(16);
    int at = before.References.Offset;
    byte[] players = s16[(at + before.References.Length)..];
    made.Replace(16, Join(w =>
    {
        w.Write(s16, 0, at);
        w.Write(1); w.Write(2_000_000); w.Write(1); w.Write("local"); for (int k = 0; k < 4; k++) w.Write(1f); w.Write(true); for (int k = 0; k < 4; k++) w.Write(.5f); w.Write(gone[0].Id);
        w.Write(robots.Count); foreach (var r in robots) w.Write(r.Id);
        w.Write(players);
    }));
    byte[] crafted = made.Build();
    Func<string, byte[]?> withMade = n => made.NewParts.GetValueOrDefault(n) ?? parts(n);
    var d = SessionData.Parse(crafted, withMade);
    if (!d.Build().AsSpan().SequenceEqual(crafted)) throw new Exception("crafted references do not round-trip");
    if (d.Problems().Count > 0) throw new Exception("crafted save has problems: " + string.Join(", ", d.Problems()));
    foreach (var o in d.Objects) o.Delete = gone.Any(g => g.Id == o.Id);
    if (d.Vehicles.Count > 0) d.Vehicles[0].Delete = true;
    var e = SessionData.Parse(d.Build(), n => d.NewParts.GetValueOrDefault(n) ?? withMade(n));
    if (e.Problems().Count > 0) throw new Exception("removed objects are still referred to: " + string.Join(", ", e.Problems()));
    if (e.Objects.Count != d.Objects.Count - gone.Count || e.Vehicles.Count != Math.Max(0, d.Vehicles.Count - 1)) throw new Exception("wrong objects or vehicles removed");
    if (e.References.RobotsOff.Count != robots.Count(r => !gone.Any(g => g.Id == r.Id))) throw new Exception("switched-off robots not cleaned up");
    if (e.References.Supports.Any(id => gone.Any(g => g.Id == id))) throw new Exception("something still stands on a removed object");
    if (!e.Research!.Queue.SequenceEqual(d.Research!.Queue)) throw new Exception("research queue changed by removing objects");
}

// Diagnostics: for every object kind, which canisters, robot poses and other references (its id as int32
// behind the block) exist. Used to decide which kinds can be removed safely.
static int Kinds(string[] roots)
{
    var seen = new HashSet<string>();
    foreach (string root in roots)
    foreach (string path in Directory.EnumerateFiles(root, "session.moon*", SearchOption.AllDirectories))
    {
        if (path.EndsWith(".editor-tmp")) continue;
        SessionData data;
        try { data = SessionData.Parse(MoonContainer.ReadRaw(path), PartsFor(path)); } catch { continue; }
        if (!seen.Add(MoonContainer.Hash(data.Raw))) continue;
        var poses = new HashSet<int>();
        string posesPath = Path.Combine(Path.GetDirectoryName(path)!, "robot_poses.moon");
        if (File.Exists(posesPath))
        {
            byte[] p = File.ReadAllBytes(posesPath);
            if (p.Length >= 12 && p[0] == 'R')
                for (int k = 0; k < BitConverter.ToInt32(p, 8); k++) poses.Add(BitConverter.ToInt32(p, 12 + k * 28));
        }
        byte[] tail = data.Stream.AsSpan(data.End).ToArray();
        byte[] head = data.Stream.AsSpan(0, data.Start).ToArray();
        Console.WriteLine($"{path.Replace(Environment.UserName, "<user>")} objects={data.Objects.Count} poses={string.Join(",", poses.Order())}");
        foreach (var g in data.Objects.GroupBy(o => o.Kind).OrderBy(g => g.Key))
        {
            var cans = data.Canisters.Where(c => g.Any(o => o.OwnsCanister(c.Key))).GroupBy(c => c.Key[..c.Key.IndexOf('/')])
                .Select(c => $"{c.Key}:{c.Count()}");
            int tailHits = g.Count(o => tail.AsSpan().IndexOf(BitConverter.GetBytes(o.Id)) >= 0);
            int headHits = g.Count(o => head.AsSpan().IndexOf(BitConverter.GetBytes(o.Id)) >= 0);
            Console.WriteLine($"   kind {g.Key,4} {GameData.FindObjectKind(g.Key)?.En ?? "?",-20} n={g.Count(),4} canisters[{string.Join(" ", cans)}] " +
                $"tailHits={tailHits} headHits={headHits} poses={g.Count(o => poses.Contains(o.Id))} ids={string.Join(",", g.Take(6).Select(o => o.Id))}");
        }
        var loose = data.Canisters.Where(c => !c.Key.StartsWith("garage/") && !data.Objects.Any(o => o.OwnsCanister(c.Key))).Select(c => c.Key).ToList();
        if (loose.Count > 0) Console.WriteLine($"   canisters without object: {string.Join(" ", loose.Take(16))}{(loose.Count > 16 ? " …" : "")}");
    }
    return 0;
}

// Changes as much as the editor can in every slot and leaves the result on disk, to check it with other tools or in the
// game. Only use on a COPY.
static int EditAndKeep(string root)
{
    var store = new SaveStore(root);
    foreach (var slot in store.LoadSlots().Where(s => s.CanEdit))
    {
        var d = slot.Data!.Reread();
        d.Team!.Dollars = 5_000_000m;
        d.Research?.SetDone(GameData.Research.ToDictionary(p => p.Id, _ => true));
        d.SetNodeLevel("logi.belts", 7);
        foreach (var o in d.Objects) o.Delete = GameData.FindObjectKind(o.Kind)?.CanDelete == true;
        if (d.Vehicles.Count > 0) d.Vehicles[0].Delete = true;
        Console.WriteLine($"{slot.Key}: removed {d.DeletedObjectIds.Count} objects, backup {Path.GetFileName(store.Save(slot, d))}");
    }
    return 0;
}

// Writes through SaveStore exactly like the editor does. Only use on a COPY of the save folder.
static int EndToEnd(string root)
{
    var store = new SaveStore(root);
    foreach (var each in store.LoadSlots()) Console.WriteLine($"slot {each.Key} \"{each.Title}\" {(each.CanEdit ? "ok" : each.Error)}");
    foreach (string key in store.LoadSlots().Where(s => s.CanEdit).Select(s => s.Key)) EndToEndSlot(store, key);
    Console.WriteLine("end-to-end OK");
    return 0;
}

static void EndToEndSlot(SaveStore store, string key)
{
    var slot = store.LoadSlots().First(s => s.Key == key);
    Console.WriteLine($"-- {key}");
    byte[] before = File.ReadAllBytes(slot.SessionPath!);
    var data = slot.Data!.Reread();
    // Mark as many things as the save has: research, difficulty, upgrades.
    string? project = data.Research is { Enabled: true } r ? GameData.Research.FirstOrDefault(p => !r.IsDone(p.Id))?.Id : null;
    if (project is not null) data.Research!.SetDone(project, true);
    if (data.Difficulty is not null) data.Difficulty = 1;
    data.Team!.Dollars = 4242424.42m;
    data.Trees[0].Nodes[0].Level += 1;
    if (data.Canisters.Count > 1) data.Canisters[1].Amount = data.Canisters[1].Capacity;
    int vehicleLevel = -1;
    if (data.Vehicles.Count > 0)
    {
        var v = data.Vehicles[0];
        v.Levels[0] = (byte)(v.Levels[0] > 0 ? v.Levels[0] - 1 : 1);
        vehicleLevel = v.Levels[0];
    }
    // Prefer a robot home (it also has an entry in robot_poses.moon).
    var goneObject = data.Objects.Where(o => GameData.FindObjectKind(o.Kind)?.CanDelete == true)
        .OrderByDescending(o => o.Kind is 91 or 92 or 99).FirstOrDefault();
    if (goneObject is not null) goneObject.Delete = true;
    string posesPath = Path.Combine(Path.GetDirectoryName(slot.SessionPath!)!, "robot_poses.moon");
    byte[]? posesBefore = File.Exists(posesPath) ? File.ReadAllBytes(posesPath) : null;
    string backup = store.Save(slot, data);

    var reloaded = store.LoadSlots().First(s => s.Key == slot.Key);
    Check(reloaded.Data!.Team!.Dollars == 4242424.42m, "balance written");
    Check(reloaded.Dollars == 4242424.42, "slot.json dollars updated");
    Check(reloaded.Data.Trees[0].Nodes[0].Level == slot.Data.Trees[0].Nodes[0].Level + 1, "tree written");
    if (project is not null) Check(reloaded.Data.Research!.IsDone(project), $"research {project} written");
    if (data.Difficulty is not null)
        Check(reloaded.Data.Difficulty == 1 && File.ReadAllText(slot.WorldJsonPath).Contains("\"difficulty\":1"), "difficulty written to save and world.json");
    Check(store.CheckBackup(slot, backup).Missing == 0, "backup is complete");
    if (vehicleLevel >= 0) Check(reloaded.Data.Vehicles[0].Levels[0] == vehicleLevel, "vehicle level written");
    if (goneObject is not null)
    {
        Check(reloaded.Data.Objects.All(o => o.Id != goneObject.Id), $"object {goneObject.Id} removed");
        Check(!reloaded.Data.Canisters.Any(c => goneObject.OwnsCanister(c.Key)), "its canisters removed");
        if (posesBefore is not null)
        {
            byte[] posesNow = File.ReadAllBytes(posesPath);
            bool had = Enumerable.Range(0, (posesBefore.Length - 12) / 28).Any(k => BitConverter.ToInt32(posesBefore, 12 + k * 28) == goneObject.Id);
            Check(!had || posesNow.Length == posesBefore.Length - 28, "robot pose removed");
            Check(Enumerable.Range(0, (posesNow.Length - 12) / 28).All(k => BitConverter.ToInt32(posesNow, 12 + k * 28) != goneObject.Id), "no pose left for it");
            Check(File.ReadAllBytes(Path.Combine(backup, "robot_poses.moon")).AsSpan().SequenceEqual(posesBefore), "backup has old robot poses");
        }
    }
    Check(File.ReadAllBytes(Path.Combine(backup, "session.moon")).AsSpan().SequenceEqual(before), "backup has old file");

    // Stale data must be refused (file changed on disk since load).
    try { store.Save(slot, slot.Data.Reread()); Check(false, "stale save refused"); }
    catch (InvalidOperationException) { Check(true, "stale save refused"); }

    store.Restore(reloaded, backup);
    Check(File.ReadAllBytes(slot.SessionPath!).AsSpan().SequenceEqual(before), "restore puts old file back");
    if (posesBefore is not null) Check(File.ReadAllBytes(posesPath).AsSpan().SequenceEqual(posesBefore), "restore puts old robot poses back");
}

static void Check(bool ok, string what)
{
    Console.WriteLine((ok ? "  ok   " : "  FAIL ") + what);
    if (!ok) Environment.Exit(1);
}

// Files next to a session.moon; editor and game backups keep theirs in a "chunks" folder one level up.
static Func<string, byte[]?> PartsFor(string sessionPath)
{
    string dir = Path.GetDirectoryName(sessionPath)!, up = Path.GetDirectoryName(dir)!;
    string[] folders = [dir, Path.Combine(up, "chunks"), up];
    return name => folders.Select(f => Path.Combine(f, name)).FirstOrDefault(File.Exists) is { } p ? File.ReadAllBytes(p) : null;
}

// The case that used to break: a backup is made, then the game goes on, writes new terrain/data files, deletes the old
// ones and moves its live.moon ahead. Restoring must give back exactly the old folder. Only use on a COPY.
static int RestoreAfterCleanup(string root)
{
    var store = new SaveStore(root);
    foreach (string key in store.LoadSlots().Where(s => s.CanEdit).Select(s => s.Key).ToList())
    {
        Console.WriteLine($"-- {key}");
        var slot = store.LoadSlots().First(s => s.Key == key);
        string dir = Path.GetDirectoryName(slot.SessionPath!)!;
        Dictionary<string, string> Snap() => Directory.EnumerateFiles(slot.SlotDir, "*", SearchOption.AllDirectories)
            .Where(f => Path.GetDirectoryName(f) is { } d && (d == slot.SlotDir || d == dir))
            .ToDictionary(f => Path.GetRelativePath(slot.SlotDir, f), f => MoonContainer.Hash(File.ReadAllBytes(f)));
        var needed = Manifest.Dependencies(slot.Data!.Raw, SessionData.PartsIn(dir)).Select(d => d.Name).ToHashSet();
        Check(needed.Count > 0 || !slot.Data.IsModern, $"save refers to {needed.Count} files");
        string backup = store.Backup(slot);
        var old = Snap();

        // "The game plays on": the save changes, every file the old one used is gone, side files are newer.
        foreach (string name in needed) File.Delete(Path.Combine(dir, name));
        foreach (string name in new[] { "live.moon", "claims.v1", "robot_poses.moon" })
            if (File.Exists(Path.Combine(dir, name))) File.WriteAllText(Path.Combine(dir, name), "newer");
        File.WriteAllText(Path.Combine(dir, "not-there-before.moon"), "did not exist before");
        File.WriteAllText(slot.SessionPath!, "broken");
        Check(!store.LoadSlots().First(s => s.Key == key).CanEdit, "save is unreadable now");

        var broken = store.LoadSlots().First(s => s.Key == key);
        Check(store.ListBackups(broken).Contains(backup), "backup is listed for the broken save");
        Check(store.CheckBackup(broken, backup) is { Missing: 0, Unusable: false }, "backup reports complete");
        store.Restore(broken, backup);
        var now = Snap();
        foreach (var (file, hash) in old)
            if (!now.TryGetValue(file, out string? h) || h != hash)
            {
                string name = Path.GetFileName(file);
                // Files no save refers to any more are not part of a backup.
                if (Manifest.IsChunkFile(name) && !needed.Contains(name)) continue;
                Check(false, $"{name} restored");
            }
        Check(!now.Keys.Any(f => f.EndsWith("not-there-before.moon")), "file that did not exist back then is gone");
        Check(store.LoadSlots().First(s => s.Key == key).CanEdit, $"save opens again, all {old.Count} files as before");
        Check(File.GetLastWriteTimeUtc(slot.SessionPath!) > DateTime.UtcNow.AddMinutes(-5), "restored session has a current date");

        // A backup without its files must be refused and leave the save alone.
        if (slot.Data.IsModern)
        {
            string chunks = Path.Combine(store.BackupRoot, key, "chunks"), away = chunks + "-away";
            Directory.Move(chunks, away);
            foreach (string name in needed) File.Delete(Path.Combine(dir, name));
            byte[] current = File.ReadAllBytes(slot.SessionPath!);
            bool inGameBackup = store.CheckBackup(slot, backup) is { Unusable: false };
            if (!inGameBackup)
            {
                try { store.Restore(slot, backup); Check(false, "incomplete backup refused"); }
                catch (InvalidOperationException) { Check(true, "incomplete backup refused"); }
                Check(File.ReadAllBytes(slot.SessionPath!).AsSpan().SequenceEqual(current), "save untouched after refusal");
            }
            else Console.WriteLine("  note files found in the game's own full backup");
            Directory.Move(away, chunks);
            store.Restore(slot, backup);
        }
    }
    Console.WriteLine("restore OK");
    return 0;
}

// Writes a value of its own next to the game's settings, reads it back and removes it.
static int Prefs()
{
    const string name = "MoonSweeperEditor.SelfTest", text = "1|12.5|16|ACH_A,ACH_B";
    var prefs = new RegistryPrefs();
    prefs.Write(name, text);
    bool ok = prefs.Read(name) == text;
    if (OperatingSystem.IsWindows())
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\DragDropGames\MoonSweepers", writable: true)!;
        foreach (string value in key.GetValueNames().Where(n => n.StartsWith(name))) key.DeleteValue(value);
    }
    ok &= prefs.Read(name) is null;
    Console.WriteLine(ok ? "ok" : "FAILED");
    return ok ? 0 : 1;
}

// Lists the achievements as the editor sees them. Changes nothing.
static int ShowAchievements()
{
    var list = Achievements.For(SaveStore.DefaultRoot).Read();
    foreach (var a in list.OrderBy(a => Achievements.Order(a.Id))) Console.WriteLine($"{a.State,-8} {Achievements.Section(a.Id),-12} {a.Id,-28} {a.Name} | {a.Description}");
    int unknown = list.Count(a => !Achievements.IsKnown(a.Id)), empty = list.Count(a => a.Name.Length == 0 || a.Description.Length == 0);
    Console.WriteLine($"{list.Count} achievements, {list.Count(a => a.State == AchievementState.Unlocked)} unlocked, {list.Count(a => a.State == AchievementState.Queued)} queued, {unknown} unknown to the editor, {empty} incomplete");
    return list.Count > 0 && unknown == 0 && empty == 0 ? 0 : 1;
}
