using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace MoonSweeperEditor.Core;

/// <summary>Files of a backup that cannot be put back because they exist nowhere any more.</summary>
/// <param name="Total">Terrain and data files the backup refers to.</param>
/// <param name="Missing">How many of them are gone.</param>
/// <param name="Unusable">True if the game would not open the save at all without them.</param>
public sealed record BackupCheck(int Total, int Missing, bool Unusable);

public sealed class SaveStore(string root)
{
    public static string DefaultRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow", "DragDropGames", "MoonSweepers");

    public string Root { get; } = root;
    public string SessionsDir => Path.Combine(Root, "MoonSessions");

    /// <summary>Save slots of the "Mars Sweepers" mod (Nexus mod 148); same layout and format as MoonSessions.</summary>
    public string MarsSessionsDir => Path.Combine(Root, "MarsSweepers", "Release", "saves");
    public string BackupRoot => Path.Combine(Root, "EditorBackups");

    // "slot-1" up to game version 1.0.7, "slot-normal-1" / "slot-creative-1" since 1.1 ("slot-legacy-1": 1.0.7 worlds
    // that 1.1 moved aside).
    static readonly Regex SlotName = new(@"^slot-(?:(?:normal|creative|legacy)-)?\d+$", RegexOptions.IgnoreCase);
    static readonly string[] SlotFiles = ["slot.json", "slot.json.bak", "world.json"];
    // The Mars Sweepers mod keeps its own production state next to the session and links it to the session's
    // SHA256 ("NativeHash").
    static readonly string[] MarsProductionFiles = ["mars-production.json", "mars-production.json.bak"];
    // Robot positions (J.O.O.N.A.S. and other robots) are kept by the game in their own file next to the session.
    const string RobotPosesFile = "robot_poses.moon";
    // Play time and the positions of players and vehicles, written more often than the session.
    const string LiveFile = "live.moon";
    const string SessionFile = "session.moon", SessionBackupFile = "session.moon.bak";

    // Complete backups (editor 3.0.0 and later) list the files the session refers to; the files themselves are named
    // after their contents and kept once per slot in "chunks".
    const string ChunkList = "chunks.txt", ChunkFolder = "chunks", AccountFile = "account.txt";
    static readonly string[] TemporaryFiles = [".tmp", ".editor-tmp", ".part", ".pending"];

    public IReadOnlyList<SaveSlot> LoadSlots() => [.. LoadSlots(SessionsDir, false), .. LoadSlots(MarsSessionsDir, true)];

    static IEnumerable<SaveSlot> LoadSlots(string dir, bool isMars)
    {
        if (!Directory.Exists(dir)) return [];
        return Directory.EnumerateDirectories(dir)
            .Where(d => SlotName.IsMatch(Path.GetFileName(d)))
            .Select(d => SaveSlot.Load(d, isMars))
            .OrderBy(s => s.Family).ThenBy(s => s.Number)
            .ToList();
    }

    public static bool IsGameRunning() =>
        OperatingSystem.IsLinux() ? IsGameRunningLinux() : Process.GetProcessesByName("MoonSweepers").Length > 0;

    // Under Proton the kernel name is "MoonSweepers.ex" (cut to 15 chars), a native build would be "MoonSweepers.x86_64".
    static bool IsGameRunningLinux()
    {
        try
        {
            foreach (string dir in Directory.EnumerateDirectories("/proc"))
            {
                if (!Path.GetFileName(dir).All(char.IsAsciiDigit)) continue;
                try
                {
                    if (File.ReadAllText(Path.Combine(dir, "comm")).StartsWith("MoonSweepers", StringComparison.Ordinal)) return true;
                }
                catch (IOException) { /* process ended or no access */ }
                catch (UnauthorizedAccessException) { }
            }
        }
        catch (Exception) { /* no /proc: assume the game is not running */ }
        return false;
    }

    /// <summary>Writes the edited session. Returns the backup folder.</summary>
    public string Save(SaveSlot slot, SessionData data)
    {
        byte[] raw = data.Build();
        return WriteRaw(slot, raw, data.Raw, data.DeletedObjectIds, data.NewParts);
    }

