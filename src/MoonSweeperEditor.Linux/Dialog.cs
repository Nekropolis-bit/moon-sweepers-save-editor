using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Layout;
using Avalonia.Media;
using MoonSweeperEditor.Core;

namespace MoonSweeperEditor;

/// <summary>Small dark message box (Avalonia has none built in).</summary>
static class Dialog
{
    public static Task Info(Window owner, string text, string title) => Show(owner, text, title, question: false);

    public static Task<bool> Ask(Window owner, string text, string title) => Show(owner, text, title, question: true);

    static Task<bool> Show(Window owner, string text, string title, bool question)
    {
        var window = new Window
        {
            Title = title,
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (IBrush)owner.FindResource("Surface")!,
            Foreground = (IBrush)owner.FindResource("Text")!,
            FontSize = 13,
        };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 10 };
        var primary = new Button { Content = Text.Of(question ? "Yes" : "Ok"), MinWidth = 90, IsDefault = true };
        primary.Classes.Add("accent");
        primary.Click += (_, _) => window.Close(true);
        if (question)
        {
            var no = new Button { Content = Text.Of("No"), MinWidth = 90, IsCancel = true };
            no.Click += (_, _) => window.Close(false);
            buttons.Children.Add(no);
        }
        buttons.Children.Add(primary);

        var body = new StackPanel { MaxWidth = 470, MinWidth = 300 };
        body.Children.Add(new TextBlock { Text = title, FontFamily = (FontFamily)owner.FindResource("DisplayFont")!, FontSize = 20, FontWeight = FontWeight.SemiBold });
        body.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 22), LineHeight = 19, Foreground = (IBrush)owner.FindResource("Muted")! });
        body.Children.Add(buttons);
        var hex = new HexIcon { Icon = question ? "warning" : "info", Width = 52, Height = 52, Margin = new Thickness(0, 0, 20, 0), VerticalAlignment = VerticalAlignment.Top };
        DockPanel.SetDock(hex, Dock.Left);
        window.Content = new HudCard { Accent = GameArt.Violet, Strong = true, Padding = new Thickness(26, 24, 26, 22), Content = new DockPanel { Children = { hex, body } } };
        return window.ShowDialog<bool>(owner);
    }
}

/// <summary>Hotbar slot (tool id) ⇄ <see cref="Choice"/>; Choice is a record, so a new instance selects the matching item.</summary>
public sealed class ChoiceConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => new Choice(value as string ?? "");
    // null happens while the item list is rebuilt; that must not clear the slot.
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Choice c ? c.Id : Avalonia.Data.BindingOperations.DoNothing;
}
