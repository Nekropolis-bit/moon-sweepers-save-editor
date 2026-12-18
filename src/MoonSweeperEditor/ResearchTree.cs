using MoonSweeperEditor.Core;

namespace MoonSweeperEditor;

/// <summary>One research project of a 1.1 world: a node of the tree.</summary>
public sealed class ResearchRow(ResearchInfo info, bool done) : Row
{
    readonly bool saved = done;
    bool done = done;

    public string Id { get; } = info.Id;
    public string Name => info.Name;
    /// <summary>The name for the narrow boxes of the tree; long German words are split where it reads well.</summary>
    public string NodeName => Name.Replace("kehrmaschine", "kehr-\nmaschine");
    public string MaterialKey => info.Material;
    public string Material => Loc.T(info.Material);
    public string Info => info.Info;
    public string Icon => GameArt.ResearchIcon(Id);

    /// <summary>Place in the tree of its stage, in columns and rows.</summary>
    public int Column { get; } = ResearchMap.Place(info.Id).Column;
    public double Line { get; } = ResearchMap.Place(info.Id).Line;

    /// <summary>The projects this one needs, and the ones that need it. Filled by <see cref="ResearchBoard"/>.</summary>
    public IReadOnlyList<ResearchRow> Needs { get; internal set; } = [];
    public IReadOnlyList<ResearchRow> LeadsTo { get; internal set; } = [];
    public bool HasNeeds => Needs.Count > 0;
    public bool HasLeadsTo => LeadsTo.Count > 0;

    public IReadOnlyList<UnlockItem> Unlocks => GameData.UnlocksOf(Id);
    public bool HasUnlocks => Unlocks.Count > 0;

    /// <summary>Needed projects of other stages; they have no line in this stage's tree.</summary>
    public string Outside
    {
        get
        {
            var other = Needs.Where(n => n.MaterialKey != MaterialKey).ToList();
            return other.Count == 0 ? "" : "← " + string.Join(", ", other.Select(n => n.Name));
        }
    }
    public bool HasOutside => Outside.Length > 0;

    IEnumerable<ResearchRow> Missing => Needs.Where(n => !n.done);

    public bool Done
    {
        get => done;
        set
        {
            if (!Set(ref done, value)) return;
            RaiseState();
            foreach (var r in LeadsTo) r.RaiseState();
        }
    }
    /// <summary>Not finished, but everything it needs is.</summary>
    public bool Open => !done && !Missing.Any();
    public bool Waiting => !done && Missing.Any();

    public string StateIcon => done ? "check" : Open ? "unlock" : "lock";
    public string StateAccent => done ? GameArt.Green : Open ? GameArt.Gold : GameArt.Grey;
    public string StateText => done ? Loc.T("ResearchDone") : Open ? Loc.T("ResearchCanStart") : Loc.T("ResearchNeeds", string.Join(", ", Missing.Select(r => r.Name)));
    public string ToggleText => Loc.T(done ? "ResearchUndo" : Waiting ? "ResearchDoAll" : "ResearchDo");
    public string StageAccent => GameArt.ResearchSections.First(s => s.Key == MaterialKey).Accent;
    public string Accent => done ? StageAccent : GameArt.Grey;

    /// <summary>What the lab of this world is doing with it ("" = nothing).</summary>
    public string Lab { get; internal set; } = "";
    public bool InLab => Lab.Length > 0 && !done;
    public string LabText => InLab ? Loc.T(Lab) : "";

    /// <summary>The upgrades this project unlocks, with the level that goes with it.</summary>
    internal IReadOnlyList<(NodeRow Node, int Level)> Upgrades { get; set; } = [];

    /// <summary>
    /// Researched, but the upgrade itself is not bought. Research only allows buying it: without the upgrade there is no
    /// jetpack, and faster belts stay locked.
    /// </summary>
    public bool UpgradesMissing => done && Upgrades.Any(u => u.Node.Level < u.Level);
    public bool ShowUpgrades => done && Upgrades.Count > 0;
    public string UpgradeText => !ShowUpgrades ? "" : UpgradesMissing
        ? Loc.T("UpgradesMissing", List(Upgrades.Where(u => u.Node.Level < u.Level)))
        : Loc.T("UpgradesReady", List(Upgrades));

    static string List(IEnumerable<(NodeRow Node, int Level)> upgrades) =>
        string.Join(", ", upgrades.Select(u => u.Node.Name + (u.Node.Max > 1 ? " " + u.Level : "")));