    /// <summary>Writes decompressed session data (from the editor or an imported .bin).
    /// deletedObjects: ids of removed world objects, whose robot positions are removed as well.
    /// newParts: files the new session refers to that are not there yet.</summary>
    public string WriteRaw(SaveSlot slot, byte[] newRaw, byte[]? expectedOnDisk, IReadOnlyCollection<int>? deletedObjects = null,
        IReadOnlyDictionary<string, byte[]>? newParts = null)
    {
        if (IsGameRunning())
            throw new InvalidOperationException(Loc.T("ErrGameRunning"));
        if (slot.SessionPath is null)
            throw new InvalidOperationException(Loc.T("ErrNoSessionSlot"));

        // Refuse to overwrite a save the game wrote after the editor loaded it.
        byte[] oldRaw = MoonContainer.ReadRaw(slot.SessionPath);
        if (expectedOnDisk is not null && !oldRaw.AsSpan().SequenceEqual(expectedOnDisk))
            throw new InvalidOperationException(Loc.T("ErrStale"));

        // The result must parse again and every file it needs must be there, otherwise the game would reject it as well.
        string sessionDir = Path.GetDirectoryName(slot.SessionPath)!;
        var onDiskParts = SessionData.PartsIn(sessionDir);
        Func<string, byte[]?> parts = name => newParts?.GetValueOrDefault(name) ?? onDiskParts(name);
        var check = SessionData.Parse(newRaw, parts);
        foreach (var (name, essential) in Manifest.Dependencies(newRaw, parts))
            if (essential && parts(name) is null) throw new MissingPartException(name);
        var problems = check.Problems().Distinct().Except(ProblemsOf(oldRaw, onDiskParts)).ToList();
        if (problems.Count > 0) throw new InvalidDataException(Loc.T("ErrWouldBreak", string.Join(", ", problems)));
        byte[] encoded = MoonContainer.Encode(newRaw);

        string backupDir = Backup(slot);
        byte[] onDisk;
        try
        {
            // The files first: until the session itself is replaced, nothing refers to them.
            foreach (var (name, content) in newParts ?? new Dictionary<string, byte[]>())
                if (onDiskParts(name) is not { } there || !there.AsSpan().SequenceEqual(content))
                    SaveSlot.AtomicWrite(Path.Combine(sessionDir, name), content);
            SaveSlot.AtomicWrite(slot.SessionPath, encoded);
            if (File.Exists(slot.SlotJsonPath) && check.Team is { } team)
                SaveSlot.WriteDollars(slot.SlotJsonPath, (double)team.Dollars);
            if (File.Exists(slot.WorldJsonPath) && check.Difficulty is { } difficulty)
                SaveSlot.WriteDifficulty(slot.WorldJsonPath, difficulty);
            if (deletedObjects is { Count: > 0 })
                RemoveRobotPoses(Path.Combine(sessionDir, RobotPosesFile), deletedObjects);
            RelinkMarsProduction(sessionDir, MoonContainer.Hash(oldRaw), MoonContainer.Hash(newRaw));
            SessionData.Load(slot.SessionPath);
            onDisk = MoonContainer.ReadRaw(slot.SessionPath);
        }
        catch { Restore(slot, backupDir); throw; }
        if (!onDisk.AsSpan().SequenceEqual(newRaw))
        {
            Restore(slot, backupDir);
            throw new InvalidDataException(Loc.T("ErrVerify"));
        }
        return backupDir;
    }

    static IReadOnlyList<string> ProblemsOf(byte[] raw, Func<string, byte[]?> parts)
    {
        try { return SessionData.Parse(raw, parts).Problems(); }
        catch (Exception e) when (e is IOException or InvalidDataException or InvalidOperationException) { return []; }
    }

