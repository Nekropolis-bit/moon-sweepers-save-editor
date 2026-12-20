using System.Buffers.Binary;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MoonSweeperEditor.Core;

public sealed class WalletEntry
{
    public required string Owner { get; init; }
    public decimal Dollars { get; set; }
    public decimal PendingKilograms { get; set; }
}

public sealed class OwnedTool
{
    public required string Id { get; init; }
    public int Value { get; set; }
}

public sealed class Inventory
{
    public required string Owner { get; init; }
    public int Header { get; set; }
    public List<OwnedTool> Tools { get; } = [];
}

public sealed class Hotbar
{
    public required string Owner { get; init; }
    public int Selected { get; set; }
    public List<string> Slots { get; } = [];

    /// <summary>The game refuses a save with the same tool in two slots: the active slot keeps it, otherwise the first one.</summary>
    internal void RemoveRepeats()
    {
        var order = Enumerable.Range(0, Slots.Count).OrderBy(i => i == Selected ? -1 : i);
        var seen = new HashSet<string>();
        foreach (int i in order)
            if (Slots[i].Length > 0 && !seen.Add(Slots[i])) Slots[i] = "";
    }
}

public sealed class Canister
{
    public required string Key { get; init; }
    public double Amount { get; set; }
    public double Capacity { get; set; }
    /// <summary>
    /// Added by the editor for a dust collector the game has not stored anything for yet. Written only once it holds
    /// something, so an untouched save stays byte-identical.
    /// </summary>
    public bool Added { get; init; }
}

public sealed class ToolLevel
{
    public required string Id { get; init; }
    public int Level { get; set; }
    public double Progress { get; set; }
}

public sealed class ToolLevelSet
{
    public required string Owner { get; init; }
    public string Equipped { get; set; } = "";
    public List<ToolLevel> Levels { get; } = [];
}

public sealed class TreeNode
{
    public required string Id { get; init; }
    public int Level { get; set; }
}

/// <summary>One lifetime counter in kilograms. Kind is a Loc key ("StatDelivered", "StatCarried", "StatLaunched").</summary>
public sealed class StatValue(string kind, string? player, int offset, double value)
{
    public string Kind { get; } = kind;
    public string? Player { get; } = player;
    public string Label => Player is null ? Loc.T(Kind) : Loc.T(Kind, Player);
    public int Offset { get; } = offset;
    public double Value { get; set; } = value;
}

public sealed class UpgradeTree
{
    public required string Owner { get; init; }
    public List<TreeNode> Nodes { get; } = [];
}

/// <summary>
/// A vehicle bought at a garage. Only the upgrade levels are editable; they are patched in place, so the
/// rest of the record (position, odometer, driver) stays byte for byte.
/// </summary>
public sealed class OwnedVehicle
{
    public int Garage { get; init; }
    /// <summary>Vehicle type, see <see cref="GameData.VehicleKinds"/>.</summary>
    public int Kind { get; init; }
    public required string Owner { get; init; }
    public required string OwnerName { get; init; }
    public double Odometer { get; init; }
    /// <summary>One level per upgrade, in the order of <see cref="GameData.VehicleUpgrades"/>.</summary>
    public required byte[] Levels { get; init; }
    /// <summary>Position of the first level byte in <see cref="SessionData.Stream"/>.</summary>
    public int LevelsOffset { get; init; }
    /// <summary>Start and length of the whole record in <see cref="SessionData.Stream"/>.</summary>
    public int RecordOffset { get; init; }
    public int RecordLength { get; init; }
    /// <summary>Remove the vehicle (and its hopper contents) when the save is built.</summary>
    public bool Delete { get; set; }
    /// <summary>Canister key of the vehicle's hopper.</summary>
    public string HopperKey => $"garage/{Garage}/{Kind}/{Owner}";
}

/// <summary>
/// An object placed in the world (machine, solar panel, robot home, ...):
///   int32 id, string owner, float x, float y, float z, float yaw, double stored kg, int32 n × (string who, decimal kg), int32 kind
/// Kept byte for byte; only removed when <see cref="Delete"/> is set.
/// </summary>
public sealed class PlacedObject
{
    public int Id { get; init; }
    public required string Owner { get; init; }
    public float X { get; init; }
    public float Y { get; init; }
    public float Z { get; init; }
    /// <summary>Structure kind, see <see cref="GameData.ObjectKinds"/>.</summary>
    public int Kind { get; init; }
    /// <summary>The whole record as stored in the save.</summary>
    public required byte[] Record { get; init; }
    public bool Delete { get; set; }

    /// <summary>True if the canister belongs to this object ("robot/&lt;id&gt;", "robotdock/&lt;id&gt;", ...).</summary>
    public bool OwnsCanister(string key)
    {
        int slash = key.IndexOf('/');
        return slash > 0 && key.AsSpan(slash + 1).SequenceEqual(Id.ToString(System.Globalization.CultureInfo.InvariantCulture))
            && key.AsSpan(0, slash).IndexOfAnyExceptInRange('a', 'z') < 0;
    }
}

