using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace MoonSweeperEditor.Core;

/// <summary>Which of the game's world lists a slot belongs to.</summary>
public enum SlotFamily { Normal, Creative, Legacy }

public sealed class SaveSlot
{
    public required string Name { get; init; }
    public required string SlotDir { get; init; }

    /// <summary>True for a slot of the "Mars Sweepers" mod (MarsSweepers\Release\saves), which uses the same file format.</summary>
    public bool IsMars { get; init; }

    /// <summary>Unique name across both planets; used for editor backups and to reselect the slot.</summary>
    public string Key => IsMars ? "mars-" + Name : Name;

    /// <summary>"slot-normal-1" and "slot-creative-1" since game version 1.1; "slot-1" is a world of 1.0.x.</summary>
    public SlotFamily Family { get; init; } = SlotFamily.Legacy;

    /// <summary>Name the player gave the world (1.1).</summary>
    public string? WorldName { get; init; }
    public string? SessionPath { get; init; }
    public double? Dollars { get; init; }
    public int? Regions { get; init; }
    public double? PlaySeconds { get; init; }
    public DateTime? LastPlayed { get; init; }
    public SessionData? Data { get; init; }
    public string? Error { get; init; }

    public int Number => int.TryParse(Name.AsSpan(Name.LastIndexOf('-') + 1), out int n) ? n : int.MaxValue;
    public bool CanEdit => Error is null && Data is not null;
    public string SlotJsonPath => Path.Combine(SlotDir, "slot.json");
    public string WorldJsonPath => Path.Combine(SlotDir, "world.json");
    public string Title => IsMars ? Loc.T("MarsSlotTitle", Number)
        : Family switch
        {
            SlotFamily.Legacy => Loc.T("LegacySlotTitle", Number),
            SlotFamily.Creative => Loc.T("CreativeSlotTitle", WorldName ?? Loc.T("WorldTitle", Number)),
            _ => WorldName ?? Loc.T("WorldTitle", Number),
        };

    /// <summary>Short tag next to the name: game version or mod.</summary>
    public string Badge => IsMars ? "MARS" : Family == SlotFamily.Legacy ? "1.0" : Family == SlotFamily.Creative ? Loc.T("BadgeCreative") : "1.1";
    public string BadgeAccent => IsMars ? GameArt.Red : Family == SlotFamily.Legacy ? GameArt.Grey : Family == SlotFamily.Creative ? GameArt.Pink : GameArt.Green;

    /// <summary>Cleaned share of the moon, 0 to 1.</summary>
    public double Cleaned => Data is { RegionTotal: > 0 } d && Regions is { } r ? Math.Clamp((double)r / d.RegionTotal, 0, 1) : 0;

    public string BalanceText => Data?.Team is { } t ? Format.Money(t.Dollars) : Dollars is { } d ? Format.Money((decimal)d) : "–";
    public string PlayTimeText => PlaySeconds is { } s ? Format.Duration(s) : "–";
    public string LastPlayedText => LastPlayed?.ToString("g", Loc.Instance.Culture) ?? "–";
    public string RegionsText => Regions?.ToString("N0", Loc.Instance.Culture) ?? "–";

    public static SaveSlot Load(string slotDir, bool isMars = false)
    {
        string name = Path.GetFileName(slotDir);
        string? session = FindSession(slotDir);

        double? dollars = null, playSeconds = null;
        int? regions = null;
        DateTime? lastPlayed = null;
        try
        {
            var json = JsonNode.Parse(File.ReadAllText(Path.Combine(slotDir, "slot.json")))!;
            dollars = json["dollars"]?.GetValue<double>();
            regions = json["regions"]?.GetValue<int>();
            playSeconds = json["playSeconds"]?.GetValue<double>();
            if (json["lastPlayedTicks"]?.GetValue<long>() is long ticks and > 0 and < 3155378975999999999)
                lastPlayed = new DateTime(ticks, DateTimeKind.Utc).ToLocalTime();
        }
        catch (Exception) { /* slot.json is only the menu preview */ }

        string? worldName = null;
        try { worldName = JsonNode.Parse(File.ReadAllText(Path.Combine(slotDir, "world.json")))!["name"]?.GetValue<string>(); }
        catch (Exception) { /* only worlds since 1.1 have one */ }

        SessionData? data = null;
        string? error = null;
        if (session is null) error = Loc.T("ErrNoSession");
        else
        {
            try { data = SessionData.Load(session); }
            catch (Exception ex) { error = ex.Message; }
        }

        return new SaveSlot
        {
            Name = name, SlotDir = slotDir, SessionPath = session, IsMars = isMars, Family = FamilyOf(name),
            WorldName = string.IsNullOrWhiteSpace(worldName) ? null : worldName.Trim(),
            Dollars = dollars, Regions = regions, PlaySeconds = playSeconds, LastPlayed = lastPlayed,
            Data = data, Error = error,
        };
    }

