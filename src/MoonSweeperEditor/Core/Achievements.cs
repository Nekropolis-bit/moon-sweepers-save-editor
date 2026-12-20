using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace MoonSweeperEditor.Core;

public enum AchievementState
{
    Locked,
    /// <summary>On the game's own list, but Steam does not have it yet: the game reports it at its next start.</summary>
    Queued,
    Unlocked,
}

public sealed class Achievement
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public bool Hidden { get; init; }
    public AchievementState State { get; init; }
    /// <summary>Unix time, 0 if Steam does not have it.</summary>
    public long UnlockedAt { get; init; }
}

/// <summary>Why the achievements cannot be read or changed; the name is also the key of the text shown for it.</summary>
public enum AchievementProblem { None, AchNoSteam, AchNoProgress, AchGameRunning, AchProtonRunning }

public sealed class AchievementException(AchievementProblem problem) : Exception(Loc.T(problem.ToString()))
{
    public AchievementProblem Problem { get; } = problem;
}

/// <summary>
/// The game keeps its own list of reached achievements, next to its settings and separate from the saves:
///
///   MoonCleaners.Achievements.&lt;SteamID&gt; = "1|dust kg|sections|deposits|launches|earned|spent|ACH_A,ACH_B,…"
///
/// Right after starting it compares that list with Steam and reports what Steam does not have yet. The editor only changes
/// this list; it never talks to Steam. What Steam already has is read from the files the Steam client keeps on disk.
/// </summary>
public sealed class Achievements(GamePrefs prefs, string? steam, string backups)
{
    const int AppId = 5335510, Fields = 8;
    const long FirstAccount = 76561197960265728;

    /// <summary>Tests: the game's settings and the Steam folder to use instead of the real ones.</summary>
    public static (GamePrefs Prefs, string Steam)? Override { get; set; }

    /// <param name="root">The game's data folder; under Proton it lies inside the Wine prefix.</param>
    public static Achievements For(string root)
    {
        string backups = Path.Combine(root, "EditorBackups", "achievements");
        if (Override is { } o) return new Achievements(o.Prefs, o.Steam, backups);
        string path = root.Replace('\\', '/');
        int prefix = path.LastIndexOf("/drive_c/", StringComparison.Ordinal);
        return new Achievements(OperatingSystem.IsWindows() || prefix < 0 ? new RegistryPrefs() : new WinePrefs(path[..prefix] + "/user.reg"), FindSteam(), backups);
    }

    public List<Achievement> Read()
    {
        var (_, fields, account) = Progress();
        var mine = fields[^1].Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        var onSteam = OnSteam(account);
        var list = new List<Achievement>();
        foreach (var (stat, bit, a) in Schema())
        {
            string id = a.Text("name");
            var display = a.Child("display");
            bool unlocked = onSteam is null ? mine.Contains(id) : onSteam.ContainsKey((stat, bit));
            list.Add(new Achievement
            {
                Id = id,
                Name = display.Language("name"),
                Description = display.Language("desc"),
                Hidden = display.Number("hidden") != 0 || display.Text("hidden") == "1",
                State = unlocked ? AchievementState.Unlocked : mine.Contains(id) ? AchievementState.Queued : AchievementState.Locked,
                UnlockedAt = onSteam?.GetValueOrDefault((stat, bit)) ?? 0,
            });
        }
        return list;
    }