/// <summary>
/// The player-state block of the decompressed session data. Everything before it (terrain, regions)
/// and after it (robots, scores, landmarks) is kept byte for byte.
///
///   [statistics, see ReadStats]                          directly in front, patched in place
///   wallet        int32 n × (string owner, decimal dollars, decimal pendingKilograms)
///   inventories   int32 n × (string owner, int32, int32 m × (string tool, int32))
///   piles         int32 nextId, int32 n × (int32, string, 57 bytes)
///   buildings     int32 nextId, int32 n × (int32 id, string owner, 7 × float, int32 kind), see PlacedObject
///   hotbars       int32 n × (string owner, int32 selected, int32 m × string tool)
///   canisters     int32 n × (string key, double amount, double capacity)
///   conveyors     int32 nextId, int32 n × (int32, string, 48 bytes, byte k, k × 24 bytes, byte)
///                 (before the 2026-11-16 update: 48 bytes only, no k and no trailing byte)
///   poses         int32 n × (int32 object id, 4 × float rotation, int32 supporting object or 0), then int32, int32
///   tool levels   int32 n × (string owner, string equipped, int32 m × (string tool, int32 level, double))
///   upgrade tree  int32 n × (string owner, int32 m × (string node, int32 level))
/// and behind it, see <see cref="ReadReferences"/>: anchors and switched-off robots
///
/// Strings and decimals use the .NET BinaryWriter layout. Offsets move between saves, so the block is
/// located by trying every "team" wallet entry and accepting only a parse that re-serializes byte-identically.
///
/// Since game version 1.1 the same data is split into the sections 10–18 of a <see cref="Manifest"/>. Joined in that
/// order they give the layout above (the tail ends with section 18), so both are read and written by the same code:
///   10 statistics, wallet, inventories · 11 piles · 12 buildings · 13 hotbars, canisters · 14 conveyors · 15 rotations
///   16 tool levels, upgrade tree, players, ... · 17 machines · 18 scores, radio, vehicles, ...
/// </summary>
public sealed class SessionData
{
    const int MinStatsSize = 21;
    static readonly byte[] TeamKey = [4, (byte)'t', (byte)'e', (byte)'a', (byte)'m'];
    // Tool and upgrade ids. The game itself uses "nailbrush" and "logi.transfer", but mods add their own
    // (upper case, several dots, ':' or '-'), so any short printable ASCII name is accepted. False matches
    // are still ruled out by the byte-identical round trip of the whole block.
    static readonly Regex IdPattern = new(@"^[\x21-\x7e]([\x20-\x7e]{0,126}[\x21-\x7e])?$", RegexOptions.Compiled);

    const int FirstSection = 10, LastSection = 18, SettingsSection = 19, ResearchSection = 21, OriginalBuildings = 41;

    /// <summary>The decompressed session as stored in session.moon.</summary>
    public byte[] Raw { get; }
    /// <summary>The player data that all offsets refer to: <see cref="Raw"/>, or the joined sections of a 1.1 save.</summary>
    public byte[] Stream { get; }
    /// <summary>True for a save of game version 1.1 or later.</summary>
    public bool IsModern => manifest is not null;
    public int Start { get; private set; }
    public int End { get; private set; }

    /// <summary>Lifetime statistics in front of the wallet (empty if the layout was not recognised).</summary>
    public List<StatValue> Stats { get; } = [];

    public List<WalletEntry> Wallet { get; } = [];
    public List<Inventory> Inventories { get; } = [];
    public List<Hotbar> Hotbars { get; } = [];
    public List<Canister> Canisters { get; } = [];
    public List<ToolLevelSet> ToolLevels { get; } = [];
    public List<UpgradeTree> Trees { get; } = [];
    /// <summary>Owned vehicles (empty if the save has none or the list was not recognised).</summary>
    public List<OwnedVehicle> Vehicles { get; } = [];
    /// <summary>Objects placed in the world, in save order.</summary>
    public List<PlacedObject> Objects { get; } = [];

    /// <summary>Number of regions of this moon (cleaned or not); 0 if the header was not recognised.</summary>
    public int RegionTotal { get; private init; }

    public int PileCount { get; private set; }
    public int BuildingCount => Objects.Count;
    public int ConveyorCount { get; private set; }

    /// <summary>Ids of the objects that are removed when the save is built (for side files like robot_poses.moon).</summary>
    public IReadOnlyList<int> DeletedObjectIds => [.. Objects.Where(o => o.Delete).Select(o => o.Id)];

    /// <summary>Research state; null in saves before 1.1 and in worlds without research (creative).</summary>
    public ResearchState? Research { get; private set; }

    /// <summary>True if a 1.1 save has research that was not recognised; it is kept as it is.</summary>
    public bool ResearchUnread => Research is null && manifest?.Has(ResearchSection) == true;

    /// <summary>World difficulty (0 standard, 1 relaxed, 2 challenging); null if the save has none.</summary>
    public byte? Difficulty { get; set; }

    /// <summary>Files that belong to the last <see cref="Build"/> and must be written before the session.</summary>
    public IReadOnlyDictionary<string, byte[]> NewParts { get; private set; } = new Dictionary<string, byte[]>();

    readonly Manifest? manifest;
    readonly Func<string, byte[]?> loadPart;
    readonly int[] sectionEnds = [];
    byte[] piles = [], conveyors = [], poses = [], regionLayout = [];
    const int PoseSize = 24, PoseSupport = 20;
    int nextObjectId;
    int vehicleListOffset = -1;
    bool legacyConveyors;

    // Since the game update of 2026-11-16 each conveyor ends with a byte count k, k extra 24-byte points
    // (belts with bends; straight belts have k = 0) and one more byte. Older saves have neither.
    static readonly bool[] ConveyorLayouts = [false, true];
    const int ConveyorBase = 48, ConveyorPoint = 24, MaxConveyorPoints = 64;

    SessionData(byte[] raw, byte[] stream, Manifest? manifest, int[] sectionEnds, Func<string, byte[]?> loadPart)
    {
        Raw = raw;
        Stream = stream;
        this.manifest = manifest;
        this.sectionEnds = sectionEnds;
        this.loadPart = loadPart;
        RegionTotal = ReadRegionTotal(raw);
    }

    // The session starts with: int32 version, string identity, int32 seed, string settings JSON, int32 regions.
    static int ReadRegionTotal(byte[] raw)
    {
        try
        {
            var r = new Reader(raw, 4);
            r.Text(); r.I32(); r.LongText();
            int n = r.I32();
            return n is > 0 and <= 4_000_000 ? n : 0;
        }
        catch (Exception e) when (e is FormatException or DecoderFallbackException) { return 0; }
    }

