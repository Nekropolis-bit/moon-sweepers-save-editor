using System.ComponentModel;
using System.Runtime.CompilerServices;
using MoonSweeperEditor.Core;

namespace MoonSweeperEditor;

/// <summary>
/// Base for editable rows; every change marks the editor as dirty. Translated labels are computed on read,
/// so <see cref="RaiseAll"/> after a language switch refreshes them.
/// </summary>
public abstract class Row : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public static event Action? AnyChanged;

    /// <summary>While true, writes from bindings are ignored (item containers are being rebuilt).</summary>
    public static bool Frozen { get; set; }

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (Frozen || EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Raise(name);
        AnyChanged?.Invoke();
        return true;
    }

    protected void Raise(string? name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void RaiseAll() => Raise(string.Empty);
}

/// <summary>A titled group of rows on a page, with its progress. Level tells how far a row is (reached, of).</summary>
public sealed class SectionVm(string key, string icon, string accent, IReadOnlyList<Row> rows, Func<Row, (int Done, int Of)> level) : Row
{
    public string Key { get; } = key;
    public string Title => Loc.T(Key);
    public string Icon { get; } = icon;
    public string Accent { get; } = accent;
    public IReadOnlyList<Row> Rows { get; } = rows;
    public string Count
    {
        get { var (done, of) = Sum(); return of == 0 ? "" : $"{done} / {of}"; }
    }
    public double Fraction
    {
        get { var (done, of) = Sum(); return of == 0 ? 0 : (double)done / of; }
    }

    (int, int) Sum() => (Rows.Sum(r => level(r).Done), Rows.Sum(r => level(r).Of));

    public static List<SectionVm> Group<T>(IEnumerable<T> rows, IEnumerable<(string Key, string Icon, string Accent)> sections,
        Func<T, string> sectionOf, Func<T, (int, int)> level) where T : Row
    {
        var groups = rows.ToLookup(sectionOf);
        return [.. sections.Where(s => groups[s.Key].Any())
            .Select(s => new SectionVm(s.Key, s.Icon, s.Accent, [.. groups[s.Key]], r => level((T)r)))];
    }
}

/// <summary>Key figures of the loaded world, shown on the overview page and in the sidebar.</summary>
public sealed class OverviewVm : Row
{
    public string World { get; set; } = "";
    public string Badge { get; set; } = "";
    public string BadgeAccent { get; set; } = GameArt.Grey;
    public string Difficulty { get; set; } = "";
    public bool HasDifficulty => Difficulty.Length > 0;
    public string LastPlayed { get; set; } = "–";
    public string PlayTime { get; set; } = "–";
    public string Money { get; set; } = "–";
    public double Cleaned { get; set; }
    public string CleanedText { get; set; } = "–";
    public string Regions { get; set; } = "–";
    public double Research { get; set; }
    public string ResearchText { get; set; } = "–";
    public double Upgrades { get; set; }
    public string UpgradesText { get; set; } = "–";
    public double Tools { get; set; }
    public string ToolsText { get; set; } = "–";
    public string Vehicles { get; set; } = "–";
    public string Objects { get; set; } = "–";
    public string Launched { get; set; } = "–";
    public string Storage { get; set; } = "–";
    public string StorageHint { get; set; } = "";
    public string State { get; set; } = "";
    public string StateAccent { get; set; } = GameArt.Green;
}

/// <summary>Hotbar / equipped-tool choice; "" is the empty slot.</summary>
public sealed record Choice(string Id)
{
    public string Name => Id.Length == 0 ? Loc.T("EmptySlot")
        : GameData.IsGameTool(Id) ? GameData.ToolName(Id) : GameData.ToolName(Id) + " · Mod";
    public override string ToString() => Name;
}

public sealed class WalletRow(WalletEntry e) : Row
{
    decimal dollars = e.Dollars, pending = e.PendingKilograms;