    /// <summary>Puts achievements on the game's list, or takes them off again as long as Steam does not have them.</summary>
    public void Change(IEnumerable<string> ids, bool unlock)
    {
        if (Override is null)
        {
            if (SaveStore.IsGameRunning()) throw new AchievementException(AchievementProblem.AchGameRunning);
            // Wine keeps the registry in memory and writes it when its server ends, over any change made in between.
            if (OperatingSystem.IsLinux() && System.Diagnostics.Process.GetProcessesByName("wineserver").Length > 0)
                throw new AchievementException(AchievementProblem.AchProtonRunning);
        }

        var (name, fields, _) = Progress();
        var states = Read().ToDictionary(a => a.Id, a => a.State);
        var list = fields[^1].Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
        foreach (string id in ids.SelectMany(id => unlock ? Included(id) : Including(id)).Where(states.ContainsKey).Distinct())
        {
            if (unlock && !list.Contains(id)) list.Add(id);
            if (!unlock && states[id] == AchievementState.Queued) list.Remove(id);
        }
        string before = string.Join('|', fields);
        fields[^1] = string.Join(',', list);
        string after = string.Join('|', fields);
        if (after == before) return;

        Directory.CreateDirectory(backups);
        File.WriteAllText(Path.Combine(backups, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture) + ".txt"), before);
        prefs.Write(name, after);
        if (prefs.Read(name) != after) throw new IOException(Loc.T("AchNotWritten"));
    }

    (string Name, string[] Fields, long Account) Progress()
    {
        if (steam is null) throw new AchievementException(AchievementProblem.AchNoSteam);
        foreach (long account in Accounts())
        {
            string name = "MoonCleaners.Achievements." + account.ToString(CultureInfo.InvariantCulture);
            if (prefs.Read(name)?.Split('|') is { Length: Fields } fields && fields[0] == "1") return (name, fields, account);
        }
        throw new AchievementException(AchievementProblem.AchNoProgress);
    }

    // ---------------------------------------------------------------- Steam's files (read only)

    static string? FindSteam()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string?[] places =
        [
            Path.Combine(home, ".steam", "steam"),
            Path.Combine(home, ".local", "share", "Steam"),
            Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam"),
            Path.Combine(home, "snap", "steam", "common", ".local", "share", "Steam"),
        ];
        if (OperatingSystem.IsWindows())
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            places = [key?.GetValue("SteamPath") as string];
        }
        return places.FirstOrDefault(p => p is not null && File.Exists(SchemaFile(p)));
    }

    static string SchemaFile(string steam) => Path.Combine(steam, "appcache", "stats", $"UserGameStatsSchema_{AppId}.bin");

    /// <summary>Accounts on this computer, the signed-in or last used one first.</summary>
    IEnumerable<long> Accounts()
    {
        if (OperatingSystem.IsWindows() && Override is null)
        {
            using var active = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\ActiveProcess");
            if (active?.GetValue("ActiveUser") is int id and not 0)
            {
                // Signed in: never fall back to somebody else's progress.
                yield return FirstAccount + (uint)id;
                yield break;
            }
        }
        string file = Path.Combine(steam!, "config", "loginusers.vdf");
        if (!File.Exists(file)) yield break;
        var users = Regex.Matches(File.ReadAllText(file), @"""(7656119\d{10})""\s*\{([^}]*)\}").Select(m =>
        {
            long Value(string key) => long.TryParse(Regex.Match(m.Groups[2].Value, $@"""{key}""\s*""(\d+)""", RegexOptions.IgnoreCase).Groups[1].Value, out long v) ? v : 0;
            return (Id: long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), Recent: Value("MostRecent"), Time: Value("Timestamp"));
        });
        foreach (var user in users.OrderByDescending(u => u.Recent).ThenByDescending(u => u.Time)) yield return user.Id;
    }

    IEnumerable<(string Stat, int Bit, KeyValues Achievement)> Schema()
    {
        foreach (var (stat, values) in KeyValues.Read(SchemaFile(steam!)).Child("stats").Children)
            foreach (var (bit, a) in values.Child("bits").Children)
                if (int.TryParse(bit, out int n) && a.Text("name").Length > 0) yield return (stat, n, a);
    }

    /// <summary>What the account has on Steam, with the time; null if Steam has no file about it.</summary>
    Dictionary<(string, int), long>? OnSteam(long account)
    {
        string file = Path.Combine(steam!, "appcache", "stats", $"UserGameStats_{account - FirstAccount}_{AppId}.bin");
        if (!File.Exists(file)) return null;
        var found = new Dictionary<(string, int), long>();
        foreach (var (stat, values) in KeyValues.Read(file).Children)
        {
            uint bits = (uint)values.Number("data");
            for (int bit = 0; bit < 32; bit++)
                if ((bits >> bit & 1) != 0) found[(stat, bit)] = (uint)values.Child("AchievementTimes").Number(bit.ToString(CultureInfo.InvariantCulture));
        }
        return found;
    }

    /// <summary>Steam's binary KeyValues: byte type, name, value; 0 = group, 1 = text, 2 = int32, 3 = float, 7 = uint64, 8 = end.</summary>
    sealed class KeyValues
    {
        static readonly KeyValues None = new();
        readonly Dictionary<string, object> values = new(StringComparer.OrdinalIgnoreCase);

        public IEnumerable<(string Key, KeyValues Value)> Children => values.Where(v => v.Value is KeyValues).Select(v => (v.Key, (KeyValues)v.Value));
        public KeyValues Child(string key) => values.GetValueOrDefault(key) as KeyValues ?? None;
        public string Text(string key) => values.GetValueOrDefault(key) as string ?? "";
        public int Number(string key) => values.GetValueOrDefault(key) is int i ? i : 0;
        /// <summary>A text that is either plain or given per language.</summary>
        public string Language(string key) => Text(key) is { Length: > 0 } plain ? plain : Child(key).Text("english");

        /// <summary>Contents of the one group a file consists of.</summary>
        public static KeyValues Read(string file)
        {
            byte[] data = File.ReadAllBytes(file);
            int at = 0;
            return Group(data, ref at).Children.Select(c => c.Value).FirstOrDefault() ?? None;
        }

        static KeyValues Group(byte[] data, ref int at)
        {
            var group = new KeyValues();
            while (at < data.Length && data[at++] is var type and not 8)
            {
                string key = String(data, ref at);
                switch (type)
                {
                    case 0: group.values[key] = Group(data, ref at); break;
                    case 1: group.values[key] = String(data, ref at); break;
                    case 2: group.values[key] = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(at)); at += 4; break;
                    case 3: at += 4; break;
                    case 7: at += 8; break;
                    default: throw new InvalidDataException($"KeyValues {type}");
                }
            }
            return group;
        }

        static string String(byte[] data, ref int at)
        {
            int start = at;
            while (data[at] != 0) at++;
            return Encoding.UTF8.GetString(data, start, at++ - start);
        }
    }

    // ---------------------------------------------------------------- texts and order

    /// <summary>Goals of the same counter. The game raises the counter to the highest one on its list, which reaches the lower ones too.</summary>
    static readonly string[][] Chains =
    [
        ["ACH_DUST_10KG", "ACH_DUST_100KG", "ACH_DUST_1000KG", "ACH_DUST_10000KG"],
        ["ACH_FIRST_REGION", "ACH_TEN_REGIONS", "ACH_SECTIONS_100", "ACH_SECTIONS_1000", "ACH_SECTIONS_10000"],
        ["ACH_FIRST_DEPOSIT", "ACH_DEPOSITS_100", "ACH_DEPOSITS_1000", "ACH_DEPOSITS_10000"],
        ["ACH_FIRST_LAUNCH", "ACH_TEN_LAUNCHES"],
        ["ACH_EARN_1000", "ACH_EARN_10000", "ACH_EARN_100000", "ACH_EARN_1000000"],
        ["ACH_SPEND_10000", "ACH_SPEND_100000", "ACH_SPEND_1000000"],
        ["ACH_MOON_CLEAN_1", "ACH_MOON_CLEAN_10", "ACH_MOON_CLEAN_50", "ACH_MOON_CLEAN_100"],
    ];

    /// <summary>The achievement and the lower goals that come with it.</summary>
    static IEnumerable<string> Included(string id) =>
        Chains.FirstOrDefault(c => c.Contains(id)) is { } chain ? chain.Take(Array.IndexOf(chain, id) + 1) : [id];

    /// <summary>The achievement and the higher goals that would bring it back.</summary>
    static IEnumerable<string> Including(string id) =>
        Chains.FirstOrDefault(c => c.Contains(id)) is { } chain ? chain.Skip(Array.IndexOf(chain, id)) : [id];

    /// <summary>Sections of the page in display order (Loc key, icon, colour).</summary>
    public static readonly IReadOnlyList<(string Key, string Icon, string Accent)> Sections =
    [
        ("AchClean", "broom", GameArt.Violet), ("AchDepot", "upload", GameArt.Cyan), ("AchMoney", "coins", GameArt.Gold),
        ("AchBase", "factory", GameArt.Blue), ("AchVehicles", "truck", GameArt.Green), ("AchFun", "sparkle", GameArt.Pink), ("AchOther", "trophy", GameArt.Grey),
    ];

    public static string Section(string id) => Known.TryGetValue(id, out var k) ? k.Section : "AchOther";

    public static string Icon(string id) => Known.TryGetValue(id, out var k) ? k.Icon : "trophy";

    /// <summary>Steam only has English texts; the German ones are the editor's own. Names stay as Steam shows them.</summary>
    public static string Describe(Achievement a) =>
        Loc.Instance.Language == UiLanguage.German && Known.TryGetValue(a.Id, out var k) ? k.De : a.Description;

    public static bool IsKnown(string id) => Known.ContainsKey(id);

    /// <summary>Position on the page: as listed below (10 kg before 100 kg), unknown ones last.</summary>
    public static int Order(string id) => Orders.GetValueOrDefault(id, int.MaxValue);

    static readonly Dictionary<string, (string Section, string Icon, string De)> Known = new()
    {
        ["ACH_FIRST_SWEEP"] = ("AchClean", "broom", "Reinige deinen ersten Fleck Mondstaub."),
        ["ACH_FIRST_REGION"] = ("AchClean", "flag", "Reinige deine erste Region des Mondes."),
        ["ACH_TEN_REGIONS"] = ("AchClean", "map", "Hilf mit, 10 Regionen zu reinigen."),
        ["ACH_DUST_10KG"] = ("AchClean", "box", "Sammle 10 kg Mondstaub."),
        ["ACH_DUST_100KG"] = ("AchClean", "backpack", "Sammle 100 kg Mondstaub."),
        ["ACH_DUST_1000KG"] = ("AchClean", "silo", "Sammle 1.000 kg Mondstaub."),
        ["ACH_DUST_10000KG"] = ("AchClean", "trophy", "Sammle 10.000 kg Mondstaub."),
        ["ACH_SECTIONS_100"] = ("AchClean", "grid", "Hilf mit, 100 Abschnitte zu reinigen."),
        ["ACH_SECTIONS_1000"] = ("AchClean", "layers", "Hilf mit, 1.000 Abschnitte zu reinigen."),
        ["ACH_SECTIONS_10000"] = ("AchClean", "puzzle", "Hilf mit, 10.000 Abschnitte zu reinigen."),
        ["ACH_MOON_CLEAN_1"] = ("AchClean", "percent", "Reinige 1 % des Mondes."),
        ["ACH_MOON_CLEAN_10"] = ("AchClean", "eye", "Reinige 10 % des Mondes."),
        ["ACH_MOON_CLEAN_50"] = ("AchClean", "globe2", "Reinige 50 % des Mondes."),
        ["ACH_MOON_CLEAN_100"] = ("AchClean", "moon", "Reinige 100 % des Mondes."),
        ["ACH_TOOTHBRUSH_ENTHUSIAST"] = ("AchClean", "brush", "Reinige einen ganzen Sektor nur mit der Zahnbürste."),
        ["ACH_EMPLOYEE_MONTH"] = ("AchClean", "clock", "Reinige 30 Minuten lang, ohne etwas zu kaufen."),

        ["ACH_FIRST_DEPOSIT"] = ("AchDepot", "download", "Gib zum ersten Mal Staub am Depot ab."),
        ["ACH_DEPOSITS_100"] = ("AchDepot", "box", "Gib 100-mal Staub am Depot ab."),
        ["ACH_DEPOSITS_1000"] = ("AchDepot", "home", "Gib 1.000-mal Staub am Depot ab."),
        ["ACH_DEPOSITS_10000"] = ("AchDepot", "factory", "Gib 10.000-mal Staub am Depot ab."),
        ["ACH_FIRST_LAUNCH"] = ("AchDepot", "upload", "Schieß einen vollen Staubcontainer ins All."),
        ["ACH_TEN_LAUNCHES"] = ("AchDepot", "flame", "Steuere Staub zu 10 erfolgreichen Starts bei."),

        ["ACH_EARN_1000"] = ("AchMoney", "coins", "Verdiene insgesamt 1.000 $."),
        ["ACH_EARN_10000"] = ("AchMoney", "coins", "Verdiene insgesamt 10.000 $."),
        ["ACH_EARN_100000"] = ("AchMoney", "trend", "Verdiene insgesamt 100.000 $."),
        ["ACH_EARN_1000000"] = ("AchMoney", "star", "Verdiene insgesamt 1.000.000 $."),
        ["ACH_SPEND_10000"] = ("AchMoney", "reload", "Gib 10.000 $ für Werkzeuge, Fahrzeuge oder Bauten aus."),
        ["ACH_SPEND_100000"] = ("AchMoney", "hammer", "Gib 100.000 $ für Werkzeuge, Fahrzeuge oder Bauten aus."),
        ["ACH_SPEND_1000000"] = ("AchMoney", "sparkle", "Gib 1 Million $ für Werkzeuge, Fahrzeuge oder Bauten aus."),
        ["ACH_UPGRADE_FIRST_BRUSH"] = ("AchMoney", "upgrades", "Verbessere zum ersten Mal eine Bürste."),

        ["ACH_BUILD_FIRST"] = ("AchBase", "hammer", "Stell dein erstes Bauteil auf."),
        ["ACH_CONVEYOR_TO_DEPOT"] = ("AchBase", "belt", "Beweg zum ersten Mal Staub auf einem Förderband."),
        ["ACH_CONVEYOR_LOOP"] = ("AchBase", "reload", "Schick Staub durch einen geschlossenen Förderband-Kreis."),
        ["ACH_SOLAR_SYSTEM"] = ("AchBase", "solar", "Verbinde 50 Solarpaneele mit einem Netz."),
        ["ACH_UNLIMITED_POWER"] = ("AchBase", "bolt", "Erzeuge 1 MW auf einmal."),
        ["ACH_SPAGHETTI_ENGINEER"] = ("AchBase", "split", "Beweg Fracht auf 100 verbundenen Bändern gleichzeitig."),
        ["ACH_QUALITY_ASSURANCE"] = ("AchBase", "check", "Stell alle sechs Produkte auf einem Mond her."),
        ["ACH_HIRED_TO_SWEEP"] = ("AchBase", "box", "Stell einen Mondglas-Block her."),
        ["ACH_PHD_IN_DUST"] = ("AchBase", "flask", "Schließ alle Forschungsprojekte ab."),
        ["ACH_MIDDLE_MANAGEMENT"] = ("AchBase", "robot", "Lass 10 Reinigungsroboter gleichzeitig arbeiten."),

        ["ACH_FIRST_VEHICLE"] = ("AchVehicles", "truck", "Reinige zum ersten Mal Staub aus einem Fahrzeug heraus."),
        ["ACH_WE_HAVE_LIFTOFF"] = ("AchVehicles", "bike", "Bleib mit dem Dirtbike 10 Sekunden in der Luft."),
        ["ACH_SPECIAL_DELIVERY"] = ("AchVehicles", "truck", "Bring eine Leviathan-Kapsel mit dem Crater Crawler zu einem Mk-2-Sammler."),
        ["ACH_ABSOLUTE_UNIT"] = ("AchVehicles", "silo", "Füll die Container des Leviathan."),
        ["ACH_SORRY_JOONAS"] = ("AchVehicles", "robot", "Fahr J.O.O.N.A.S. mit einem Fahrzeug um."),
        ["ACH_WORKPLACE_VIOLATION"] = ("AchVehicles", "warning", "Lass dich vom Fahrzeug eines anderen Spielers wegschleudern."),

        ["ACH_PLAY_WITH_A_FRIEND"] = ("AchFun", "users", "Starte ein Spiel mit mindestens einem Freund."),
        ["ACH_FINE_PRINT"] = ("AchFun", "info", "Füll das Unterschriftenfeld mit Tinte."),
        ["ACH_PAID_BREAK"] = ("AchFun", "joystick", "Kassiere eine Raketen-Auszahlung, während du flipperst."),
        ["ACH_ONE_JOB"] = ("AchFun", "backpack", "Füll jeden Rucksackplatz mit vollen Stapeln Staubkapseln."),
        ["ACH_DEATH_FROM_ABOVE"] = ("AchFun", "robot", "Beende einen Sektor mit R.O.N.I."),
        ["ACH_NOT_A_PHASE"] = ("AchFun", "brush", "Lackiere beide Teile von J.O.O.N.A.S. schwarz."),
    };

    static readonly Dictionary<string, int> Orders = Known.Keys.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i);
}