    int SectionEnd(int id) => sectionEnds[id - FirstSection];
    int SectionStart(int id) => id == FirstSection ? 0 : SectionEnd(id - 1);

    /// <summary>Reads the same save again, without any edits.</summary>
    public SessionData Reread() => Parse(Raw, loadPart);

    /// <summary>Loader for the files next to a session.moon.</summary>
    public static Func<string, byte[]?> PartsIn(string sessionDir) => name =>
    {
        string path = Path.Combine(sessionDir, name);
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    };

    /// <summary>Loads a session.moon together with the files it refers to.</summary>
    public static SessionData Load(string sessionPath) =>
        Parse(MoonContainer.ReadRaw(sessionPath), PartsIn(Path.GetDirectoryName(sessionPath)!));

    public WalletEntry? Team => Wallet.FirstOrDefault(w => w.Owner == "team");

    /// <summary>loadPart supplies the files a 1.1 save refers to (see <see cref="PartsIn"/>).</summary>
    public static SessionData Parse(byte[] raw, Func<string, byte[]?>? loadPart = null)
    {
        loadPart ??= _ => null;
        byte[] stream = raw;
        Manifest? manifest = null;
        int[] ends = [];
        if (Manifest.IsManifest(raw))
        {
            manifest = Manifest.Parse(raw, loadPart);
            using var joined = new MemoryStream();
            ends = new int[LastSection - FirstSection + 1];
            for (int id = FirstSection; id <= LastSection; id++)
            {
                joined.Write(manifest.Read(id));
                ends[id - FirstSection] = (int)joined.Length;
            }
            stream = joined.ToArray();
        }

        var found = new List<SessionData>();
        var deepest = (Offset: -1, Section: "");
        int from = 0;
        while (true)
        {
            int i = stream.AsSpan(from).IndexOf(TeamKey);
            if (i < 0) break;
            i += from;
            foreach (int start in CandidateStarts(stream, i))
            foreach (bool legacy in ConveyorLayouts)
            {
                if (manifest is not null && legacy) continue;
                var parsed = TryParse(new SessionData(raw, stream, manifest, ends, loadPart) { Start = start, legacyConveyors = legacy }, ref deepest);
                if (parsed is not null && !found.Any(f => f.Start == parsed.Start)) found.Add(parsed);
            }
            from = i + 1;
        }

        return found.Count switch
        {
            1 => found[0],
            0 when deepest.Offset >= 0 => throw new InvalidDataException(
                Loc.T("ErrNoPlayerData") + "\n" + Loc.T("ErrStoppedAt", deepest.Section, deepest.Offset)),
            0 => throw new InvalidDataException(Loc.T("ErrNoPlayerData")),
            _ => throw new InvalidDataException(Loc.T("ErrAmbiguous", found.Count)),
        };
    }

    // The wallet is normally written with "team" first; also allow a few entries in front of it.
    static IEnumerable<int> CandidateStarts(byte[] raw, int teamIndex)
    {
        int p = teamIndex;
        for (int k = 0; k < 4; k++)
        {
            if (p - 4 >= 0) yield return p - 4;
            int prev = -1;
            for (int len = 1; len <= 64; len++)
            {
                int c = p - 32 - len - 1;
                if (c < 4) break;
                if (raw[c] == len && IsPrintable(raw.AsSpan(c + 1, len))) { prev = c; break; }
            }
            if (prev < 0) yield break;
            p = prev;
        }
    }

    // deepest: the furthest point any candidate reached after a readable wallet, for the error message.
    static SessionData? TryParse(SessionData data, ref (int Offset, string Section) deepest)
    {
        int start = data.Start;
        var r = new Reader(data.Stream, start);
        try
        {
            data.Read(r);
            byte[] again = data.SerializeBlock();
            if (!again.AsSpan().SequenceEqual(data.Stream.AsSpan(start, data.End - start))) return null;
            data.ReadStats();
            data.ReadReferences();
            data.ReadVehicles();
            data.ReadWorldSettings();
            return data;
        }
        catch (Exception e) when (e is FormatException or ArgumentException or IndexOutOfRangeException or EndOfStreamException or DecoderFallbackException or OverflowException)
        {
            if (r.Section.Length > 0 && r.Pos - start > deepest.Offset) deepest = (r.Pos - start, r.Section);
            return null;
        }
    }

    /// <summary>In a 1.1 save each list must end exactly where its section does.</summary>
    void EndSection(Reader r, int id)
    {
        if (IsModern && r.Pos != SectionEnd(id)) throw new FormatException();
    }