    internal void RaiseState()
    {
        foreach (string name in new[] { nameof(Open), nameof(Waiting), nameof(StateIcon), nameof(StateAccent), nameof(StateText), nameof(ToggleText), nameof(Accent), nameof(InLab), nameof(LabText), nameof(UpgradesMissing), nameof(ShowUpgrades), nameof(UpgradeText) })
            Raise(name);
    }

    /// <summary>True if this differs from the save; only those projects are written.</summary>
    public bool Changed => done != saved;
}

/// <summary>All projects of a world and the rules between them.</summary>
public sealed class ResearchBoard
{
    readonly Dictionary<string, ResearchRow> byId;
    /// <summary>Per upgrade: the user's own level, and what it was raised to here (-1 = not raised).</summary>
    readonly Dictionary<NodeRow, (int Before, int RaisedTo)> raised = [];
    bool raiseUpgrades = true;

    /// <summary>Set the upgrades a project unlocks together with it.</summary>
    public bool RaiseUpgrades { get => raiseUpgrades; set { raiseUpgrades = value; UpdateUpgrades(); } }

    public IReadOnlyList<ResearchRow> Rows { get; }

    public ResearchBoard(ResearchState state, IReadOnlyCollection<NodeRow> nodes)
    {
        Rows = [.. GameData.Research.Select(p => new ResearchRow(p, state.IsDone(p.Id)))];
        byId = Rows.ToDictionary(r => r.Id);
        foreach (var p in GameData.Research)
        {
            byId[p.Id].Needs = [.. p.Needs.Select(n => byId[n])];
            byId[p.Id].LeadsTo = [.. GameData.Research.Where(x => x.Needs.Contains(p.Id)).Select(x => byId[x.Id])];
            byId[p.Id].Upgrades = [.. GameData.NodeLevelsOf(p.Id).Join(nodes, u => u.Id, n => n.Id, (u, n) => (n, u.Level))];
        }
        foreach (string id in state.Queue) if (byId.TryGetValue(id, out var queued)) queued.Lab = "LabQueued";
        if (byId.TryGetValue(state.Active, out var active)) active.Lab = "LabActive";
        foreach (var users in Rows.SelectMany(r => r.Upgrades.Select(u => (u.Node, Row: r))).ToLookup(x => x.Node, x => x.Row))
        {
            raised[users.Key] = (users.Key.Level, -1);
            users.Key.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(NodeRow.Level)) foreach (var r in users) r.RaiseState(); };
        }
    }

    /// <summary>Finishes a project together with everything it needs, or takes it back together with everything that builds on it.</summary>
    public void Set(ResearchRow row, bool done)
    {
        Mark(row, done);
        UpdateUpgrades();
    }

    public void SetAll(IEnumerable<ResearchRow> rows, bool done)
    {
        foreach (var r in rows) Mark(r, done);
        UpdateUpgrades();
    }

    static void Mark(ResearchRow row, bool done)
    {
        row.Done = done;
        foreach (var next in done ? row.Needs : row.LeadsTo)
            if (next.Done != done) Mark(next, done);
    }

    /// <summary>
    /// Research alone changes nothing the player has: it only allows buying the upgrade. So the upgrades go up with the
    /// projects finished here, and back to the user's own level if those are taken back again. Never lowered otherwise.
    /// </summary>
    void UpdateUpgrades()
    {
        var needed = Rows.Where(r => raiseUpgrades && r.Done && r.Changed).SelectMany(r => r.Upgrades)
            .GroupBy(u => u.Node).ToDictionary(g => g.Key, g => g.Max(u => u.Level));
        foreach (var node in raised.Keys.ToList())
        {
            var (before, raisedTo) = raised[node];
            if (node.Level != raisedTo) before = node.Level; // the user's own choice
            node.Level = Math.Max(before, needed.GetValueOrDefault(node));
            raised[node] = (before, node.Level > before ? node.Level : -1);
        }
    }

    /// <summary>Sets the upgrades of a project that was already finished in the save.</summary>
    public static void BuyUpgrades(ResearchRow row)
    {
        foreach (var (node, level) in row.Upgrades) if (node.Level < level) node.Level = level;
    }

    public Dictionary<string, bool> Changes => Rows.Where(r => r.Changed).ToDictionary(r => r.Id, r => r.Done);
}

/// <summary>Layout of the tree: where each project stands, and the lines between them. Sizes in pixels.</summary>
public static class ResearchMap
{
    public const double NodeHeight = 60, LineHeight = 76, MinGap = 34, MaxNodeWidth = 250;

