using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using MoonSweeperEditor.Core;

namespace MoonSweeperEditor;

// The Avalonia twins of the controls in MoonSweeperEditor/Ui/Controls.cs (WPF): same names, same look.

/// <summary>Attached properties read by the button and navigation templates.</summary>
public sealed class Ui : AvaloniaObject
{
    /// <summary>Name of an icon in <see cref="GameArt.Icons"/>.</summary>
    public static readonly AttachedProperty<string?> IconProperty = AvaloniaProperty.RegisterAttached<Ui, Control, string?>("Icon");
    public static string? GetIcon(Control o) => o.GetValue(IconProperty);
    public static void SetIcon(Control o, string? v) => o.SetValue(IconProperty, v);

    /// <summary>Heading above a navigation entry (first entry of a group).</summary>
    public static readonly AttachedProperty<string?> GroupProperty = AvaloniaProperty.RegisterAttached<Ui, Control, string?>("Group");
    public static string? GetGroup(Control o) => o.GetValue(GroupProperty);
    public static void SetGroup(Control o, string? v) => o.SetValue(GroupProperty, v);

    public static Color Parse(string? hex) => string.IsNullOrEmpty(hex) ? Colors.Transparent : Color.Parse(hex);

    static readonly Dictionary<string, Geometry> Geometries = [];

    /// <summary>Draws an icon into a square.</summary>
    public static void DrawIcon(DrawingContext dc, string? name, Rect box, IBrush stroke)
    {
        if (name is null || !GameArt.Icons.TryGetValue(name, out string? data)) return;
        if (!Geometries.TryGetValue(name, out var g)) Geometries[name] = g = Geometry.Parse(data);
        using (dc.PushTransform(Matrix.CreateScale(box.Width / 24, box.Height / 24) * Matrix.CreateTranslation(box.X, box.Y)))
            dc.DrawGeometry(null, new Pen(stroke, 1.9, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), g);
    }

    public static Geometry Arc(Point c, double r, double fraction)
    {
        double a = Math.Clamp(fraction, 0, 0.9999) * 2 * Math.PI;
        var g = new StreamGeometry();
        using var x = g.Open();
        x.BeginFigure(new Point(c.X, c.Y - r), false);
        x.ArcTo(new Point(c.X + r * Math.Sin(a), c.Y - r * Math.Cos(a)), new Size(r, r), 0, fraction > 0.5, SweepDirection.Clockwise);
        x.EndFigure(false);
        return g;
    }

    public static LinearGradientBrush Gradient(Color from, Color to, double x, double y) => new()
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(x, y, RelativeUnit.Relative),
        GradientStops = { new GradientStop(from, 0), new GradientStop(to, 1) },
    };
}

static class ColorExtensions
{
    public static Color Alpha(this Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);
    public static SolidColorBrush Brush(this Color c) => new(c);
}

/// <summary>A line icon in the colour of the surrounding text (or its own <see cref="Stroke"/>).</summary>
public sealed class Glyph : Control
{
    public static readonly StyledProperty<string?> IconProperty = AvaloniaProperty.Register<Glyph, string?>(nameof(Icon));
    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<Glyph, IBrush?>(nameof(Stroke));
    public static readonly StyledProperty<string?> AccentProperty = AvaloniaProperty.Register<Glyph, string?>(nameof(Accent));
    public string? Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public IBrush? Stroke { get => GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    public string? Accent { get => GetValue(AccentProperty); set => SetValue(AccentProperty, value); }

    static Glyph()
    {
        WidthProperty.OverrideDefaultValue<Glyph>(16);
        HeightProperty.OverrideDefaultValue<Glyph>(16);
        VerticalAlignmentProperty.OverrideDefaultValue<Glyph>(VerticalAlignment.Center);
        AffectsRender<Glyph>(IconProperty, StrokeProperty, AccentProperty, TextElement.ForegroundProperty);
    }

    public override void Render(DrawingContext dc) =>
        Ui.DrawIcon(dc, Icon, new Rect(Bounds.Size), Accent is { } a ? Ui.Parse(a).Brush() : Stroke ?? TextElement.GetForeground(this) ?? Brushes.White);
}

/// <summary>Hexagonal tile with an icon.</summary>
public sealed class HexIcon : Control
{
    public static readonly StyledProperty<string?> IconProperty = AvaloniaProperty.Register<HexIcon, string?>(nameof(Icon));
    public static readonly StyledProperty<string?> AccentProperty = AvaloniaProperty.Register<HexIcon, string?>(nameof(Accent), GameArt.Violet);
    public string? Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public string? Accent { get => GetValue(AccentProperty); set => SetValue(AccentProperty, value); }

