using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace MoonSweeperEditor.Core;

/// <summary>A save refers to a file that is no longer there.</summary>
public sealed class MissingPartException(string file) : IOException(Loc.T("ErrPartMissing", file))
{
    public string File { get; } = file;
}

/// <summary>
/// Session data since game version 1.1 (layout version 49). The session is now only a directory of sections:
///
///   int32 version (49), string identity, int32 seed, string settings (JSON), int32 regions,
///   int32 n × (int32 id, int32 schema, byte flags, byte codec, int64 revision, int32 plain size, int32 stored size,
///              32 bytes SHA256 of the stored bytes, stored bytes unless external), 32 bytes SHA256 of all before
///
/// flags: 1 = required, 2 = external (the stored bytes are in "chunk_group_&lt;sha256&gt;.moon" next to the session).
/// codec: 0 = plain, 1 = gzip. The game refuses the whole save if a checksum is wrong or a required file is missing,
/// and deletes files that its current save does not refer to.
/// </summary>
public sealed class Manifest
{
    public const int Version = 49;
    const byte Required = 1, External = 2;
    const int EntrySize = 58, DigestSize = 32, MaxSections = 256;
    // Same limits as the game: sections from 256 bytes are compressed, more than 1024 stored bytes go to a file.
    const int CompressFrom = 256, InlineLimit = 1024;

    sealed class Section
    {
        public int Id, Schema, PlainSize, StoredSize;
        public byte Flags, Codec;
        public long Revision;
        public required byte[] Digest;
        public byte[]? Inline;
        public byte[]? Plain;
        public string FileName => PartName(Digest);
        public bool IsExternal => (Flags & External) != 0;
    }

    static readonly Regex ChunkName = new(@"chunk_(?:\d+|group)_[0-9a-f]{64}\.moon", RegexOptions.Compiled);

    readonly byte[] header;
    readonly List<Section> sections;
    readonly Func<string, byte[]?> loadPart;

    Manifest(byte[] header, List<Section> sections, Func<string, byte[]?> loadPart)
    {
        this.header = header;
        this.sections = sections;
        this.loadPart = loadPart;
    }

    /// <summary>Files to write before the session itself (file name → contents).</summary>
    public Dictionary<string, byte[]> NewParts { get; } = [];

    public static bool IsManifest(ReadOnlySpan<byte> raw) =>
        raw.Length > 8 && BinaryPrimitives.ReadInt32LittleEndian(raw) >= Version;

    public static bool IsChunkFile(string name) => ChunkName.Match(name) is { Success: true } m && m.Length == name.Length;

    static string PartName(byte[] digest) => "chunk_group_" + Convert.ToHexStringLower(digest) + ".moon";

    /// <summary>Reads the directory. loadPart returns the contents of a file next to the session, or null.</summary>
    public static Manifest Parse(byte[] raw, Func<string, byte[]?> loadPart)
    {
        try
        {
            if (raw.Length < DigestSize || !SHA256.HashData(raw.AsSpan(0, raw.Length - DigestSize)).AsSpan().SequenceEqual(raw.AsSpan(raw.Length - DigestSize)))
                throw new InvalidDataException(Loc.T("ErrHash"));

            using var r = new BinaryReader(new MemoryStream(raw, 0, raw.Length - DigestSize), new UTF8Encoding(false, true));
            int version = r.ReadInt32();
            if (version != Version) throw new InvalidDataException(Loc.T("ErrNewerGame", version));
            r.ReadString(); r.ReadInt32(); r.ReadString(); r.ReadInt32();
            byte[] header = raw.AsSpan(0, (int)r.BaseStream.Position).ToArray();

            int n = r.ReadInt32();
            if (n is < 1 or > MaxSections) throw new FormatException();
            var list = new List<Section>(n);
            for (int k = 0; k < n; k++)
            {
                int id = r.ReadInt32(), schema = r.ReadInt32();
                byte flags = r.ReadByte(), codec = r.ReadByte();
                long revision = r.ReadInt64();
                int plain = r.ReadInt32(), stored = r.ReadInt32();
                var s = new Section
                {
                    Id = id, Schema = schema, Flags = flags, Codec = codec, Revision = revision,
                    PlainSize = plain, StoredSize = stored, Digest = r.ReadBytes(DigestSize),
                };
                if (id <= 0 || plain < 0 || stored < 0 || s.Digest.Length != DigestSize || list.Any(x => x.Id == id)) throw new FormatException();
                if (!s.IsExternal)
                {
                    s.Inline = r.ReadBytes(stored);
                    if (s.Inline.Length != stored) throw new FormatException();
                }
                list.Add(s);
            }
            if (r.BaseStream.Position != r.BaseStream.Length) throw new FormatException();
            return new Manifest(header, list, loadPart);
        }
        catch (Exception e) when (e is FormatException or EndOfStreamException or ArgumentException or DecoderFallbackException)
        {
            throw new InvalidDataException(Loc.T("ErrNoPlayerData"));
        }
    }