    // Column = how many projects of the same stage come first. Arranged like in the game's research lab.
    static readonly Dictionary<string, (int Column, double Line)> Places = new()
    {
        ["brushes"] = (0, 3), ["brooms"] = (1, 1), ["packaging"] = (1, 3.5), ["decks"] = (1, 4.6),
        ["suit1"] = (2, 0), ["garage"] = (2, 1), ["widebrooms"] = (2, 2), ["robots1"] = (2, 3), ["junctions"] = (2, 4), ["energy"] = (2, 5), ["market1"] = (2, 6),
        ["rideon"] = (3, 1), ["extrawide"] = (3, 2), ["robots2"] = (3, 3.5), ["chamber"] = (3, 4.5),

        ["solartwin"] = (0, 0), ["containers2"] = (0, 1), ["buildkit"] = (0, 2), ["transport"] = (0, 3), ["junctions3"] = (0, 4),
        ["press"] = (1, 0), ["collector2"] = (1, 1), ["catwalks1"] = (1, 2),

        ["telescopic"] = (0, 0), ["levels"] = (0, 1), ["sorter"] = (0, 2), ["solartracker"] = (0, 3), ["lunar"] = (1, 0), ["crusher"] = (1, 2.5),

        ["storage"] = (0, .5), ["handvac"] = (0, 2), ["exchange"] = (0, 3), ["prohandling"] = (1, 0), ["furnace"] = (1, 1), ["handvac2"] = (1, 2),

        ["suit2"] = (0, 0), ["forming"] = (0, 1), ["mega"] = (0, 2), ["joonas"] = (1, 1), ["tuning3"] = (1, 2),

        ["finishes"] = (0, 0), ["exo"] = (0, 1), ["express"] = (0, 2.5), ["crawler"] = (0, 4), ["hyper"] = (1, 2), ["satellite"] = (1, 3), ["leviathan"] = (1, 4),
    };

    public static (int Column, double Line) Place(string id) => Places[id];

    public static double Height(IReadOnlyCollection<ResearchRow> rows) => rows.Count == 0 ? 0 : rows.Max(r => r.Line) * LineHeight + NodeHeight;

    /// <summary>Width of a node and of the gap between two columns.</summary>
    public static (double Node, double Gap) Widths(IReadOnlyCollection<ResearchRow> rows, double width)
    {
        int columns = rows.Count == 0 ? 1 : rows.Max(r => r.Column) + 1;
        double node = Math.Clamp((width - MinGap * (columns - 1)) / columns, 90, MaxNodeWidth);
        double gap = columns == 1 ? MinGap : Math.Clamp((width - node * columns) / (columns - 1), MinGap, 110);
        return (node, gap);
    }

    /// <summary>A line from a project to one that needs it, as the corners of a bent path.</summary>
    public sealed record Link(ResearchRow From, ResearchRow To, (double X, double Y)[] Corners);

    /// <summary>Solid: both researched. Dashed: possible next. Grey: still locked. The chosen project's lines are stronger.</summary>
    public static (string Colour, byte Opacity, double Width, bool Dashed) StyleOf(Link link, ResearchRow? selected)
    {
        bool chosen = link.From == selected || link.To == selected;
        double width = chosen ? 3 : 2;
        return link.From.Done && link.To.Done ? (link.To.StageAccent, chosen ? (byte)255 : (byte)170, width, false)
            : link.From.Done ? (GameArt.Gold, chosen ? (byte)255 : (byte)200, width, true)
            : (chosen ? "#C7D0E6" : "#5D6A8C", chosen ? (byte)230 : (byte)200, width, false);
    }

    public static IEnumerable<Link> Links(IReadOnlyCollection<ResearchRow> rows, double width)
    {
        var (node, gap) = Widths(rows, width);
        foreach (var to in rows)
        {
            var from = to.Needs.Where(rows.Contains).OrderBy(r => r.Line).ToList();
            for (int i = 0; i < from.Count; i++)
            {
                // Every project has its own channel for the upright part, so lines of two projects never lie on each other.
                var starters = rows.Where(r => r.Column == from[i].Column && r.LeadsTo.Any(rows.Contains)).OrderBy(r => r.Line).ToList();
                double x0 = from[i].Column * (node + gap) + node, x1 = to.Column * (node + gap);
                double y0 = from[i].Line * LineHeight + NodeHeight / 2, y1 = to.Line * LineHeight + NodeHeight / 2 + (i - (from.Count - 1) / 2.0) * 14;
                double bend = x0 + gap * (starters.Count - starters.IndexOf(from[i])) / (starters.Count + 1);
                yield return new Link(from[i], to, Math.Abs(y0 - y1) < 1 ? [(x0, y0), (x1, y1)] : [(x0, y0), (bend, y0), (bend, y1), (x1, y1)]);
            }
        }
    }
}