    static HexIcon()
    {
        WidthProperty.OverrideDefaultValue<HexIcon>(40);
        HeightProperty.OverrideDefaultValue<HexIcon>(40);
        VerticalAlignmentProperty.OverrideDefaultValue<HexIcon>(VerticalAlignment.Center);
        AffectsRender<HexIcon>(IconProperty, AccentProperty);
    }

    public override void Render(DrawingContext dc)
    {
        double s = Math.Min(Bounds.Width, Bounds.Height);
        var c = Ui.Parse(Accent);
        var hex = new StreamGeometry();
        using (var g = hex.Open())
        {
            g.BeginFigure(new Point(s / 2, .5), true);
            foreach (var p in new Point[] { new(s - 1.5, s * .26), new(s - 1.5, s * .74), new(s / 2, s - .5), new(1.5, s * .74), new(1.5, s * .26) }) g.LineTo(p);
            g.EndFigure(true);
        }
        dc.DrawGeometry(Ui.Gradient(c.Alpha(78), c.Alpha(14), .5, 1), new Pen(c.Alpha(130).Brush()), hex);
        double i = Math.Round(s * .48);
        Ui.DrawIcon(dc, Icon, new Rect((s - i) / 2, (s - i) / 2, i, i), c.Brush());
    }
}

/// <summary>HUD panel: dark glass, hairline border, glowing corner brackets (template in App.axaml).</summary>
public sealed class HudCard : ContentControl
{
    public static readonly StyledProperty<string?> AccentProperty = AvaloniaProperty.Register<HudCard, string?>(nameof(Accent), GameArt.Cyan);
    public static readonly StyledProperty<bool> StrongProperty = AvaloniaProperty.Register<HudCard, bool>(nameof(Strong));
    public string? Accent { get => GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
    public bool Strong { get => GetValue(StrongProperty); set => SetValue(StrongProperty, value); }
}

public sealed class HudCorners : Control
{
    public static readonly StyledProperty<string?> AccentProperty = AvaloniaProperty.Register<HudCorners, string?>(nameof(Accent), GameArt.Cyan);
    public static readonly StyledProperty<bool> StrongProperty = AvaloniaProperty.Register<HudCorners, bool>(nameof(Strong));
    public string? Accent { get => GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
    public bool Strong { get => GetValue(StrongProperty); set => SetValue(StrongProperty, value); }

    static HudCorners()
    {
        IsHitTestVisibleProperty.OverrideDefaultValue<HudCorners>(false);
        AffectsRender<HudCorners>(AccentProperty, StrongProperty);
    }

    public override void Render(DrawingContext dc)
    {
        double w = Bounds.Width, h = Bounds.Height, k = Math.Min(14, Math.Min(w, h) / 4);
        if (w < 20 || h < 20) return;
        var c = Ui.Parse(Accent);
        const double o = .8;
        var g = new StreamGeometry();
        using (var x = g.Open())
        {
            void L(Point a, Point m, Point b) { x.BeginFigure(a, false); x.LineTo(m); x.LineTo(b); x.EndFigure(false); }
            L(new(o, k), new(o, o), new(k, o));
            L(new(w - k, o), new(w - o, o), new(w - o, k));
            L(new(w - o, h - k), new(w - o, h - o), new(w - k, h - o));
            L(new(k, h - o), new(o, h - o), new(o, h - k));
        }
        dc.DrawGeometry(null, new Pen(c.Alpha(Strong ? (byte)235 : (byte)140).Brush(), 1.6), g);
        dc.DrawRectangle(Ui.Gradient(c.Alpha(Strong ? (byte)100 : (byte)45), c.Alpha(0), 1, 0), null, new Rect(k + 4, .5, Math.Max(0, w * .45), 1));
    }
}

/// <summary>A level as clickable segments: click one to set that level, click the highest lit one to go one down.</summary>
public sealed class LevelBar : Control
{
    const double Gap = 4;
    int hover = -1;

