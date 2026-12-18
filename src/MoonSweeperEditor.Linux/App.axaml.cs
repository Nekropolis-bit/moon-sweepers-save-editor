using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using MoonSweeperEditor.Core;

namespace MoonSweeperEditor;

public partial class App : Application
{
    /// <summary>"--root &lt;dir&gt;" points the editor at a copy (testing); overrides the saved and the detected folder.</summary>
    public static string? RootOverride { get; private set; }

    /// <summary>"--snapshot &lt;dir&gt;" renders every tab to PNG files and exits (UI check without clicking).</summary>
    public static string? SnapshotDir { get; private set; }

    /// <summary>"--lang de|en" overrides the saved language for this run (screenshots).</summary>
    public static string? LanguageOverride { get; private set; }

    /// <summary>"--mask-user" hides the user name, the account folder and the player name (screenshots).</summary>
    public static bool MaskUser { get; private set; }

    public static void ParseArgs(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            string? next = i + 1 < args.Length ? args[i + 1] : null;
            switch (args[i])
            {
                case "--root" when next is not null: RootOverride = next; break;
                case "--snapshot" when next is not null: SnapshotDir = next; break;
                case "--lang" when next is not null: LanguageOverride = next; break;
                case "--mask-user": MaskUser = true; break;
            }
        }
    }

    /// <summary>--root, then the folder picked by hand, then the detected one, then the expected default (for the "not found" message).</summary>
    public static string ResolveRoot(AppSettings settings)
    {
        if (RootOverride is not null) return RootOverride;
        if (settings.SaveRoot is { } saved && Directory.Exists(Path.Combine(saved, "MoonSessions"))) return saved;
        if (!OperatingSystem.IsLinux()) return SaveStore.DefaultRoot;
        return LinuxSaveLocator.Find() ?? LinuxSaveLocator.NativePath;
    }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Path for display: the home folder is always shown as ~; --mask-user also hides the account folder.</summary>
    public static string ShowPath(string? path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        if (Path.IsPathRooted(path)) path = Path.GetFullPath(path); // a bare folder name stays as it is
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (home.Length > 0 && path.StartsWith(home, StringComparison.OrdinalIgnoreCase)) path = "~" + path[home.Length..];
        if (!MaskUser) return path;
        return Regex.Replace(path, "[0-9a-f]{64}", "<account>");
    }
}
