using System.Text;

/// <summary>A Steam folder with two accounts and a Wine registry file, as far as the Achievements page reads them.</summary>
sealed class FakeSteam
{
    const long Account = 76561197960265728 + 42;
    public static readonly string[] Ids = ["ACH_DUST_100KG", "ACH_DUST_10KG", "ACH_FINE_PRINT", "ACH_FROM_AN_UPDATE", "ACH_DUST_1000KG", "ACH_DUST_10000KG"];

    public string Folder { get; }
    public string Registry => Path.Combine(Folder, "user.reg");

    public FakeSteam(string folder)
    {
        Folder = folder;
        Directory.CreateDirectory(Path.Combine(folder, "config"));
        Directory.CreateDirectory(Path.Combine(folder, "appcache", "stats"));
        File.WriteAllText(Path.Combine(folder, "config", "loginusers.vdf"), $$"""
            "users"
            {
            	"{{Account}}"
            	{
            		"AccountName"		"somebody"
            		"MostRecent"		"0"
            		"Timestamp"		"1700000000"
            	}
            	"{{Account + 1}}"
            	{
            		"AccountName"		"else"
            		"MostRecent"		"1"
            		"Timestamp"		"1600000000"
            	}
            }
            """);

        // Two stats with three achievements each; Steam has the second one of the first stat.
        File.WriteAllBytes(Path.Combine(folder, "appcache", "stats", "UserGameStatsSchema_5335510.bin"), Build(w =>
            Group(w, "5335510", () =>
            {
                Text(w, "gamename", "Moon Sweepers");
                Group(w, "stats", () =>
                {
                    for (int stat = 0; stat < 2; stat++)
                        Group(w, (stat + 1).ToString(), () => Group(w, "bits", () =>
                        {
                            for (int bit = 0; bit < 3; bit++)
                                Group(w, bit.ToString(), () =>
                                {
                                    Text(w, "name", Ids[stat * 3 + bit]);
                                    Group(w, "display", () =>
                                    {
                                        Group(w, "name", () => Text(w, "english", "Name of " + Ids[stat * 3 + bit]));
                                        Group(w, "desc", () => Text(w, "english", "English"));
                                        Number(w, "hidden", bit);
                                    });
                                });
                        }));
                });
            })));
        File.WriteAllBytes(Path.Combine(folder, "appcache", "stats", "UserGameStats_42_5335510.bin"), Build(w =>
            Group(w, "cache", () =>
            {
                Group(w, "1", () => { Number(w, "data", 0b010); Group(w, "AchievementTimes", () => Number(w, "1", 1793096912)); });
                Number(w, "crc", 1);
            })));
        WriteRegistry(null);
    }

    public void WriteRegistry(string? progress)
    {
        string name = "MoonCleaners.Achievements." + Account;
        uint hash = 5381;
        foreach (char c in name) hash = unchecked(hash * 33) ^ c;
        // Line breaks as Wine writes them: up to 76 characters, continued with two spaces.
        var line = new StringBuilder($"\"{name}_h{hash}\"=hex:");
        int column = line.Length;
        byte[] data = Encoding.UTF8.GetBytes(progress + "\0");
        for (int i = 0; i < data.Length; i++)
        {
            line.Append(data[i].ToString("x2"));
            if (i == data.Length - 1) break;
            line.Append(',');
            if ((column += 3) > 76) { line.Append("\\\n  "); column = 2; }
        }
        File.WriteAllText(Registry, "WINE REGISTRY Version 2\n;; All keys relative to \\\\User\\\\S-1-5-21-0-0-0-1000\n\n#arch=win64\n\n"
            + "[Software\\\\DragDropGames\\\\Another Game] 1700000000\n#time=1da\n" + $"\"{name}_h{hash}\"=hex:41,00\n\n"
            + "[Software\\\\DragDropGames\\\\MoonSweepers] 1700000000\n#time=1db\n\"MoonCleaners.SaveSlot_h2562670956\"=dword:00000002\n"
            + (progress is null ? "" : line + "\n") + "\"Player\"=\"J\u00fcrgen\"\n\n[Software\\\\Wine] 1700000000\n\"Version\"=\"win10\"\n", Encoding.Latin1);
    }

    public string Progress => new MoonSweeperEditor.Core.WinePrefs(Registry).Read("MoonCleaners.Achievements." + Account) ?? "";

    static byte[] Build(Action<BinaryWriter> content)
    {
        var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream)) { content(w); w.Write((byte)8); }
        return stream.ToArray();
    }

    static void Name(BinaryWriter w, byte type, string name) { w.Write(type); w.Write(Encoding.UTF8.GetBytes(name + "\0")); }
    static void Group(BinaryWriter w, string name, Action content) { Name(w, 0, name); content(); w.Write((byte)8); }
    static void Text(BinaryWriter w, string name, string value) { Name(w, 1, name); w.Write(Encoding.UTF8.GetBytes(value + "\0")); }
    static void Number(BinaryWriter w, string name, int value) { Name(w, 2, name); w.Write(value); }
}