    public static readonly StyledProperty<int> ValueProperty = AvaloniaProperty.Register<LevelBar, int>(nameof(Value), defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<int> MaximumProperty = AvaloniaProperty.Register<LevelBar, int>(nameof(Maximum), 1);
    public static readonly StyledProperty<int> MinimumProperty = AvaloniaProperty.Register<LevelBar, int>(nameof(Minimum));
    public static readonly StyledProperty<string?> AccentProperty = AvaloniaProperty.Register<LevelBar, string?>(nameof(Accent), GameArt.Violet);
    public int Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public int Maximum { get => GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public int Minimum { get => GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public string? Accent { get => GetValue(AccentProperty); set => SetValue(AccentProperty, value); }

    static LevelBar()
    {
        HeightProperty.OverrideDefaultValue<LevelBar>(22);
        VerticalAlignmentProperty.OverrideDefaultValue<LevelBar>(VerticalAlignment.Center);
        AffectsRender<LevelBar>(ValueProperty, MaximumProperty, MinimumProperty, AccentProperty);
    }

    public LevelBar() => Cursor = new Cursor(StandardCursorType.Hand);

    double Segment => (Bounds.Width - Gap * (Maximum - 1)) / Math.Max(1, Maximum);
    int At(Point p) => Math.Clamp((int)(p.X / (Segment + Gap)), 0, Math.Max(0, Maximum - 1));

    public override void Render(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));
        var c = Ui.Parse(Accent);
        double s = Segment, y = (Bounds.Height - 9) / 2;
        if (s <= 0) return;
        for (int i = 0; i < Maximum; i++)
        {
            bool on = i < Value, hot = hover >= 0 && i <= hover;
            IBrush fill = on ? Ui.Gradient(Lighter(c), c, 1, 0) : (hot ? c.Alpha(90) : Color.FromRgb(30, 37, 56)).Brush();
            dc.DrawRectangle(fill, hot ? new Pen(c.Brush()) : null, new Rect(i * (s + Gap), y, s, 9), 2.5, 2.5);
        }
    }

    static Color Lighter(Color c) => Color.FromRgb((byte)Math.Min(255, c.R + 45), (byte)Math.Min(255, c.G + 45), (byte)Math.Min(255, c.B + 45));

    protected override void OnPointerMoved(PointerEventArgs e) { int i = At(e.GetPosition(this)); if (i != hover) { hover = i; InvalidateVisual(); } }
    protected override void OnPointerExited(PointerEventArgs e) { hover = -1; InvalidateVisual(); }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        int level = At(e.GetPosition(this)) + 1;
        SetCurrentValue(ValueProperty, Math.Max(Minimum, level == Value ? level - 1 : level));
        e.Handled = true;
    }
}

/// <summary>Progress ring with a value in the middle.</summary>
public sealed class Ring : Control
{
    public static readonly StyledProperty<double> FractionProperty = AvaloniaProperty.Register<Ring, double>(nameof(Fraction));
    public static readonly StyledProperty<string?> AccentProperty = AvaloniaProperty.Register<Ring, string?>(nameof(Accent), GameArt.Violet);
    public static readonly StyledProperty<string?> IconProperty = AvaloniaProperty.Register<Ring, string?>(nameof(Icon));
    public double Fraction { get => GetValue(FractionProperty); set => SetValue(FractionProperty, value); }
    public string? Accent { get => GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
    public string? Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }

    static Ring()
    {
        WidthProperty.OverrideDefaultValue<Ring>(92);
        HeightProperty.OverrideDefaultValue<Ring>(92);
        VerticalAlignmentProperty.OverrideDefaultValue<Ring>(VerticalAlignment.Center);
        AffectsRender<Ring>(FractionProperty, AccentProperty, IconProperty);
    }

