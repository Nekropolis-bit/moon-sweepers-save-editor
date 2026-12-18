using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MoonSweeperEditor.Core;

namespace MoonSweeperEditor;

/// <summary>Message box in the style of the editor.</summary>
static class Dialog
{
    public static void Info(Window owner, string text, string title) => Show(owner, text, title, "info", GameArt.Cyan, question: false);
    public static void Error(Window owner, string text, string title) => Show(owner, text, title, "warning", GameArt.Red, question: false);
    public static bool Ask(Window owner, string text, string title, bool warning = false) =>
        Show(owner, text, title, "warning", warning ? GameArt.Red : GameArt.Violet, question: true);

    static bool Show(Window owner, string text, string title, string icon, string accent, bool question)
    {
        var window = new Window
        {
            Title = title, Owner = owner, WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.WidthAndHeight, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, FontFamily = owner.FontFamily, FontSize = owner.FontSize,
            Foreground = owner.Foreground, Language = owner.Language, UseLayoutRounding = true,
        };

        Button Button(string key, string? style, bool result)
        {
            var b = new Button { Content = Loc.T(key), MinWidth = 96, Margin = new Thickness(10, 0, 0, 0), IsDefault = result, IsCancel = !result || !question };
            if (style is not null) b.Style = (Style)owner.FindResource(style);
            b.Click += (_, _) => { window.DialogResult = result; };
            return b;
        }

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
        if (question) buttons.Children.Add(Button("No", null, false));
        buttons.Children.Add(Button(question ? "Yes" : "Ok", "AccentButton", true));

        var body = new StackPanel { MaxWidth = 470, MinWidth = 300 };
        body.Children.Add(new TextBlock { Text = title, FontFamily = (FontFamily)owner.FindResource("DisplayFont"), FontSize = 20, FontWeight = FontWeights.SemiBold });
        body.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), LineHeight = 19, Foreground = (Brush)owner.FindResource("Muted") });
        body.Children.Add(buttons);

        var row = new DockPanel();
        var hex = new HexIcon { Icon = icon, Accent = accent, Width = 52, Height = 52, Margin = new Thickness(0, 0, 20, 0), VerticalAlignment = VerticalAlignment.Top };
        DockPanel.SetDock(hex, Dock.Left);
        row.Children.Add(hex);
        row.Children.Add(body);

        var card = new HudCard { Accent = accent, Strong = true, Padding = new Thickness(26, 24, 26, 22), Child = row, Background = (Brush)owner.FindResource("Surface") };
        card.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) window.DragMove(); };
        window.Content = card;
        return window.ShowDialog() == true;
    }
}