    public bool Has(int id) => sections.Any(s => s.Id == id);

    Section Get(int id) => sections.FirstOrDefault(s => s.Id == id) ?? throw new InvalidDataException(Loc.T("ErrSectionMissing", id));

    /// <summary>The decompressed contents of a section (checked against its checksum).</summary>
    public byte[] Read(int id) => Read(Get(id));

    byte[] Read(Section s)
    {
        if (s.Plain is not null) return s.Plain;
        byte[] stored = s.Inline ?? loadPart(s.FileName) ?? throw new MissingPartException(s.FileName);
        if (stored.Length != s.StoredSize || !SHA256.HashData(stored).AsSpan().SequenceEqual(s.Digest))
            throw new InvalidDataException(Loc.T("ErrSectionDamaged", s.Id));
        byte[] plain = stored;
        if (s.Codec == 1)
        {
            using var gz = new GZipStream(new MemoryStream(stored), CompressionMode.Decompress);
            using var output = new MemoryStream(s.PlainSize);
            gz.CopyTo(output);
            plain = output.ToArray();
        }
        else if (s.Codec != 0) throw new InvalidDataException(Loc.T("ErrSectionDamaged", s.Id));
        if (plain.Length != s.PlainSize) throw new InvalidDataException(Loc.T("ErrSectionDamaged", s.Id));
        return s.Plain = plain;
    }

    /// <summary>Replaces a section's contents; unchanged contents leave the section as it is.</summary>
    public void Replace(int id, byte[] plain)
    {
        var s = Get(id);
        if (Read(s).AsSpan().SequenceEqual(plain)) return;

        byte[] stored = plain;
        byte codec = 0;
        if (plain.Length >= CompressFrom)
        {
            using var ms = new MemoryStream();
            using (var gz = new GZipStream(ms, CompressionLevel.Optimal, leaveOpen: true)) gz.Write(plain);
            if (ms.Length < plain.Length) { stored = ms.ToArray(); codec = 1; }
        }
        s.Plain = plain;
        s.PlainSize = plain.Length;
        s.StoredSize = stored.Length;
        s.Codec = codec;
        s.Digest = SHA256.HashData(stored);
        s.Revision++;
        bool external = stored.Length > InlineLimit;
        s.Flags = (byte)((s.Flags & Required) | (external ? External : 0));
        s.Inline = external ? null : stored;
        if (external) NewParts[s.FileName] = stored;
    }

    public byte[] Build()
    {
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
        {
            w.Write(header);
            w.Write(sections.Count);
            foreach (var s in sections)
            {
                w.Write(s.Id); w.Write(s.Schema); w.Write(s.Flags); w.Write(s.Codec); w.Write(s.Revision);
                w.Write(s.PlainSize); w.Write(s.StoredSize); w.Write(s.Digest);
                if (s.Inline is not null) w.Write(s.Inline);
            }
        }
        byte[] body = ms.ToArray();
        return [.. body, .. SHA256.HashData(body)];
    }

    /// <summary>
    /// All files next to the session that this session refers to. Essential: the save does not open without it
    /// (for terrain files of single chunks the game falls back to a coarse outline instead).
    /// loadPart is needed because the list of chunk files is itself stored in a file since 1.1.
    /// </summary>
    public static IReadOnlyList<(string Name, bool Essential)> Dependencies(byte[] raw, Func<string, byte[]?> loadPart)
    {
        const int ChunkNames = 2;
        if (!IsManifest(raw)) return [.. Names(raw).Select(n => (n, false))];

        var m = Parse(raw, loadPart);
        var result = m.sections.Where(s => s.IsExternal).Select(s => (s.FileName, (s.Flags & Required) != 0)).Distinct().ToList();
        if (m.Has(ChunkNames))
        {
            byte[]? list = null;
            try { list = m.Read(ChunkNames); }
            catch (MissingPartException) { /* already in the list as a missing essential file */ }
            if (list is not null) result.AddRange(Names(list).Where(n => result.All(x => x.Item1 != n)).Select(n => (n, false)));
        }
        return result;

        static IEnumerable<string> Names(byte[] data) => ChunkName.Matches(Encoding.Latin1.GetString(data)).Select(x => x.Value).Distinct();
    }
}