    public override void Render(DrawingContext dc)
    {
        double s = Math.Min(Bounds.Width, Bounds.Height), t = s * .085, r = (s - t) / 2;
        var c = Ui.Parse(Accent);
        var m = new Point(s / 2, s / 2);
        dc.DrawEllipse(null, new Pen(Color.FromRgb(30, 37, 56).Brush(), t), m, r, r);
        if (Fraction > 0) dc.DrawGeometry(null, new Pen(c.Brush(), t, lineCap: PenLineCap.Round), Ui.Arc(m, r, Fraction));
        double i = s * .19;
        if (Icon is not null) Ui.DrawIcon(dc, Icon, new Rect(m.X - i / 2, s * .25, i, i), c.Brush());
        var text = new FormattedText(Fraction >= 1 ? "100 %" : $"{Math.Floor(Fraction * 100)} %", Loc.Instance.Culture, FlowDirection.LeftToRight,
            new Typeface((FontFamily)this.FindResource("DisplayFont")!, FontStyle.Normal, FontWeight.SemiBold), s * .18, Brushes.White);
        dc.DrawText(text, new Point(m.X - text.Width / 2, Icon is null ? m.Y - text.Height / 2 : s * .49));
    }
}

/// <summary>The moon, lit as far as it has been cleaned: new moon at 0 %, full moon at 100 %.</summary>
public sealed class MoonGauge : Control
{
    public static readonly StyledProperty<double> FractionProperty = AvaloniaProperty.Register<MoonGauge, double>(nameof(Fraction));
    public double Fraction { get => GetValue(FractionProperty); set => SetValue(FractionProperty, value); }

    static readonly (double X, double Y, double R)[] Craters =
        [(-.34, -.30, .20), (.22, -.48, .11), (.40, -.06, .17), (-.08, .12, .13), (-.50, .22, .12), (.16, .46, .19), (-.22, .60, .08), (.60, .34, .08), (.02, -.20, .06)];

    static MoonGauge()
    {
        WidthProperty.OverrideDefaultValue<MoonGauge>(168);
        HeightProperty.OverrideDefaultValue<MoonGauge>(168);
        VerticalAlignmentProperty.OverrideDefaultValue<MoonGauge>(VerticalAlignment.Center);
        AffectsRender<MoonGauge>(FractionProperty);
    }

    public override void Render(DrawingContext dc)
    {
        double s = Math.Min(Bounds.Width, Bounds.Height), r = s * .39;
        var m = new Point(s / 2, s / 2);
        var violet = Ui.Parse(GameArt.Violet);

        dc.DrawEllipse(Radial(violet.Alpha(70), violet.Alpha(0), .5, .5, .5), null, m, s / 2, s / 2);
        dc.DrawEllipse(null, new Pen(Color.FromRgb(36, 42, 66).Brush(), 2), m, s * .46, s * .46);
        if (Fraction > 0) dc.DrawGeometry(null, new Pen(violet.Brush(), 3, lineCap: PenLineCap.Round), Ui.Arc(m, s * .46, Fraction));

        Disc(Color.FromRgb(38, 42, 62), Color.FromRgb(20, 22, 36), 60);
        if (Fraction <= 0) return;
        using (dc.PushGeometryClip(Lit(m, r, Math.Min(1, Fraction))))
            Disc(Color.FromRgb(250, 249, 255), Color.FromRgb(168, 164, 196), 70);

        void Disc(Color light, Color dark, byte crater)
        {
            dc.DrawEllipse(Radial(light, dark, .42, .38, .72), null, m, r, r);
            foreach (var (x, y, cr) in Craters)
                dc.DrawEllipse(dark.Alpha(crater).Brush(), new Pen(light.Alpha(60).Brush()), new Point(m.X + x * r, m.Y + y * r), cr * r, cr * r * .92);
        }
    }

    static RadialGradientBrush Radial(Color from, Color to, double x, double y, double radius) => new()
    {
        Center = new RelativePoint(x, y, RelativeUnit.Relative), GradientOrigin = new RelativePoint(x, y, RelativeUnit.Relative),
        RadiusX = new RelativeScalar(radius, RelativeUnit.Relative), RadiusY = new RelativeScalar(radius, RelativeUnit.Relative),
        GradientStops = { new GradientStop(from, 0), new GradientStop(to, 1) },
    };