    void Read(Reader r)
    {
        int n = r.Count(64);
        if (n == 0) throw new FormatException();
        for (int k = 0; k < n; k++)
            Wallet.Add(new WalletEntry { Owner = r.Text(), Dollars = r.Decimal(), PendingKilograms = r.Decimal() });

        r.Section = "inventories";
        n = r.Count(64);
        for (int k = 0; k < n; k++)
        {
            var inv = new Inventory { Owner = r.Text(), Header = r.I32() };
            int m = r.Count(256);
            for (int t = 0; t < m; t++) inv.Tools.Add(new OwnedTool { Id = r.Id(IdPattern), Value = r.I32() });
            Inventories.Add(inv);
        }
        EndSection(r, 10);

        r.Section = "piles";
        int s = r.Pos;
        r.I32();
        PileCount = r.Count(10_000_000);
        for (int k = 0; k < PileCount; k++) { r.I32(); r.Text(); r.Skip(57); }
        piles = r.Slice(s);
        EndSection(r, 11);

        r.Section = "buildings";
        nextObjectId = r.I32();
        n = r.Count(10_000_000);
        for (int k = 0; k < n; k++)
        {
            s = r.Pos;
            int id = r.I32();
            string owner = r.Text();
            float x = r.F32(), y = r.F32(), z = r.F32();
            r.Skip(12);
            for (int m = r.Count(10_000); m > 0; m--) { r.Text(); r.Decimal(); }
            int kind = r.I32();
            Objects.Add(new PlacedObject { Id = id, Owner = owner, X = x, Y = y, Z = z, Kind = kind, Record = r.Slice(s) });
        }
        EndSection(r, 12);

        r.Section = "hotbars";
        n = r.Count(64);
        for (int k = 0; k < n; k++)
        {
            var bar = new Hotbar { Owner = r.Text(), Selected = r.I32() };
            int m = r.Count(64);
            for (int t = 0; t < m; t++)
            {
                string slot = r.Text();
                if (slot.Length > 0 && !IdPattern.IsMatch(slot)) throw new FormatException();
                bar.Slots.Add(slot);
            }
            Hotbars.Add(bar);
        }

        r.Section = "canisters";
        n = r.Count(1_000_000);
        for (int k = 0; k < n; k++)
            Canisters.Add(new Canister { Key = r.Text(), Amount = r.F64(), Capacity = r.F64() });
        AddMissingCollectorSilos();

        EndSection(r, 13);

        r.Section = "conveyors";
        s = r.Pos;
        r.I32();
        ConveyorCount = r.Count(10_000_000);
        // 1.1 added rails and belt marks to the records; the section's length is known there, so they are not read.
        if (IsModern) r.Skip(SectionEnd(14) - r.Pos);
        else for (int k = 0; k < ConveyorCount; k++)
        {
            r.I32();
            r.Text();
            r.Skip(ConveyorBase);
            if (legacyConveyors) continue;
            int points = r.U8();
            if (points > MaxConveyorPoints) throw new FormatException();
            r.Skip(points * ConveyorPoint);
            r.U8();
        }
        conveyors = r.Slice(s);

        r.Section = "rotations";
        n = r.Count(10_000_000);
        s = r.Pos;
        r.Skip(checked(n * PoseSize));
        poses = r.Slice(s);
        EndSection(r, 15);
        s = r.Pos;
        r.Skip(8); // region grid and layout version
        regionLayout = r.Slice(s);

        r.Section = "tool levels";
        n = r.Count(64);
        for (int k = 0; k < n; k++)
        {
            var set = new ToolLevelSet { Owner = r.Text(), Equipped = r.Text() };
            int m = r.Count(256);
            for (int t = 0; t < m; t++)
                set.Levels.Add(new ToolLevel { Id = r.Id(IdPattern), Level = r.I32(), Progress = r.F64() });
            ToolLevels.Add(set);
        }

        r.Section = "upgrade tree";
        n = r.Count(64);
        for (int k = 0; k < n; k++)
        {
            var tree = new UpgradeTree { Owner = r.Text() };
            int m = r.Count(1024);
            for (int t = 0; t < m; t++) tree.Nodes.Add(new TreeNode { Id = r.Id(IdPattern), Level = r.I32() });
            Trees.Add(tree);
        }

        End = r.Pos;
    }

    // Statistics directly in front of the wallet:
    //   bool 1 | double delivered kg | int32 n × (string player, double carried kg) | double launched kg
    // Found by scanning backwards for a layout that ends exactly at the wallet; only patched in place.
    void ReadStats()
    {
        for (int p = Start - MinStatsSize; p >= Math.Max(0, Start - MinStatsSize - 1024); p--)
        {
            if (Stream[p] != 1) continue;
            try
            {
                var r = new Reader(Stream, p + 1);
                var offsets = new List<(string Kind, string? Player, int Offset)> { ("StatDelivered", null, r.Pos) };
                if (!Finite(r.F64())) continue;
                int n = r.Count(16);
                for (int k = 0; k < n; k++)
                {
                    string who = r.Text();
                    offsets.Add(("StatCarried", who, r.Pos));
                    if (!Finite(r.F64())) throw new FormatException();
                }
                offsets.Add(("StatLaunched", null, r.Pos));
                if (!Finite(r.F64()) || r.Pos != Start) continue;

                Stats.AddRange(offsets.Select(o => new StatValue(o.Kind, o.Player, o.Offset, BitConverter.ToDouble(Stream, o.Offset))));
                return;
            }
            catch (FormatException) { }
            catch (DecoderFallbackException) { }
        }

        static bool Finite(double v) => double.IsFinite(v) && v >= 0;
    }

    // Owned vehicles, somewhere after the block (game versions with per-vehicle upgrades):
    //   int32 n × (int32 garage, byte kind, string owner, string ownerName, byte, string driver,
    //              3 × float position, 4 × float rotation, double odometer, byte m, m × byte level)
    // The list is found by scanning the rest of the data for a run that matches this layout exactly;
    // if there is not exactly one, vehicles are left alone. Upgrade levels such as 1 0 0 0 at the end of a record look like
    // the count of a list of one that starts with the next vehicle, so the inside of a list that was found is skipped.
    const int MaxVehicles = 4096, MaxVehicleUpgrades = 16, MaxVehicleLevel = 20;

    /// <summary>
    /// The game keeps a dust collector's silo as canisters "garagesilo/&lt;id&gt;/&lt;owner&gt;" and writes the first one
    /// only when a vehicle is unloaded there, so a collector that was never used has none. One is added here (empty)
    /// to make it fillable; it has the same form as the entries the game writes itself.
    /// </summary>
    void AddMissingCollectorSilos()
    {
        foreach (var o in Objects)
        {
            double capacity = GameData.CollectorSiloCapacity(o.Kind);
            if (capacity <= 0) continue;
            string prefix = "garagesilo/" + o.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/";
            if (Canisters.Any(c => c.Key.StartsWith(prefix, StringComparison.Ordinal))) continue;
            Canisters.Add(new Canister { Key = prefix + "local", Capacity = capacity, Added = true });
        }
    }