    static bool IsTemporary(string name) => TemporaryFiles.Any(t => name.EndsWith(t, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The game's files next to the session that belong to it: session, its .bak, player positions (live.moon), robots,
    /// milestone receipts (claims.v1), drawings, ... Files named after their contents are handled separately.
    /// </summary>
    static IEnumerable<string> SideFiles(string sessionDir) =>
        Directory.EnumerateFiles(sessionDir).Select(f => Path.GetFileName(f)!).Where(n => !Manifest.IsChunkFile(n) && !IsTemporary(n));

    string ChunkStore(SaveSlot slot) => Path.Combine(BackupRoot, slot.Key, ChunkFolder);

    /// <summary>
    /// Copies everything the save consists of. Most of the terrain (and since 1.1 the player data as well) is in separate
    /// files, and the game deletes those its current save no longer uses, so a backup has to keep its own copies.
    /// </summary>
    public string Backup(SaveSlot slot)
    {
        string dir = Path.Combine(BackupRoot, slot.Key, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", System.Globalization.CultureInfo.InvariantCulture));
        Directory.CreateDirectory(dir);
        foreach (string f in SlotFiles)
            CopyIfExists(Path.Combine(slot.SlotDir, f), Path.Combine(dir, f));
        if (slot.SessionPath is { } session)
        {
            string sessionDir = Path.GetDirectoryName(session)!;
            File.WriteAllText(Path.Combine(dir, AccountFile), Path.GetFileName(sessionDir));
            foreach (string f in SideFiles(sessionDir))
                CopyIfExists(Path.Combine(sessionDir, f), Path.Combine(dir, f));

            string chunks = ChunkStore(slot);
            Directory.CreateDirectory(chunks);
            var parts = SessionData.PartsIn(sessionDir);
            var names = new SortedSet<string>(StringComparer.Ordinal);
            foreach (string f in new[] { SessionFile, SessionBackupFile })
            {
                try { names.UnionWith(Manifest.Dependencies(MoonContainer.ReadRaw(Path.Combine(dir, f)), parts).Select(d => d.Name)); }
                catch (Exception) { /* missing or damaged: the file is in the backup as it is */ }
            }
            foreach (string name in names)
            {
                var from = new FileInfo(Path.Combine(sessionDir, name));
                var to = new FileInfo(Path.Combine(chunks, name));
                if (from.Exists && (!to.Exists || to.Length != from.Length)) CopyAtomic(from.FullName, to.FullName);
            }
            File.WriteAllLines(Path.Combine(dir, ChunkList), names); // last: marks the backup as complete
        }
        return dir;
    }

    /// <summary>False for backups of editor versions before 3.0.0, which did not include the terrain and data files.</summary>
    public static bool IsCompleteBackup(string backupDir) => File.Exists(Path.Combine(backupDir, ChunkList));

    /// <summary>Size of a backup in bytes, including the terrain and data files it refers to.</summary>
    public long BackupSize(SaveSlot slot, string backupDir)
    {
        long size = new DirectoryInfo(backupDir).EnumerateFiles().Sum(f => f.Length);
        string list = Path.Combine(backupDir, ChunkList);
        if (File.Exists(list))
            size += File.ReadLines(list).Select(n => new FileInfo(Path.Combine(ChunkStore(slot), n))).Where(f => f.Exists).Sum(f => f.Length);
        return size;
    }

    public IReadOnlyList<string> ListBackups(SaveSlot slot)
    {
        string dir = Path.Combine(BackupRoot, slot.Key);
        if (!Directory.Exists(dir)) return [];
        return Directory.EnumerateDirectories(dir)
            .Where(d => File.Exists(Path.Combine(d, "session.moon")))
            .OrderByDescending(d => Path.GetFileName(d), StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Finds a file a backup refers to: still in the slot, in the editor's own copies, or in the game's full backups.
    /// </summary>
    Func<string, byte[]?> BackupParts(SaveSlot slot, string sessionDir)
    {
        string account = Path.GetFileName(sessionDir);
        string[] folders = [sessionDir, ChunkStore(slot), Path.Combine(Root, "Backups", slot.Name, account, ChunkFolder)];
        return name => folders.Select(f => Path.Combine(f, name)).FirstOrDefault(File.Exists) is { } path ? File.ReadAllBytes(path) : null;
    }

    static string? BackupSessionDir(SaveSlot slot, string backupDir)
    {
        string accountFile = Path.Combine(backupDir, AccountFile);
        return File.Exists(accountFile) ? Path.Combine(slot.SlotDir, File.ReadAllText(accountFile).Trim())
            : slot.SessionPath is null ? null : Path.GetDirectoryName(slot.SessionPath);
    }

    /// <summary>Checks whether everything a backup needs still exists. Throws if the backup itself is damaged.</summary>
    public BackupCheck CheckBackup(SaveSlot slot, string backupDir)
    {
        string sessionDir = BackupSessionDir(slot, backupDir) ?? throw new InvalidOperationException(Loc.T("ErrNoSessionSlot"));
        var parts = BackupParts(slot, sessionDir);
        byte[] raw = MoonContainer.ReadRaw(Path.Combine(backupDir, SessionFile));
        var needed = Manifest.Dependencies(raw, parts);
        var missing = needed.Where(d => parts(d.Name) is null).ToList();
        return new BackupCheck(needed.Count, missing.Count, missing.Any(d => d.Essential));
    }

    /// <summary>
    /// Puts a backup back, including the terrain and data files it refers to. The session is replaced last, so an
    /// interrupted restore leaves the current save usable.
    /// </summary>
    public void Restore(SaveSlot slot, string backupDir)
    {
        if (IsGameRunning())
            throw new InvalidOperationException(Loc.T("ErrGameRunning"));
        string sessionDir = BackupSessionDir(slot, backupDir) ?? throw new InvalidOperationException(Loc.T("ErrNoSessionSlot"));
        if (CheckBackup(slot, backupDir) is { Unusable: true } check)
            throw new InvalidOperationException(Loc.T("ErrBackupUnusable", check.Missing, check.Total));

        Directory.CreateDirectory(sessionDir);
        var parts = BackupParts(slot, sessionDir);
        foreach (string f in new[] { SessionBackupFile, SessionFile })
        {
            string path = Path.Combine(backupDir, f);
            if (!File.Exists(path)) continue;
            IReadOnlyList<(string Name, bool Essential)> needed;
            try { needed = Manifest.Dependencies(MoonContainer.ReadRaw(path), parts); }
            catch (Exception) when (f == SessionBackupFile) { continue; }
            foreach (var (name, _) in needed)
                if (!File.Exists(Path.Combine(sessionDir, name)) && parts(name) is { } content)
                    SaveSlot.AtomicWrite(Path.Combine(sessionDir, name), content);
        }

        var backedUp = SideFiles(backupDir).Where(n => n is not (AccountFile or ChunkList or SessionFile) && !SlotFiles.Contains(n)).ToHashSet();
        if (File.Exists(Path.Combine(backupDir, ChunkList)))
        {
            // A complete backup: files that did not exist back then go away as well.
            foreach (string f in SideFiles(sessionDir).Where(n => n != SessionFile && !backedUp.Contains(n)).ToList())
                File.Delete(Path.Combine(sessionDir, f));
        }
        else if (!backedUp.Contains(LiveFile))
        {
            // Older backups have no live.moon. The current one belongs to a later moment: the game would take play time
            // and positions from it.
            File.Delete(Path.Combine(sessionDir, LiveFile));
        }

        foreach (string f in backedUp)
            RestoreFile(Path.Combine(backupDir, f), Path.Combine(sessionDir, f));
        foreach (string f in SlotFiles)
            RestoreFile(Path.Combine(backupDir, f), Path.Combine(slot.SlotDir, f));
        RestoreFile(Path.Combine(backupDir, SessionFile), Path.Combine(sessionDir, SessionFile));

        SessionData.Load(Path.Combine(sessionDir, SessionFile));
    }

    /// <summary>
    /// Mars Sweepers refuses to load a session whose SHA256 differs from "NativeHash" in mars-production.json
    /// ("production file does not match this save"). After the editor rewrote session.moon, the production files
    /// that belonged to the old session are pointed at the new one; nothing else in them is changed.
    /// </summary>
    static void RelinkMarsProduction(string sessionDir, string oldHash, string newHash)
    {
        if (oldHash == newHash) return;
        var link = new Regex(@"(""NativeHash""\s*:\s*"")" + oldHash + @"""", RegexOptions.IgnoreCase);
        foreach (string name in MarsProductionFiles)
        {
            string path = Path.Combine(sessionDir, name);
            if (!File.Exists(path)) continue;
            string text = File.ReadAllText(path);
            if (!link.IsMatch(text)) continue;
            string updated = link.Replace(text, m => m.Groups[1].Value + newHash + "\"");
            SaveSlot.AtomicWrite(path, new System.Text.UTF8Encoding(false).GetBytes(updated));
        }
    }

    /// <summary>
    /// robot_poses.moon: "RPOS", int32 version 1, int32 n × (int32 object id, 3 × float position, 3 × float rotation).
    /// Entries of removed objects are dropped; a file in any other layout is left alone.
    /// </summary>
    public static byte[]? WithoutRobotPoses(byte[] file, IReadOnlyCollection<int> ids)
    {
        const int Header = 12, Entry = 28;
        if (file.Length < Header || !file.AsSpan(0, 4).SequenceEqual("RPOS"u8)) return null;
        if (System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(4)) != 1) return null;
        int n = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(8));
        if (n < 0 || file.Length != Header + n * Entry) return null;
        using var ms = new MemoryStream();
        ms.Write(file, 0, Header);
        int kept = 0;
        for (int k = 0; k < n; k++)
        {
            int at = Header + k * Entry;
            if (ids.Contains(System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(at)))) continue;
            ms.Write(file, at, Entry);
            kept++;
        }
        if (kept == n) return null;
        byte[] result = ms.ToArray();
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8), kept);
        return result;
    }

    static void RemoveRobotPoses(string path, IReadOnlyCollection<int> ids)
    {
        if (!File.Exists(path)) return;
        if (WithoutRobotPoses(File.ReadAllBytes(path), ids) is { } updated)
            SaveSlot.AtomicWrite(path, updated);
    }

    static void CopyAtomic(string from, string to)
    {
        string tmp = to + ".editor-tmp";
        File.Copy(from, tmp, overwrite: true);
        File.Move(tmp, to, overwrite: true);
    }

    /// <summary>Writes a backed up file with the current time: Steam Cloud treats an older file as outdated.</summary>
    static void RestoreFile(string from, string to)
    {
        if (File.Exists(from)) SaveSlot.AtomicWrite(to, File.ReadAllBytes(from));
    }

    static void CopyIfExists(string from, string to)
    {
        if (File.Exists(from)) File.Copy(from, to, overwrite: true);
    }
}