    public string Owner { get; } = e.Owner;
    public bool IsTeam => Owner == "team";
    public bool IsOther => !IsTeam;
    public string Label => IsTeam ? Loc.T("TeamAccount") : Loc.T("PlayerAccount", Owner);
    public decimal Dollars { get => dollars; set => Set(ref dollars, Math.Max(0, value)); }
    public decimal PendingKilograms { get => pending; set => Set(ref pending, Math.Max(0, value)); }
}

public sealed class StatRow(StatValue s) : Row
{
    double value = s.Value;

    public int Offset { get; } = s.Offset;
    public string Label => s.Label;
    public double Value { get => value; set => Set(ref this.value, Math.Max(0, value)); }
}

public sealed class ToolRow : Row
{
    bool owned;
    int level;

    public required string Id { get; init; }
    public bool Upgradable { get; init; }
    public bool AlwaysOwned { get; init; }

    public string Name => GameData.ToolName(Id);
    public string Icon => GameArt.ToolIcon(Id);
    public string Accent => Owned ? GameArt.Violet : GameArt.Grey;
    public bool ShowLevel => Upgradable;
    public int Max => GameData.MaxToolLevel;
    public int Min => GameData.MinToolLevel;
    public string StateText => AlwaysOwned ? Loc.T("StarterTool") : Loc.T(Owned ? "ToolOwned" : "ToolNotOwned");
    /// <summary>Added by a mod: not part of the game's own tool list.</summary>
    public bool IsMod => !GameData.IsGameTool(Id);
    public string? ModTip => IsMod ? Loc.T("ModToolTip") : null;
    public bool CanToggle => !AlwaysOwned;

    public bool Owned { get => owned; set { if (Set(ref owned, value)) { Raise(nameof(Accent)); Raise(nameof(StateText)); } } }
    public int Level { get => level; set => Set(ref level, Math.Clamp(value, GameData.MinToolLevel, GameData.MaxToolLevel)); }

    int shownLevel;

    /// <summary>True once the user picked another level. The save's own value (which mods may push past 3)
    /// is only replaced then.</summary>
    public bool LevelChanged => level != shownLevel;

    internal void InitState(bool isOwned, int savedLevel)
    {
        owned = isOwned;
        level = shownLevel = Math.Clamp(savedLevel, GameData.MinToolLevel, GameData.MaxToolLevel);
    }
}

public sealed class NodeRow : Row
{
    int level;

    public required string Id { get; init; }
    public required string CategoryKey { get; init; }

    public string Category => IsMod ? "" : Loc.T(CategoryKey);
    public string Name => GameData.NodeName(Id);
    public string Icon => GameArt.NodeIcon(Id);
    public string Info => IsMod ? Id : GameArt.NodeInfo(Id);
    /// <summary>Bright once bought.</summary>
    public string Accent => level == 0 ? GameArt.Grey : SectionAccent;
    string SectionAccent => GameArt.NodeSections.FirstOrDefault(s => s.Key == (IsMod ? "CatMod" : CategoryKey)).Accent ?? GameArt.Violet;
    /// <summary>Added by a mod: not part of the game's own upgrade tree.</summary>
    public bool IsMod => !GameData.IsGameNode(Id);
    public string? ModTip => IsMod ? Loc.T("ModNodeTip") : null;
    public int Level
    {
        get => level;
        set { if (Set(ref level, Math.Clamp(value, 0, Math.Max(Max, savedLevel)))) { Raise(nameof(LevelText)); Raise(nameof(Accent)); } }
    }
    /// <summary>The game's highest level.</summary>
    public int Max => GameData.NodeMax(Id);
    public string LevelText => level == 0 ? Loc.T("NotBought") : IsMod ? Loc.T("LevelN", level) : Loc.T("LevelOf", level, Max);

    int savedLevel;

    /// <summary>True once the user picked another level; untouched nodes (including mod nodes) stay as saved.</summary>
    public bool LevelChanged => level != savedLevel;

    internal void InitLevel(int lvl) => level = savedLevel = lvl;
}

/// <summary>World difficulty as the save stores it.</summary>
public sealed record DifficultyChoice(byte Level)
{
    public string Name => Loc.T("Difficulty" + Level);
    public override string ToString() => Name;
}