    /// <summary>Lit part of the disc: the right edge and the terminator, an ellipse whose width follows the fraction.</summary>
    static Geometry Lit(Point m, double r, double f)
    {
        var g = new StreamGeometry();
        using var x = g.Open();
        var top = new Point(m.X, m.Y - r);
        x.BeginFigure(top, true);
        x.ArcTo(new Point(m.X, m.Y + r), new Size(r, r), 0, false, SweepDirection.Clockwise);
        x.ArcTo(top, new Size(Math.Max(.01, Math.Abs(1 - 2 * f) * r), r), 0, false, f > .5 ? SweepDirection.Clockwise : SweepDirection.CounterClockwise);
        x.EndFigure(true);
        return g;
    }
}

/// <summary>Heading of a page: icon, path line, title, one sentence, and optional buttons on the right.</summary>
public sealed class PageHead : ContentControl
{
    public static readonly StyledProperty<string> TitleProperty = AvaloniaProperty.Register<PageHead, string>(nameof(Title), "");
    public static readonly StyledProperty<string> CapsProperty = AvaloniaProperty.Register<PageHead, string>(nameof(Caps), "");
    public static readonly StyledProperty<string> SubProperty = AvaloniaProperty.Register<PageHead, string>(nameof(Sub), "");
    public static readonly StyledProperty<string> PathProperty = AvaloniaProperty.Register<PageHead, string>(nameof(Path), "");
    public static readonly StyledProperty<string?> IconProperty = AvaloniaProperty.Register<PageHead, string?>(nameof(Icon));
    public string Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Caps { get => GetValue(CapsProperty); set => SetValue(CapsProperty, value); }
    public string Sub { get => GetValue(SubProperty); set => SetValue(SubProperty, value); }
    public string Path { get => GetValue(PathProperty); set => SetValue(PathProperty, value); }
    public string? Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == TitleProperty) Caps = (Title ?? "").ToUpper(Loc.Instance.Culture);
    }
}

/// <summary>Heading of a section: accent bar, title, dividing line, and optional content on the right.</summary>
public sealed class SectionHead : ContentControl
{
    public static readonly StyledProperty<string> TitleProperty = AvaloniaProperty.Register<SectionHead, string>(nameof(Title), "");
    public static readonly StyledProperty<string> CapsProperty = AvaloniaProperty.Register<SectionHead, string>(nameof(Caps), "");
    public static readonly StyledProperty<string> SubProperty = AvaloniaProperty.Register<SectionHead, string>(nameof(Sub), "");
    public static readonly StyledProperty<string> CountProperty = AvaloniaProperty.Register<SectionHead, string>(nameof(Count), "");
    public static readonly StyledProperty<string?> IconProperty = AvaloniaProperty.Register<SectionHead, string?>(nameof(Icon));
    public static readonly StyledProperty<string?> AccentProperty = AvaloniaProperty.Register<SectionHead, string?>(nameof(Accent), GameArt.Violet);
    public string Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Caps { get => GetValue(CapsProperty); set => SetValue(CapsProperty, value); }
    public string Sub { get => GetValue(SubProperty); set => SetValue(SubProperty, value); }
    public string Count { get => GetValue(CountProperty); set => SetValue(CountProperty, value); }
    public string? Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public string? Accent { get => GetValue(AccentProperty); set => SetValue(AccentProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == TitleProperty) Caps = (Title ?? "").ToUpper(Loc.Instance.Culture);
    }
}

/// <summary>Small rounded tag.</summary>
public sealed class Chip : ContentControl
{
    public static readonly StyledProperty<string> TextProperty = AvaloniaProperty.Register<Chip, string>(nameof(Text), "");
    public static readonly StyledProperty<string?> AccentProperty = AvaloniaProperty.Register<Chip, string?>(nameof(Accent), GameArt.Cyan);
    public string Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public string? Accent { get => GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
}

/// <summary>Colour text ("#RRGGBB") to a brush; the parameter is the opacity in percent.</summary>
public sealed class HexBrush : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Ui.Parse(value as string).Alpha((byte)(parameter is string p ? int.Parse(p, CultureInfo.InvariantCulture) * 255 / 100 : 255)).Brush();
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => BindingOperations.DoNothing;
}

/// <summary>Cards in as many equal columns as fit; all cards of a row are equally high.</summary>
public sealed class CardGrid : Panel
{
    public double MinItemWidth { get; set; } = 300;
    public double Gap { get; set; } = 14;
    public int MaxColumns { get; set; } = 6;