    /// <summary>True if the save has vehicle hoppers but the vehicle list was not recognised.</summary>
    public bool VehiclesUnread => Vehicles.Count == 0 && Canisters.Any(c => c.Key.StartsWith("garage/", StringComparison.Ordinal));

    void ReadVehicles()
    {
        List<OwnedVehicle>? found = null;
        int foundAt = -1;
        for (int p = IsModern ? SectionStart(18) : End; p + 4 <= Stream.Length; p++)
        {
            int n = BinaryPrimitives.ReadInt32LittleEndian(Stream.AsSpan(p));
            if (n is < 1 or > MaxVehicles) continue;
            var list = TryReadVehicles(p);
            if (list is null) continue;
            if (found is not null) return; // ambiguous
            found = list;
            foundAt = p;
            p = list[^1].RecordOffset + list[^1].RecordLength - 1;
        }
        if (found is null) return;
        Vehicles.AddRange(found);
        vehicleListOffset = foundAt;
    }

    List<OwnedVehicle>? TryReadVehicles(int p)
    {
        try
        {
            var r = new Reader(Stream, p);
            int n = r.Count(MaxVehicles);
            var list = new List<OwnedVehicle>(n);
            Span<float> f = stackalloc float[7];
            for (int k = 0; k < n; k++)
            {
                int recordOffset = r.Pos;
                int garage = r.I32();
                if (garage is < 0 or > 100_000) return null;
                int kind = r.U8();
                string owner = r.Text();
                string ownerName = r.Text();
                if (owner.Length == 0 || !IdPattern.IsMatch(owner)) return null;
                if (r.U8() > 1) return null;
                r.Text();
                for (int i = 0; i < 7; i++)
                {
                    f[i] = r.F32();
                    if (!float.IsFinite(f[i])) return null;
                }
                double norm = Math.Sqrt(f[3] * f[3] + f[4] * f[4] + f[5] * f[5] + f[6] * f[6]);
                if (Math.Abs(norm - 1) > 0.02) return null;
                double odometer = r.F64();
                if (!double.IsFinite(odometer) || odometer < 0) return null;
                int m = r.U8();
                if (m is < 1 or > MaxVehicleUpgrades) return null;
                int offset = r.Pos;
                byte[] levels = r.Bytes(m);
                if (levels.Any(l => l > MaxVehicleLevel)) return null;
                list.Add(new OwnedVehicle
                {
                    Garage = garage, Kind = kind, Owner = owner, OwnerName = ownerName,
                    Odometer = odometer, Levels = levels, LevelsOffset = offset,
                    RecordOffset = recordOffset, RecordLength = r.Pos - recordOffset,
                });
            }
            return list;
        }
        catch (Exception e) when (e is FormatException or DecoderFallbackException)
        {
            return null;
        }
    }

    // Positions in the block written last: end of the inventories, piles, buildings, canisters, conveyors and poses.
    readonly int[] blockMarks = new int[6];

