using System.Buffers.Binary;
using System.IO;
using System.Text;

namespace MoonSweeperEditor.Core;

/// <summary>
/// Research of a 1.1 world. Finished projects are nodes "research.&lt;project&gt;" in the host's upgrade tree; the research
/// section holds what is in progress:
///
///   int32 length, (byte version, byte format, string active project, double seconds left, byte n × string queue,
///                  byte n × (byte material, double kg), uint16 n × string grants)
///                 queue: projects the lab starts by itself, stored as "auto1:&lt;project&gt;"
///   int32 length, (uint16 n × (int32 object id, byte size, bytes))   settings of placed pieces
///   int32 length, ...                                                stored goods, kept as they are
/// </summary>
public sealed class ResearchState
{
    const string NodePrefix = "research.", QueuePrefix = "auto1:";

    readonly SessionData session;
    byte version, format;
    string active = "";
    double secondsLeft;
    readonly List<string> queue = [];
    byte[] rest = [], pieces = [], tail = [];

    ResearchState(SessionData session) => this.session = session;

    /// <summary>False in worlds where everything is open from the start (creative).</summary>
    public bool Enabled => format == 1;

    public static bool IsResearchNode(string nodeId) => nodeId.StartsWith(NodePrefix, StringComparison.Ordinal);

    /// <summary>The project the lab is working on ("" = none) and the ones it starts next by itself.</summary>
    public string Active => active;
    public IEnumerable<string> Queue => queue.Select(Project);

    static string Project(string queued) => queued.StartsWith(QueuePrefix, StringComparison.Ordinal) ? queued[QueuePrefix.Length..] : queued;

    public bool IsDone(string project) => session.NodeLevel(NodePrefix + project) > 0;

    public void SetDone(string project, bool done) => SetDone(new Dictionary<string, bool> { [project] = done });

    /// <summary>
    /// Marks projects as finished or not, the same way the game records it. What the lab was doing is dropped if it is
    /// finished now, or if a project it needs is not finished any more.
    /// </summary>
    public void SetDone(IReadOnlyDictionary<string, bool> projects)
    {
        if (projects.All(p => p.Value == IsDone(p.Key))) return;
        foreach (var (project, done) in projects) session.SetNodeLevel(NodePrefix + project, done ? 1 : 0);

        bool Startable(string project) => !IsDone(project)
            && (GameData.Research.FirstOrDefault(r => r.Id == project)?.Needs.All(IsDone) ?? true);
        queue.RemoveAll(q => IsDone(Project(q)));
        if (active.Length > 0 && !Startable(active)) { active = ""; secondsLeft = 0; }
    }

    /// <summary>Null if the section does not have the expected layout; it is then left alone.</summary>
    public static ResearchState? Read(byte[] section, SessionData session)
    {
        try
        {
            using var r = new BinaryReader(new MemoryStream(section), new UTF8Encoding(false, true));
            byte[] Block()
            {
                int n = r.ReadInt32();
                if (n < 0 || n > r.BaseStream.Length - r.BaseStream.Position) throw new FormatException();
                return r.ReadBytes(n);
            }
            byte[] research = Block(), pieces = Block();
            byte[] tail = r.ReadBytes((int)(r.BaseStream.Length - r.BaseStream.Position));

            var s = new ResearchState(session) { pieces = pieces, tail = tail };
            using var b = new BinaryReader(new MemoryStream(research), new UTF8Encoding(false, true));
            s.version = b.ReadByte();
            s.format = b.ReadByte();
            s.active = b.ReadString();
            s.secondsLeft = b.ReadDouble();
            for (int n = b.ReadByte(); n > 0; n--) s.queue.Add(b.ReadString());
            if (s.version is not (1 or 2) || s.format > 1 || !double.IsFinite(s.secondsLeft)) return null;
            s.rest = b.ReadBytes((int)(b.BaseStream.Length - b.BaseStream.Position));
            return s.Write(new HashSet<int>()).AsSpan().SequenceEqual(section) ? s : null;
        }
        catch (Exception e) when (e is FormatException or EndOfStreamException or ArgumentException or DecoderFallbackException)
        {
            return null;
        }
    }

    /// <summary>The section's new contents; settings of removed objects are dropped.</summary>
    public byte[] Write(IReadOnlySet<int> removedObjects)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms, new UTF8Encoding(false));
        w.Write(0);
        w.Write(version); w.Write(format); w.Write(active); w.Write(secondsLeft);
        w.Write((byte)queue.Count);
        foreach (string q in queue) w.Write(q);
        w.Write(rest);
        int length = (int)ms.Position - 4;
        byte[] kept = WithoutPieces(pieces, removedObjects);
        w.Write(kept.Length);
        w.Write(kept);
        w.Write(tail);
        byte[] result = ms.ToArray();
        BinaryPrimitives.WriteInt32LittleEndian(result, length);
        return result;
    }

    static byte[] WithoutPieces(byte[] pieces, IReadOnlySet<int> removed)
    {
        if (removed.Count == 0 || pieces.Length <= 2) return pieces;
        using var ms = new MemoryStream();
        ms.Write(stackalloc byte[2]);
        int n = BinaryPrimitives.ReadUInt16LittleEndian(pieces), p = 2, kept = 0;
        for (int k = 0; k < n; k++)
        {
            if (p + 5 > pieces.Length || p + 5 + pieces[p + 4] > pieces.Length) return pieces;
            int size = 5 + pieces[p + 4];
            if (!removed.Contains(BinaryPrimitives.ReadInt32LittleEndian(pieces.AsSpan(p)))) { ms.Write(pieces, p, size); kept++; }
            p += size;
        }
        if (p != pieces.Length) return pieces;
        byte[] result = ms.ToArray();
        BinaryPrimitives.WriteUInt16LittleEndian(result, (ushort)kept);
        return result;
    }
}