    int Columns(double width) => Math.Max(1, Math.Min(MaxColumns, (int)((width + Gap) / (MinItemWidth + Gap))));
    IEnumerable<Control[]> Rows(int cols) => Children.Where(c => c.IsVisible).Chunk(cols);

    protected override Size MeasureOverride(Size available)
    {
        double width = double.IsInfinity(available.Width) ? MinItemWidth * 2 : available.Width, total = 0;
        int cols = Columns(width);
        double cw = (width - Gap * (cols - 1)) / cols;
        foreach (var row in Rows(cols))
        {
            foreach (var c in row) c.Measure(new Size(cw, double.PositiveInfinity));
            total += row.Max(c => c.DesiredSize.Height) + Gap;
        }
        return new Size(width, Math.Max(0, total - Gap));
    }

    protected override Size ArrangeOverride(Size final)
    {
        int cols = Columns(final.Width);
        double cw = (final.Width - Gap * (cols - 1)) / cols, y = 0;
        foreach (var row in Rows(cols))
        {
            double h = row.Max(c => c.DesiredSize.Height);
            for (int i = 0; i < row.Length; i++) row[i].Arrange(new Rect(i * (cw + Gap), y, cw, h));
            y += h + Gap;
        }
        return final;
    }
}

/// <summary>Puts the research projects of a stage at their places in the tree.</summary>
public sealed class TreePanel : Panel
{
    List<ResearchRow> Rows => [.. Children.Select(c => c.DataContext).OfType<ResearchRow>()];

    protected override Size MeasureOverride(Size available)
    {
        var rows = Rows;
        double width = double.IsInfinity(available.Width) ? 900 : available.Width;
        var size = new Size(ResearchMap.Widths(rows, width).Node, ResearchMap.NodeHeight);
        foreach (var c in Children) c.Measure(size);
        return new Size(width, ResearchMap.Height(rows));
    }

    protected override Size ArrangeOverride(Size final)
    {
        var (node, gap) = ResearchMap.Widths(Rows, final.Width);
        foreach (var c in Children)
            if (c.DataContext is ResearchRow r) c.Arrange(new Rect(r.Column * (node + gap), r.Line * ResearchMap.LineHeight, node, ResearchMap.NodeHeight));
        return final;
    }
}

/// <summary>The lines of the research tree, drawn behind a <see cref="TreePanel"/> of the same size.</summary>
public sealed class TreeLines : Control
{
    IReadOnlyList<ResearchRow> rows = [];
    ResearchRow? selected;
    public IReadOnlyList<ResearchRow> Rows { get => rows; set { rows = value; InvalidateVisual(); } }
    public ResearchRow? Selected { get => selected; set { selected = value; InvalidateVisual(); } }

    public TreeLines() => IsHitTestVisible = false;
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); Row.AnyChanged += InvalidateVisual; }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { base.OnDetachedFromVisualTree(e); Row.AnyChanged -= InvalidateVisual; }

    public override void Render(DrawingContext dc)
    {
        // Lines of the chosen project last, on top of the others.
        foreach (var link in ResearchMap.Links(rows, Bounds.Width).OrderBy(l => l.From == selected || l.To == selected))
        {
            var style = ResearchMap.StyleOf(link, selected);
            var brush = Ui.Parse(style.Colour).Alpha(style.Opacity).Brush();
            var pen = new Pen(brush, style.Width, style.Dashed ? new DashStyle([3, 2], 0) : null, lineJoin: PenLineJoin.Round);
            var g = new StreamGeometry();
            using (var x = g.Open())
            {
                x.BeginFigure(new Point(link.Corners[0].X, link.Corners[0].Y), false);
                foreach (var (px, py) in link.Corners.Skip(1)) x.LineTo(new Point(px, py));
                x.EndFigure(false);
            }
            dc.DrawGeometry(null, pen, g);
            var (ex, ey) = link.Corners[^1];
            dc.DrawEllipse(brush, null, new Point(ex, ey), 3.5, 3.5);
        }
    }
}
