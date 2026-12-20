using MoonSweeperEditor.Core;

namespace MoonSweeperEditor;

/// <summary>One achievement on the page. Nothing here belongs to the save, so it never marks the editor as changed.</summary>
public sealed class AchievementRow(Achievement a, string accent) : Row
{
    public string Id => a.Id;
    public string Name => a.Name.Length > 0 ? a.Name : a.Id;
    public string Description => Achievements.Describe(a);
    public string Icon => Achievements.Icon(a.Id);
    public bool Unlocked => a.State == AchievementState.Unlocked;
    public bool Queued => a.State == AchievementState.Queued;
    public bool Locked => a.State == AchievementState.Locked;
    public bool Hidden => a.Hidden;
    public string Accent => Unlocked ? accent : Queued ? GameArt.Cyan : "#5B6478";
    public string When => Queued ? Loc.T("AchQueuedHint")
        : a.UnlockedAt > 0 ? Loc.T("AchDate", DateTimeOffset.FromUnixTimeSeconds(a.UnlockedAt).LocalDateTime.ToString("d", Loc.Instance.Culture)) : "";
    public string WhenAccent => Queued ? GameArt.Cyan : GameArt.Gold;
    public bool HasWhen => When.Length > 0;
}

/// <summary>Filter chip above the list.</summary>
public sealed class AchievementFilter(string key, string icon, Func<int> count) : Row
{
    public string Name => Loc.T(key);
    public string Icon { get; } = icon;
    public int Count => count();
}

/// <summary>The Achievements page: the list as the game and Steam have it, and the chosen filter.</summary>
public sealed class AchievementsVm : Row
{
    List<AchievementRow> rows = [];
    int filter;
    AchievementProblem problem;
    string otherProblem = "";

    public AchievementsVm() => Filters =
    [
        new("All", "layers", () => rows.Count),
        new("AchLocked", "lock", () => rows.Count(r => r.Locked)),
        new("AchQueued", "clock", () => rows.Count(r => r.Queued)),
        new("AchUnlocked", "trophy", () => rows.Count(r => r.Unlocked)),
    ];

    public IReadOnlyList<AchievementRow> Rows => rows;
    public IReadOnlyList<AchievementFilter> Filters { get; }
    public IReadOnlyList<SectionVm> Sections { get; private set; } = [];

    public int Filter
    {
        get => filter;
        set
        {
            if (value < 0 || value == filter) return;
            filter = value;
            ShowRows();
        }
    }

    public bool Loaded => rows.Count > 0;
    public bool Failed => !Loaded && ProblemText.Length > 0;
    public string ProblemText => problem != AchievementProblem.None ? Loc.T(problem.ToString()) : otherProblem;
    public int UnlockedCount => rows.Count(r => r.Unlocked);
    public int QueuedCount => rows.Count(r => r.Queued);
    public double Fraction => rows.Count == 0 ? 0 : (double)UnlockedCount / rows.Count;
    public string CountText => Loc.T("AchCount", UnlockedCount, rows.Count);
    public bool AnyQueued => QueuedCount > 0;
    public string QueuedText => Loc.T("AchQueuedCount", QueuedCount);
    public IReadOnlyList<string> LockedIds => [.. rows.Where(r => r.Locked).Select(r => r.Id)];
    public IReadOnlyList<string> QueuedIds => [.. rows.Where(r => r.Queued).Select(r => r.Id)];
    public bool CanUnlockAll => rows.Any(r => r.Locked);

    public void Load(Achievements source)
    {
        (problem, otherProblem) = (AchievementProblem.None, "");
        try { rows = [.. source.Read().OrderBy(a => Achievements.Order(a.Id)).Select(a => new AchievementRow(a, Accent(a.Id)))]; }
        catch (AchievementException ex) { rows = []; problem = ex.Problem; }
        catch (Exception ex) { rows = []; otherProblem = ex.Message; }
        ShowRows();
    }

    static string Accent(string id) => Achievements.Sections.First(s => s.Key == Achievements.Section(id)).Accent;

    void ShowRows()
    {
        var shown = rows.Where(r => filter switch { 1 => r.Locked, 2 => r.Queued, 3 => r.Unlocked, _ => true });
        // "done / all" only makes sense while everything is shown.
        Sections = SectionVm.Group(shown, Achievements.Sections, r => Achievements.Section(r.Id), r => filter == 0 ? (r.Unlocked ? 1 : 0, 1) : (0, 0));
        Refresh();
    }

    /// <summary>All texts again (after a language switch, or new data).</summary>
    public void Refresh()
    {
        RaiseAll();
        foreach (var row in Filters.Concat<Row>(Sections).Concat(rows)) row.RaiseAll();
    }
}