/// <summary>One owned vehicle with its upgrade levels.</summary>
public sealed class VehicleRow : Row
{
    bool delete;

    public VehicleRow(OwnedVehicle v)
    {
        Kind = v.Kind;
        OwnerName = App.MaskUser ? "<player>" : v.OwnerName.Replace("**", "").Trim();
        // The save may have one more byte than there are upgrades (the vehicle's container since 1.1); it is kept as it is.
        for (int i = 0; i < v.Levels.Length && i < GameData.VehicleUpgrades.Count; i++) Upgrades.Add(new VehicleUpgradeRow(v.Kind, i, v.Levels[i]));
    }

    public int Kind { get; }
    public string OwnerName { get; }
    public List<VehicleUpgradeRow> Upgrades { get; } = [];
    /// <summary>The upgrades this vehicle can have.</summary>
    public IReadOnlyList<VehicleUpgradeRow> Available => [.. Upgrades.Where(u => u.Available)];
    public bool NoUpgrades => !Upgrades.Any(u => u.Available);
    public bool HasUpgrades => !NoUpgrades;
    public string Icon => GameArt.VehicleIcon(Kind);
    public string Accent => Delete ? GameArt.Red : GameArt.Cyan;

    public string Name => GameData.FindVehicleKind(Kind)?.Name ?? Loc.T("VehicleUnknown", Kind);
    public string Subtitle => OwnerName.Length > 0 ? Loc.T("VehicleOwner", OwnerName) : "";
    /// <summary>Remove the vehicle when saving.</summary>
    public bool Delete { get => delete; set { if (Set(ref delete, value)) Raise(nameof(Accent)); } }

    public void MaxAll()
    {
        foreach (var u in Upgrades) u.Level = u.Max;
    }
}

/// <summary>One object placed in the world; only kinds known to be safe can be marked for removal.</summary>
public sealed class ObjectRow(PlacedObject o, bool canRemove) : Row
{
    bool delete;

    public int Id { get; } = o.Id;
    public int Kind { get; } = o.Kind;
    public string Name => GameData.FindObjectKind(Kind)?.Name ?? Loc.T("ObjectUnknown", Kind);
    public string Icon => GameArt.ObjectIcon(Kind);
    public string Position { get; } = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{o.X:0.0}, {o.Y:0.0}, {o.Z:0.0}");
    public bool CanDelete => canRemove && GameData.FindObjectKind(Kind)?.CanDelete == true;
    public string Note => CanDelete ? (delete ? Loc.T("ObjectWillBeRemoved") : "") : Loc.T("ObjectNotSupported");
    public bool Delete
    {
        get => delete;
        set { if (Set(ref delete, value && CanDelete)) Raise(nameof(Note)); }
    }
}

/// <summary>World filter entry; Kind null means all.</summary>
public sealed record ObjectKindChoice(int? Kind, int Count)
{
    public string Icon => Kind is { } k ? GameArt.ObjectIcon(k) : "layers";
    public string Name => Kind is not { } k ? Loc.T("All") : GameData.FindObjectKind(k)?.Name ?? Loc.T("ObjectUnknown", k);
    public override string ToString() => Name;
}

public sealed class VehicleUpgradeRow : Row
{
    readonly int index, savedLevel, kind;
    int level;

    public VehicleUpgradeRow(int kind, int index, int saved)
    {
        this.index = index;
        this.kind = kind;
        // Unknown upgrades (a later game version with more than 7) can't go higher than the save has them;
        // a saved level above the known maximum is taken as the maximum.
        Max = Math.Max(saved, index < GameData.VehicleUpgrades.Count ? GameData.VehicleUpgradeMax(kind, index) : 0);
        level = savedLevel = saved;
    }

