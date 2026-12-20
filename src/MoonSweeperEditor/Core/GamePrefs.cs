using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace MoonSweeperEditor.Core;

/// <summary>Text values the game keeps outside of its saves (Unity PlayerPrefs): in the registry, under Proton in the registry file of the Wine prefix.</summary>
public abstract class GamePrefs
{
    protected const string Key = @"Software\DragDropGames\MoonSweepers";

    public abstract string? Read(string name);

    /// <summary>Changes a value that exists.</summary>
    public abstract void Write(string name, string text);

    /// <summary>Unity stores a value under its name and a hash of it.</summary>
    protected static string ValueName(string name)
    {
        uint hash = 5381;
        foreach (char c in name) hash = unchecked(hash * 33) ^ c;
        return $"{name}_h{hash.ToString(CultureInfo.InvariantCulture)}";
    }

    protected static string Decode(byte[] data) => Encoding.UTF8.GetString(data).TrimEnd('\0');
    protected static byte[] Encode(string text) => Encoding.UTF8.GetBytes(text + "\0");
}

public sealed class RegistryPrefs : GamePrefs
{
    public override string? Read(string name)
    {
        if (!OperatingSystem.IsWindows()) return null;
        using var key = Registry.CurrentUser.OpenSubKey(Key);
        return key?.GetValue(ValueName(name)) is byte[] data ? Decode(data) : null;
    }

    public override void Write(string name, string text)
    {
        if (!OperatingSystem.IsWindows()) return;
        using var key = Registry.CurrentUser.OpenSubKey(Key, writable: true) ?? throw new IOException(Key);
        key.SetValue(ValueName(name), Encode(text), RegistryValueKind.Binary);
    }
}

/// <summary>user.reg of a Wine prefix. Lines: [Key\\Path] time, then "name"=hex:31,7c,\ with continuation lines.</summary>
public sealed class WinePrefs(string file) : GamePrefs
{
    // Byte for byte: everything else in the file has to stay as it is.
    static readonly Encoding Bytes = Encoding.Latin1;

    static Match Find(string text, string name)
    {
        var section = Regex.Match(text, @"^\[" + Regex.Escape(Key.Replace(@"\", @"\\")) + @"\][^\n]*\n(?:(?!\[)[^\n]+\n|\n)*", RegexOptions.Multiline | RegexOptions.IgnoreCase);
        if (!section.Success) return Match.Empty;
        var value = new Regex("^\"" + Regex.Escape(ValueName(name)) + "\"=hex:([0-9a-f]{2}(?:,(?:\\\\\r?\n[ \t]*)?[0-9a-f]{2})*)", RegexOptions.Multiline | RegexOptions.IgnoreCase);
        var found = value.Match(text, section.Index);
        return found.Success && found.Index < section.Index + section.Length ? found : Match.Empty;
    }

    public override string? Read(string name)
    {
        if (!File.Exists(file)) return null;
        var m = Find(File.ReadAllText(file, Bytes), name);
        return m.Success ? Decode([.. Regex.Matches(m.Groups[1].Value, "[0-9a-fA-F]{2}").Select(x => Convert.ToByte(x.Value, 16))]) : null;
    }

    public override void Write(string name, string text)
    {
        string all = File.ReadAllText(file, Bytes);
        var m = Find(all, name);
        if (!m.Success) throw new IOException(Path.GetFileName(file));
        var hex = new StringBuilder();
        int column = ValueName(name).Length + 7;
        byte[] data = Encode(text);
        for (int i = 0; i < data.Length; i++)
        {
            hex.Append(data[i].ToString("x2", CultureInfo.InvariantCulture));
            if (i == data.Length - 1) break;
            hex.Append(',');
            if ((column += 3) > 76) { hex.Append("\\\n  "); column = 2; }
        }
        var old = m.Groups[1];
        string temp = file + ".editor-tmp";
        File.WriteAllText(temp, all[..old.Index] + hex + all[(old.Index + old.Length)..], Bytes);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(temp, File.GetUnixFileMode(file));
        File.Move(temp, file, overwrite: true);
    }
}