    static SlotFamily FamilyOf(string name) =>
        name.StartsWith("slot-normal-", StringComparison.OrdinalIgnoreCase) ? SlotFamily.Normal
        : name.StartsWith("slot-creative-", StringComparison.OrdinalIgnoreCase) ? SlotFamily.Creative
        : SlotFamily.Legacy;

    // The session lives in a per-account subfolder (64 hex chars) of the slot folder.
    static string? FindSession(string slotDir) =>
        Directory.EnumerateDirectories(slotDir)
            .Select(d => Path.Combine(d, "session.moon"))
            .Where(File.Exists)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();

    /// <summary>Rewrites only the "difficulty" number in world.json, leaving the rest unchanged.</summary>
    public static void WriteDifficulty(string worldJsonPath, byte difficulty)
    {
        string text = File.ReadAllText(worldJsonPath);
        string updated = Regex.Replace(text, @"(""difficulty""\s*:\s*)\d+", m => m.Groups[1].Value + difficulty.ToString(CultureInfo.InvariantCulture));
        if (updated != text) AtomicWrite(worldJsonPath, new UTF8Encoding(false).GetBytes(updated));
    }

    /// <summary>Rewrites only the "dollars" number in slot.json, leaving the rest unchanged.</summary>
    public static void WriteDollars(string slotJsonPath, double dollars)
    {
        string text = File.ReadAllText(slotJsonPath);
        string value = dollars.ToString("R", CultureInfo.InvariantCulture);
        if (!value.Contains('.') && !value.Contains('E')) value += ".0";
        string updated = Regex.Replace(text, @"(""dollars""\s*:\s*)-?[0-9.eE+-]+", m => m.Groups[1].Value + value);
        AtomicWrite(slotJsonPath, new UTF8Encoding(false).GetBytes(updated));
    }

    public static void AtomicWrite(string path, byte[] data)
    {
        string tmp = path + ".editor-tmp";
        File.WriteAllBytes(tmp, data);
        File.Move(tmp, path, overwrite: true);
    }
}

public static class Format
{
    static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");
    static CultureInfo Ui => Loc.Instance.Culture;

    public static string Money(decimal value) => "$ " + value.ToString("N2", Ui);
    public static string Number(double value, int decimals = 2) => value.ToString("N" + decimals, Ui);

    public static string Duration(double seconds)
    {
        var t = TimeSpan.FromSeconds(seconds);
        return $"{(int)t.TotalHours} h {t.Minutes:00} min";
    }

    public static bool TryParseDecimal(string text, out decimal value)
    {
        text = text.Replace("$", "").Replace(" ", "").Replace(" ", "").Trim();
        // The UI language's format first ("1,234.56" en / "1.234,56" de), then the other one.
        if (decimal.TryParse(text, NumberStyles.Number, Ui, out value)) return true;
        if (text.Contains(','))
            return decimal.TryParse(text, NumberStyles.Number, De, out value);
        if (text.Count(c => c == '.') > 1)
            return decimal.TryParse(text, NumberStyles.Number, De, out value);
        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
    }

    public static bool TryParseDouble(string text, out double value)
    {
        value = 0;
        if (!TryParseDecimal(text, out decimal d)) return false;
        value = (double)d;
        return true;
    }
}