    public int Max { get; }
    public bool Available => Max > 0;
    public string Name => index < GameData.VehicleUpgrades.Count ? GameData.VehicleUpgrades[index].Name : $"#{index + 1}";
    string Id => index < GameData.VehicleUpgrades.Count ? GameData.VehicleUpgrades[index].Id : "";
    public string Icon => GameArt.VehicleUpgradeIcon(Id);
    public string Info => GameArt.VehicleUpgradeInfo(Id);
    public string Note => Available ? "" : Loc.T(GameData.FindVehicleKind(kind)?.HasUpgrades == false ? "VehicleNoUpgrades" : "VehicleNoHopper");

    public int Level
    {
        get => level;
        set { if (Set(ref level, Math.Clamp(value, 0, Max))) Raise(nameof(LevelText)); }
    }
    public string LevelText => Available ? Loc.T("VehicleLevel", level, Max) : "–";

    /// <summary>True once the user picked another level; untouched upgrades stay as saved.</summary>
    public bool LevelChanged => level != savedLevel;
}

public sealed class CanisterRow(Canister c) : Row
{
    double amount = c.Amount;

    public string Key { get; } = c.Key;
    public string KindKey { get; } = GameData.CanisterKindKey(c.Key);
    public string Kind => Loc.T(KindKey);
    public string Icon => GameArt.StorageIcon(KindKey);
    /// <summary>What it belongs to: the vehicle for a hopper, otherwise the object's number.</summary>
    public string Label
    {
        get
        {
            var parts = Key.Split('/');
            if (KindKey == "KindGarage" && parts.Length > 2 && int.TryParse(parts[2], out int kind))
                return GameData.FindVehicleKind(kind)?.Name ?? Loc.T("VehicleUnknown", kind);
            return Kind + (parts.Length > 1 ? " #" + parts[1] : "");
        }
    }
    public double FillShare => Capacity > 0 ? amount / Capacity : 0;
    public double Capacity { get; } = c.Capacity;
    public double Amount
    {
        get => amount;
        set { if (Set(ref amount, Math.Clamp(value, 0, Math.Max(0, Capacity)))) { Raise(nameof(Fill)); Raise(nameof(FillShare)); } }
    }
    public string Fill => Capacity > 0 ? (amount / Capacity).ToString("P0", Loc.Instance.Culture) : "–";
}

public sealed class HotbarSlotRow : Row
{
    readonly int index;
    readonly IReadOnlyList<HotbarSlotRow> all;
    readonly NodeRow? belt;
    string tool;

    /// <summary>all: the whole hotbar. belt: the "Tool Belt" upgrade; the first two slots are always there, each level adds one.</summary>
    public HotbarSlotRow(int index, string tool, IReadOnlyList<HotbarSlotRow> all, NodeRow? belt)
    {
        (this.index, this.tool, this.all, this.belt) = (index, tool, all, belt);
        if (belt is not null) belt.PropertyChanged += (_, _) => { Raise(nameof(Locked)); Raise(nameof(Accent)); };
    }

    public string Label => Loc.T("HotbarSlot", index + 1);
    public string Number => (index + 1).ToString();
    /// <summary>The slot is not there yet in the game.</summary>
    public bool Locked => belt is not null && index > Math.Max(1, belt.Level);
    public string LockedText => Loc.T("HotbarLocked", index);
    public string Accent => Locked ? GameArt.Grey : GameArt.Violet;

    /// <summary>
    /// The game refuses a save with the same tool in two slots, so a tool moves instead of being there twice. Putting one
    /// into a slot that is still locked also raises the Tool Belt.
    /// </summary>
    public string Tool
    {
        get => tool;
        set
        {
            if (!Set(ref tool, value ?? "") || tool.Length == 0) return;
            foreach (var other in all) if (other != this && other.tool == tool) other.Tool = "";
            if (Locked) belt!.Level = index;
        }
    }
}

/// <summary>Storage filter entry; KindKey "" means all.</summary>
public sealed record KindChoice(string KindKey, int Count)
{
    public string Icon => KindKey.Length == 0 ? "layers" : GameArt.StorageIcon(KindKey);
    public string Name => KindKey.Length == 0 ? Loc.T("All") : Loc.T(KindKey);
    public override string ToString() => Name;
}