    byte[] SerializeBlock()
    {
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, new UTF8Encoding(false), leaveOpen: true))
        {
            w.Write(Wallet.Count);
            foreach (var e in Wallet) { w.Write(e.Owner); w.Write(e.Dollars); w.Write(e.PendingKilograms); }

            w.Write(Inventories.Count);
            foreach (var inv in Inventories)
            {
                w.Write(inv.Owner); w.Write(inv.Header); w.Write(inv.Tools.Count);
                foreach (var t in inv.Tools) { w.Write(t.Id); w.Write(t.Value); }
            }

            blockMarks[0] = (int)ms.Position;
            w.Write(piles);
            blockMarks[1] = (int)ms.Position;
            w.Write(nextObjectId); // ids of removed objects are not reused, like in the game
            var kept = Objects.Where(o => !o.Delete).ToList();
            w.Write(kept.Count);
            foreach (var o in kept) w.Write(o.Record);
            blockMarks[2] = (int)ms.Position;

            w.Write(Hotbars.Count);
            foreach (var bar in Hotbars)
            {
                w.Write(bar.Owner); w.Write(bar.Selected); w.Write(bar.Slots.Count);
                foreach (var slot in bar.Slots) w.Write(slot);
            }

            var deletedObjects = Objects.Where(o => o.Delete).ToList();
            var deletedHoppers = Vehicles.Where(v => v.Delete).Select(v => v.HopperKey).ToHashSet();
            var canisters = Canisters
                .Where(c => !(c.Added && c.Amount <= 0))
                .Where(c => !deletedHoppers.Contains(c.Key) && !deletedObjects.Any(o => o.OwnsCanister(c.Key)))
                .ToList();
            w.Write(canisters.Count);
            foreach (var c in canisters) { w.Write(c.Key); w.Write(c.Amount); w.Write(c.Capacity); }

            blockMarks[3] = (int)ms.Position;
            w.Write(conveyors);
            blockMarks[4] = (int)ms.Position;
            WritePoses(w, deletedObjects.Select(o => o.Id).ToHashSet());
            blockMarks[5] = (int)ms.Position;
            w.Write(regionLayout);

            w.Write(ToolLevels.Count);
            foreach (var set in ToolLevels)
            {
                w.Write(set.Owner); w.Write(set.Equipped); w.Write(set.Levels.Count);
                foreach (var l in set.Levels) { w.Write(l.Id); w.Write(l.Level); w.Write(l.Progress); }
            }

            w.Write(Trees.Count);
            foreach (var tree in Trees)
            {
                w.Write(tree.Owner); w.Write(tree.Nodes.Count);
                foreach (var node in tree.Nodes) { w.Write(node.Id); w.Write(node.Level); }
            }
        }
        return ms.ToArray();
    }

    /// <summary>The game refuses a save with the pose of an object that does not exist. What stood on a removed object stays where it is.</summary>
    void WritePoses(BinaryWriter w, HashSet<int> gone)
    {
        var kept = new List<byte[]>();
        for (int p = 0; p < poses.Length; p += PoseSize)
        {
            byte[] pose = poses.AsSpan(p, PoseSize).ToArray();
            if (gone.Contains(BinaryPrimitives.ReadInt32LittleEndian(pose))) continue;
            if (gone.Contains(BinaryPrimitives.ReadInt32LittleEndian(pose.AsSpan(PoseSupport))))
                BinaryPrimitives.WriteInt32LittleEndian(pose.AsSpan(PoseSupport), 0);
            kept.Add(pose);
        }
        w.Write(kept.Count);
        foreach (byte[] pose in kept) w.Write(pose);
    }

    // Lists behind the block that name objects by id. The game refuses the save if one of them names an object that is gone:
    //   anchors     int32 n × (int32 id, int32 kind, string owner, 4 × float, bool, 4 × float, int32 supporting object)
    //   robots off  int32 n × int32 object id        (no more entries than there are robots)
    //   players     int32 n × (string id, bool, 7 × float, byte, int64, bool, int32 m × int16)    ends section 16
    readonly List<(int Offset, int Id)> anchorSupports = [];
    readonly List<int> robotsOff = [];
    int robotsOffset = -1;

    /// <summary>False if the lists that refer to objects were not recognised; objects must not be removed then.</summary>
    public bool CanRemoveObjects { get; private set; }

    /// <summary>What refers to objects, for tests. Offset and length of anchors and robots inside section 16.</summary>
    public (IReadOnlyList<int> RobotsOff, IReadOnlyList<int> Supports, int Offset, int Length) References =>
        (robotsOff,
         [.. anchorSupports.Select(a => a.Id), .. Enumerable.Range(0, poses.Length / PoseSize).Select(k => BinaryPrimitives.ReadInt32LittleEndian(poses.AsSpan(k * PoseSize + PoseSupport)))],
         IsModern ? End - SectionStart(16) : End, referencesLength);
    int referencesLength;

    void ReadReferences()
    {
        var r = new Reader(Stream, End);
        // Older worlds store these lists from format 20, 21 and 22 on.
        int format = IsModern ? int.MaxValue : BinaryPrimitives.ReadInt32LittleEndian(Raw);
        try
        {
            if (format >= 20)
                for (int n = r.Count(10_000); n > 0; n--)
                {
                    r.I32(); r.I32(); r.Text();
                    r.Skip(33);
                    anchorSupports.Add((r.Pos, r.I32()));
                }
            if (format >= 21)
            {
                robotsOffset = r.Pos;
                for (int n = r.Count(10_000); n > 0; n--) robotsOff.Add(r.I32());
                referencesLength = r.Pos - End;
            }
            if (format >= 22)
                for (int n = r.Count(10_000); n > 0; n--) { r.Text(); r.Skip(39); r.Skip(r.Count(100_000) * 2); }
            EndSection(r, 16);
            CanRemoveObjects = true;
        }
        catch (Exception e) when (e is FormatException or DecoderFallbackException)
        {
            anchorSupports.Clear(); robotsOff.Clear();
            robotsOffset = -1;
        }
    }

    /// <summary>Replacements behind the block (offset, length, new bytes) that let go of removed objects.</summary>
    IEnumerable<(int Offset, int Length, byte[] Data)> ReleaseReferences(HashSet<int> gone)
    {
        foreach (var (offset, id) in anchorSupports)
            if (gone.Contains(id)) yield return (offset, 4, new byte[4]);

        if (robotsOffset >= 0 && robotsOff.Any(gone.Contains))
        {
            int[] kept = [.. robotsOff.Where(id => !gone.Contains(id))];
            yield return (robotsOffset, 4 + robotsOff.Count * 4, [.. new[] { kept.Length }.Concat(kept).SelectMany(BitConverter.GetBytes)]);
        }
    }

    // ---------------------------------------------------------------- tools and upgrades
    //
    // Tools, container levels and upgrades belong to the whole crew: when loading, the game merges the lists of all players
    // (highest level wins) into "local". Only worlds before 1.1 keep owned tools per player.

    static T? Own<T>(List<T> list, Func<T, string> owner) where T : class =>
        list.FirstOrDefault(x => owner(x) == "local") ?? list.FirstOrDefault();

    IEnumerable<Inventory> ToolInventories => IsModern ? Inventories : Own(Inventories, i => i.Owner) is { } own ? [own] : [];

    public bool OwnsTool(string id) => ToolInventories.Any(i => i.Tools.Any(t => t.Id == id));

    public void SetToolOwned(string id, bool owned)
    {
        if (owned == OwnsTool(id)) return;
        if (!owned) { foreach (var i in ToolInventories) i.Tools.RemoveAll(t => t.Id == id); return; }
        var own = Own(Inventories, i => i.Owner);
        if (own is null) Inventories.Add(own = new Inventory { Owner = "local" });
        own.Tools.Add(new OwnedTool { Id = id });
    }

    /// <summary>Container level of a tool; 0 = no container upgrade (the game then often has no entry at all).</summary>
    public int ToolContainerLevel(string id) => ToolLevels.SelectMany(s => s.Levels).Where(l => l.Id == id).Select(l => l.Level).DefaultIfEmpty().Max();

    public void SetToolContainerLevel(string id, int level)
    {
        foreach (var entry in ToolLevels.SelectMany(s => s.Levels).Where(l => l.Id == id && l.Level > level)) entry.Level = level;
        if (ToolContainerLevel(id) >= level || Own(ToolLevels, s => s.Owner) is not { } own) return;
        if (own.Levels.FirstOrDefault(l => l.Id == id) is { } mine) { mine.Level = level; return; }
        own.Levels.Add(new ToolLevel { Id = id, Level = level });
        own.Levels.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id)); // the order in which the game writes them
    }

    public int NodeLevel(string id) => Trees.SelectMany(t => t.Nodes).Where(n => n.Id == id).Select(n => n.Level).DefaultIfEmpty().Max();

    public void SetNodeLevel(string id, int level)
    {
        foreach (var tree in Trees)
            if (level == 0) tree.Nodes.RemoveAll(n => n.Id == id);
            else foreach (var node in tree.Nodes.Where(n => n.Id == id && n.Level > level)) node.Level = level;
        if (NodeLevel(id) >= level) return;
        var own = Own(Trees, t => t.Owner);
        if (own is null) Trees.Add(own = new UpgradeTree { Owner = "local" });
        if (own.Nodes.FirstOrDefault(n => n.Id == id) is { } mine) mine.Level = level;
        else own.Nodes.Add(new TreeNode { Id = id, Level = level });
    }

    /// <summary>
    /// What the game itself checks when loading, as far as the editor can change it. It refuses the whole save if one of
    /// these is wrong, so nothing is written with a problem that was not there before. Entries are for error messages only.
    /// </summary>
    public IReadOnlyList<string> Problems()
    {
        var found = new List<string>();
        void Require(bool good, string what) { if (!good) found.Add(what); }
        static bool Unique<T>(IEnumerable<T> items) { var seen = new HashSet<T>(); return items.All(seen.Add); }

        Require(Wallet.All(w => w.Dollars >= 0 && w.PendingKilograms >= 0) && Unique(Wallet.Select(w => w.Owner)), "team ledger");
        if (Stats.Count >= 2)
            Require(Stats[0].Value >= Stats[^1].Value && Stats[0].Value - Stats[^1].Value + 1e-6 >= (double)Wallet.Sum(w => w.PendingKilograms), "station totals");
        foreach (var bar in Hotbars)
            Require(bar.Slots.Count is 5 or 6 && bar.Selected >= 0 && bar.Selected < bar.Slots.Count && Unique(bar.Slots.Where(s => s.Length > 0)), "loadout");
        foreach (var inv in Inventories) Require(Unique(inv.Tools.Select(t => t.Id)), "tools");
        foreach (var set in ToolLevels)
            Require(Unique(set.Levels.Select(l => l.Id)) && set.Levels.All(l => l.Level is >= 0 and <= 64 && double.IsFinite(l.Progress) && l.Progress >= 0), "tool container");
        foreach (var tree in Trees)
            Require(Unique(tree.Nodes.Select(n => n.Id)) && tree.Nodes.All(n => n.Id.Length <= 64 && n.Level is >= 0 and <= 64), "upgrade tree");
        Require(Unique(Canisters.Select(c => c.Key)) && Canisters.All(c => double.IsFinite(c.Amount) && c.Amount >= 0 && c.Capacity > 0), "vehicle storage");

        var ids = Objects.Select(o => o.Id).ToHashSet();
        Require(ids.Count == Objects.Count, "structure id");
        for (int p = 0; p < poses.Length; p += PoseSize)
        {
            int support = BinaryPrimitives.ReadInt32LittleEndian(poses.AsSpan(p + PoseSupport));
            Require(ids.Contains(BinaryPrimitives.ReadInt32LittleEndian(poses.AsSpan(p))), "structure pose");
            Require(support == 0 || ids.Contains(support) || anchorSupports.Count > 0, "structure support");
        }
        Require(robotsOff.Count <= Objects.Count(o => GameData.IsRobot(o.Kind)), "robot settings");
        return found;
    }

    /// <summary>Research and difficulty have their own sections in 1.1 saves.</summary>
    void ReadWorldSettings()
    {
        if (manifest is null) return;
        if (manifest.Has(ResearchSection)) Research = ResearchState.Read(manifest.Read(ResearchSection), this);
        // The settings section ends with: byte creative, byte difficulty.
        if (manifest.Has(SettingsSection) && manifest.Read(SettingsSection) is [.., 0, <= 2 and var level]) Difficulty = level;
    }

    /// <summary>
    /// The game drops the save if more kilograms wait for payment than were delivered and not launched yet.
    /// Statistics: delivered kg, kg carried per player, launched kg.
    /// </summary>
    void KeepPendingBacked()
    {
        if (Stats.Count < 2) return;
        double needed = Stats[^1].Value + (double)Wallet.Sum(w => w.PendingKilograms);
        if (Stats[0].Value + 1e-6 < needed) Stats[0].Value = needed; // same tolerance as the game
    }

    /// <summary>Returns new decompressed session data with all edits applied. For 1.1 saves see also <see cref="NewParts"/>.</summary>
    public byte[] Build()
    {
        KeepPendingBacked();
        foreach (var bar in Hotbars) bar.RemoveRepeats();
        if (Objects.Any(o => o.Delete) && !CanRemoveObjects) throw new InvalidDataException(Loc.T("ErrObjectsUnread"));
        byte[] block = SerializeBlock();

        // Everything behind the block is kept, except for the vehicle levels (patched in place) and removed vehicles.
        byte[] tail = Stream.AsSpan(End).ToArray();
        foreach (var v in Vehicles)
            v.Levels.CopyTo(tail, v.LevelsOffset - End);
        var changes = ReleaseReferences(DeletedObjectIds.ToHashSet()).ToList();
        var removed = Vehicles.Where(v => v.Delete).ToList();
        if (removed.Count > 0)
        {
            changes.Add((vehicleListOffset, 4, BitConverter.GetBytes(Vehicles.Count - removed.Count)));
            changes.AddRange(removed.Select(v => (v.RecordOffset, v.RecordLength, Array.Empty<byte>())));
        }
        if (changes.Count > 0)
        {
            using var t = new MemoryStream();
            int from = End;
            foreach (var (offset, size, data) in changes.OrderBy(c => c.Offset))
            {
                t.Write(tail, from - End, offset - from);
                t.Write(data);
                from = offset + size;
            }
            t.Write(tail, from - End, Stream.Length - from);
            tail = t.ToArray();
        }

        var result = new byte[Start + block.Length + tail.Length];
        Stream.AsSpan(0, Start).CopyTo(result);
        block.CopyTo(result, Start);
        tail.CopyTo(result, Start + block.Length);

        foreach (var stat in Stats)
            BinaryPrimitives.WriteDoubleLittleEndian(result.AsSpan(stat.Offset), stat.Value);
        return manifest is null ? result : BuildManifest(result);
    }

    /// <summary>Cuts the edited player data back into its sections and puts them into a fresh copy of the directory.</summary>
    byte[] BuildManifest(byte[] edited)
    {
        var target = Manifest.Parse(Raw, loadPart);

        // Lengths after the edit. Sections 11, 14 and 17 never change; the others are measured from the written block.
        var lengths = new int[LastSection - FirstSection + 1];
        for (int id = FirstSection; id <= LastSection; id++) lengths[id - FirstSection] = SectionEnd(id) - SectionStart(id);
        lengths[10 - FirstSection] = blockMarks[0] + Start;
        lengths[12 - FirstSection] = blockMarks[2] - blockMarks[1];
        lengths[13 - FirstSection] = blockMarks[3] - blockMarks[2];
        lengths[15 - FirstSection] = blockMarks[5] - blockMarks[4];
        lengths[18 - FirstSection] -= Vehicles.Where(v => v.Delete).Sum(v => v.RecordLength);
        lengths[16 - FirstSection] = edited.Length - lengths.Where((_, i) => i != 16 - FirstSection).Sum();

        int at = 0;
        for (int id = FirstSection; id <= LastSection; id++)
        {
            int length = lengths[id - FirstSection];
            target.Replace(id, edited.AsSpan(at, length).ToArray());
            at += length;
        }

        var gone = DeletedObjectIds.ToHashSet();
        if (gone.Count > 0 && target.Has(OriginalBuildings))
            target.Replace(OriginalBuildings, WithoutOriginalBuildings(target.Read(OriginalBuildings), gone));
        if (Research is { } research)
            target.Replace(ResearchSection, research.Write(gone));
        if (Difficulty is { } level)
        {
            byte[] settings = [.. target.Read(SettingsSection)];
            settings[^1] = level;
            target.Replace(SettingsSection, settings);
        }

        NewParts = target.NewParts;
        return target.Build();
    }

    // Section 41 lists the buildings that came from a 1.0.7 world: n × (int32 object id, int32 kind), no count.
    // The game refuses the whole save if one of them no longer exists.
    static byte[] WithoutOriginalBuildings(byte[] section, HashSet<int> gone)
    {
        if (section.Length % 8 != 0) throw new InvalidDataException(Loc.T("ErrSectionDamaged", OriginalBuildings));
        using var ms = new MemoryStream(section.Length);
        for (int p = 0; p < section.Length; p += 8)
            if (!gone.Contains(BinaryPrimitives.ReadInt32LittleEndian(section.AsSpan(p)))) ms.Write(section, p, 8);
        return ms.ToArray();
    }

    static bool IsPrintable(ReadOnlySpan<byte> s)
    {
        foreach (byte ch in s)
            if (ch is < 0x20 or > 0x7e) return false;
        return true;
    }

    sealed class Reader(byte[] data, int pos)
    {
        static readonly UTF8Encoding Strict = new(false, throwOnInvalidBytes: true);

        public int Pos { get; private set; } = pos;
        public string Section { get; set; } = "";
        readonly int start = pos;

        ReadOnlySpan<byte> Take(int n)
        {
            if (n < 0 || Pos + n > data.Length) throw new FormatException();
            var span = data.AsSpan(Pos, n);
            Pos += n;
            return span;
        }

        public void Skip(int n) => Take(n);
        public byte U8() => Take(1)[0];
        public int I32() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));
        public double F64() => BinaryPrimitives.ReadDoubleLittleEndian(Take(8));
        public float F32() => BinaryPrimitives.ReadSingleLittleEndian(Take(4));
        public byte[] Bytes(int n) => Take(n).ToArray();

        public int Count(int max)
        {
            int n = I32();
            if (n < 0 || n > max) throw new FormatException();
            return n;
        }

        public decimal Decimal()
        {
            var s = Take(16);
            int lo = BinaryPrimitives.ReadInt32LittleEndian(s), mid = BinaryPrimitives.ReadInt32LittleEndian(s[4..]);
            int hi = BinaryPrimitives.ReadInt32LittleEndian(s[8..]), flags = BinaryPrimitives.ReadInt32LittleEndian(s[12..]);
            if ((flags & 0x7F00FFFF) != 0 || ((flags >> 16) & 0xFF) > 28) throw new FormatException();
            return new decimal([lo, mid, hi, flags]);
        }

        /// <summary>Skips a string of any length.</summary>
        public void LongText()
        {
            int len = 0, shift = 0;
            while (true)
            {
                if (shift > 28) throw new FormatException();
                byte b = Take(1)[0];
                len |= (b & 0x7F) << shift;
                shift += 7;
                if (b < 0x80) break;
            }
            Take(len);
        }

        public string Text()
        {
            int len = 0, shift = 0;
            while (true)
            {
                if (shift > 28) throw new FormatException();
                byte b = Take(1)[0];
                len |= (b & 0x7F) << shift;
                shift += 7;
                if (b < 0x80) break;
            }
            if (len > 512) throw new FormatException();
            string s = Strict.GetString(Take(len));
            foreach (char ch in s)
                if (char.IsControl(ch)) throw new FormatException();
            return s;
        }

        public string Id(Regex pattern)
        {
            string s = Text();
            if (!pattern.IsMatch(s)) throw new FormatException();
            return s;
        }

        public byte[] Slice(int from) => data.AsSpan(from, Pos - from).ToArray();

        public override string ToString() => $"@0x{Pos:X} (start 0x{start:X})";
    }
}
