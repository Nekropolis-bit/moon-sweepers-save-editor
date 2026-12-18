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
///   int32 length, (uint16 n × (int32 object id, byte size, bytes))   settings of placed pieces
///   int32 length, ...                                                stored goods, kept as they are
/// </summary>
public sealed class ResearchState
{
    const string Host = "local", NodePrefix = "research.";

    readonly List<UpgradeTree> trees;
    byte version, format;
    string active = "";
    double secondsLeft;
    readonly List<string> queue = [];
    byte[] rest = [], pieces = [], tail = [];

    ResearchState(List<UpgradeTree> trees) => this.trees = trees;

    /// <summary>False in worlds where everything is open from the start (creative).</summary>
    public bool Enabled => format == 1;

    public static bool IsResearchNode(string nodeId) => nodeId.StartsWith(NodePrefix, StringComparison.Ordinal);

    UpgradeTree? HostTree => trees.FirstOrDefault(t => t.Owner == Host);

    public bool IsDone(string project) => HostTree?.Nodes.Any(n => n.Id == NodePrefix + project && n.Level > 0) == true;

    /// <summary>Marks a project as finished, the same way the game records it.</summary>
    public void SetDone(string project, bool done)
    {
        if (done == IsDone(project)) return;
        string id = NodePrefix + project;
        var tree = HostTree;
        if (!done) { tree!.Nodes.RemoveAll(n => n.Id == id); return; }
        if (tree is null) trees.Add(tree = new UpgradeTree { Owner = Host });
        tree.Nodes.RemoveAll(n => n.Id == id);
        tree.Nodes.Add(new TreeNode { Id = id, Level = 1 });
        queue.RemoveAll(q => q == project);
        if (active == project) { active = ""; secondsLeft = 0; }
    }

    /// <summary>Null if the section does not have the expected layout; it is then left alone.</summary>
    public static ResearchState? Read(byte[] section, List<UpgradeTree> trees)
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

            var s = new ResearchState(trees) { pieces = pieces, tail = tail };
            using var b = new BinaryReader(new MemoryStream(research), new UTF8Encoding(false, true));
            s.version = b.ReadByte();
            s.format = b.ReadByte();
            s.active = b.ReadString();
            s.secondsLeft = b.ReadDouble();
            for (int n = b.ReadByte(); n > 0; n--) s.queue.Add(b.ReadString());
            if (s.version != 2 || s.format > 1 || !double.IsFinite(s.secondsLeft)) return null;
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
