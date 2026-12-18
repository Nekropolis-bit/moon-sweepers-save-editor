using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using MoonSweeperEditor.Core;

namespace MoonSweeperEditor;

/// <summary>Attached properties read by the button and navigation templates.</summary>
public static class Ui
{
    /// <summary>Name of an icon in <see cref="GameArt.Icons"/>.</summary>
    public static readonly DependencyProperty IconProperty = DependencyProperty.RegisterAttached("Icon", typeof(string), typeof(Ui), new PropertyMetadata(null));
    public static string? GetIcon(DependencyObject o) => (string?)o.GetValue(IconProperty);
    public static void SetIcon(DependencyObject o, string? v) => o.SetValue(IconProperty, v);

    /// <summary>Heading above a navigation entry (first entry of a group).</summary>
    public static readonly DependencyProperty GroupProperty = DependencyProperty.RegisterAttached("Group", typeof(string), typeof(Ui), new PropertyMetadata(null));
    public static string? GetGroup(DependencyObject o) => (string?)o.GetValue(GroupProperty);
    public static void SetGroup(DependencyObject o, string? v) => o.SetValue(GroupProperty, v);

    public static Color Parse(string? hex) =>
        string.IsNullOrEmpty(hex) ? Colors.Transparent : (Color)ColorConverter.ConvertFromString(hex);
    public static Color Alpha(this Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);
    public static SolidColorBrush Brush(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

    static readonly Dictionary<string, Geometry> Geometries = [];
    public static Geometry? Icon(string? name)
    {
        if (name is null || !GameArt.Icons.TryGetValue(name, out string? data)) return null;
        if (!Geometries.TryGetValue(name, out var g)) { g = Geometry.Parse(data); g.Freeze(); Geometries[name] = g; }
        return g;
    }

    /// <summary>Draws an icon into a square.</summary>
    public static void DrawIcon(DrawingContext dc, string? name, Rect box, Brush stroke)
    {
        if (Icon(name) is not { } g) return;
        var pen = new Pen(stroke, 1.9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        pen.Freeze();
        dc.PushTransform(new TranslateTransform(box.X, box.Y));
        dc.PushTransform(new ScaleTransform(box.Width / 24, box.Height / 24));
        dc.DrawGeometry(null, pen, g);
        dc.Pop();
        dc.Pop();
    }

    public static DependencyProperty Prop<TOwner, T>(string name, T value, bool twoWay = false) =>
        DependencyProperty.Register(name, typeof(T), typeof(TOwner), new FrameworkPropertyMetadata(value,
            FrameworkPropertyMetadataOptions.AffectsRender | (twoWay ? FrameworkPropertyMetadataOptions.BindsTwoWayByDefault : 0)));

    /// <summary>Default size of a control type. Not set in the constructor: that would win over sizes given in templates.</summary>
    public static void DefaultSize(Type type, double width, double height, bool centre = true)
    {
        FrameworkElement.WidthProperty.OverrideMetadata(type, new FrameworkPropertyMetadata(width));
        FrameworkElement.HeightProperty.OverrideMetadata(type, new FrameworkPropertyMetadata(height));
        if (centre) FrameworkElement.VerticalAlignmentProperty.OverrideMetadata(type, new FrameworkPropertyMetadata(VerticalAlignment.Center));
    }

    public static Geometry Arc(Point c, double r, double fraction)
    {
        double a = Math.Clamp(fraction, 0, 0.9999) * 2 * Math.PI;
        var g = new StreamGeometry();
        using (var x = g.Open())
        {
            x.BeginFigure(new Point(c.X, c.Y - r), false, false);
            x.ArcTo(new Point(c.X + r * Math.Sin(a), c.Y - r * Math.Cos(a)), new Size(r, r), 0, fraction > 0.5, SweepDirection.Clockwise, true, false);
        }
        g.Freeze();
        return g;
    }
}

/// <summary>A line icon in the colour of the surrounding text (or its own <see cref="Stroke"/>).</summary>
public sealed class Glyph : FrameworkElement
{
    public static readonly DependencyProperty IconProperty = Ui.Prop<Glyph, string?>("Icon", null);
    public static readonly DependencyProperty StrokeProperty = Ui.Prop<Glyph, Brush?>("Stroke", null);
    public static readonly DependencyProperty AccentProperty = Ui.Prop<Glyph, string?>("Accent", null);
    static readonly DependencyProperty ForegroundProperty = System.Windows.Documents.TextElement.ForegroundProperty.AddOwner(typeof(Glyph),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));

    public string? Icon { get => (string?)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public Brush? Stroke { get => (Brush?)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    public string? Accent { get => (string?)GetValue(AccentProperty); set => SetValue(AccentProperty, value); }

    static Glyph() => Ui.DefaultSize(typeof(Glyph), 16, 16);

    protected override void OnRender(DrawingContext dc) =>
        Ui.DrawIcon(dc, Icon, new Rect(0, 0, ActualWidth, ActualHeight), Accent is { } a ? Ui.Brush(Ui.Parse(a)) : Stroke ?? (Brush)GetValue(ForegroundProperty));
}

/// <summary>Hexagonal tile with an icon.</summary>
public sealed class HexIcon : FrameworkElement
{
    public static readonly DependencyProperty IconProperty = Ui.Prop<HexIcon, string?>("Icon", null);
    public static readonly DependencyProperty AccentProperty = Ui.Prop<HexIcon, string?>("Accent", GameArt.Violet);
    public string? Icon { get => (string?)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public string? Accent { get => (string?)GetValue(AccentProperty); set => SetValue(AccentProperty, value); }

    static HexIcon() => Ui.DefaultSize(typeof(HexIcon), 40, 40);

    protected override void OnRender(DrawingContext dc)
    {
        double s = Math.Min(ActualWidth, ActualHeight);
        var c = Ui.Parse(Accent);
        var hex = new StreamGeometry();
        using (var g = hex.Open())
        {
            g.BeginFigure(new Point(s / 2, 0.5), true, true);
            g.PolyLineTo([new(s - 1.5, s * .26), new(s - 1.5, s * .74), new(s / 2, s - .5), new(1.5, s * .74), new(1.5, s * .26)], true, true);
        }
        hex.Freeze();
        dc.DrawGeometry(new LinearGradientBrush(c.Alpha(78), c.Alpha(14), 60), new Pen(Ui.Brush(c.Alpha(130)), 1), hex);
        double i = Math.Round(s * .48);
        Ui.DrawIcon(dc, Icon, new Rect((s - i) / 2, (s - i) / 2, i, i), Ui.Brush(c));
    }
}

/// <summary>HUD panel: dark glass, hairline border, glowing corner brackets.</summary>
public sealed class HudCard : Border
{
    public static readonly DependencyProperty AccentProperty = Ui.Prop<HudCard, string?>("Accent", GameArt.Cyan);
    public static readonly DependencyProperty StrongProperty = Ui.Prop<HudCard, bool>("Strong", false);
    public string? Accent { get => (string?)GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
    public bool Strong { get => (bool)GetValue(StrongProperty); set => SetValue(StrongProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double w = ActualWidth, h = ActualHeight, k = Math.Min(14, Math.Min(w, h) / 4);
        if (w < 20 || h < 20) return;
        var c = Ui.Parse(Accent);
        const double o = .8;
        var g = new StreamGeometry();
        using (var x = g.Open())
        {
            void L(Point a, Point m, Point b) { x.BeginFigure(a, false, false); x.LineTo(m, true, false); x.LineTo(b, true, false); }
            L(new(o, k), new(o, o), new(k, o));
            L(new(w - k, o), new(w - o, o), new(w - o, k));
            L(new(w - o, h - k), new(w - o, h - o), new(w - k, h - o));
            L(new(k, h - o), new(o, h - o), new(o, h - k));
        }
        g.Freeze();
        dc.DrawGeometry(null, new Pen(Ui.Brush(c.Alpha(Strong ? (byte)235 : (byte)140)), 1.6), g);
        dc.DrawRectangle(new LinearGradientBrush(c.Alpha(Strong ? (byte)100 : (byte)45), c.Alpha(0), 0), null, new Rect(k + 4, .5, Math.Max(0, w * .45), 1));
    }
}

/// <summary>A level as clickable segments: click one to set that level, click the highest lit one to go one down.</summary>
public sealed class LevelBar : FrameworkElement
{
    const double Gap = 4;
    int hover = -1;

    public static readonly DependencyProperty ValueProperty = Ui.Prop<LevelBar, int>("Value", 0, twoWay: true);
    public static readonly DependencyProperty MaximumProperty = Ui.Prop<LevelBar, int>("Maximum", 1);
    public static readonly DependencyProperty MinimumProperty = Ui.Prop<LevelBar, int>("Minimum", 0);
    public static readonly DependencyProperty AccentProperty = Ui.Prop<LevelBar, string?>("Accent", GameArt.Violet);
    public int Value { get => (int)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public int Maximum { get => (int)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public int Minimum { get => (int)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public string? Accent { get => (string?)GetValue(AccentProperty); set => SetValue(AccentProperty, value); }

    static LevelBar() => Ui.DefaultSize(typeof(LevelBar), double.NaN, 22);
    public LevelBar() => Cursor = Cursors.Hand;

    double Segment => (ActualWidth - Gap * (Maximum - 1)) / Math.Max(1, Maximum);
    int At(Point p) => Math.Clamp((int)(p.X / (Segment + Gap)), 0, Maximum - 1);

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
        var c = Ui.Parse(Accent);
        double s = Segment, y = (ActualHeight - 9) / 2;
        if (s <= 0) return;
        for (int i = 0; i < Maximum; i++)
        {
            bool on = i < Value, hot = hover >= 0 && i <= hover;
            var r = new Rect(i * (s + Gap), y, s, 9);
            Brush fill = on ? new LinearGradientBrush(Lighter(c), c, 0) : Ui.Brush(hot ? c.Alpha(90) : Color.FromRgb(30, 37, 56));
            dc.DrawRoundedRectangle(fill, hot ? new Pen(Ui.Brush(c), 1) : null, r, 2.5, 2.5);
        }
    }

    static Color Lighter(Color c) => Color.FromRgb((byte)Math.Min(255, c.R + 45), (byte)Math.Min(255, c.G + 45), (byte)Math.Min(255, c.B + 45));

    protected override void OnMouseMove(MouseEventArgs e) { int i = At(e.GetPosition(this)); if (i != hover) { hover = i; InvalidateVisual(); } }
    protected override void OnMouseLeave(MouseEventArgs e) { hover = -1; InvalidateVisual(); }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        int level = At(e.GetPosition(this)) + 1;
        SetCurrentValue(ValueProperty, Math.Max(Minimum, level == Value ? level - 1 : level));
        e.Handled = true;
    }
}

/// <summary>Progress ring with a value in the middle.</summary>
public sealed class Ring : FrameworkElement
{
    public static readonly DependencyProperty FractionProperty = Ui.Prop<Ring, double>("Fraction", 0d);
    public static readonly DependencyProperty AccentProperty = Ui.Prop<Ring, string?>("Accent", GameArt.Violet);
    public static readonly DependencyProperty IconProperty = Ui.Prop<Ring, string?>("Icon", null);
    public double Fraction { get => (double)GetValue(FractionProperty); set => SetValue(FractionProperty, value); }
    public string? Accent { get => (string?)GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
    public string? Icon { get => (string?)GetValue(IconProperty); set => SetValue(IconProperty, value); }

    static Ring() => Ui.DefaultSize(typeof(Ring), 92, 92);

    protected override void OnRender(DrawingContext dc)
    {
        double s = Math.Min(ActualWidth, ActualHeight), t = s * .085, r = (s - t) / 2;
        var c = Ui.Parse(Accent);
        var m = new Point(s / 2, s / 2);
        dc.DrawEllipse(null, new Pen(Ui.Brush(Color.FromRgb(30, 37, 56)), t), m, r, r);
        if (Fraction > 0)
            dc.DrawGeometry(null, new Pen(Ui.Brush(c), t) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Ui.Arc(m, r, Fraction));
        double i = s * .19;
        if (Icon is not null) Ui.DrawIcon(dc, Icon, new Rect(m.X - i / 2, s * .25, i, i), Ui.Brush(c));
        var text = new FormattedText(Fraction >= 1 ? "100 %" : $"{Math.Floor(Fraction * 100)} %", Loc.Instance.Culture, FlowDirection.LeftToRight,
            new Typeface((FontFamily)FindResource("DisplayFont"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), s * .18, Brushes.White,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(text, new Point(m.X - text.Width / 2, Icon is null ? m.Y - text.Height / 2 : s * .49));
    }
}

/// <summary>The moon, lit as far as it has been cleaned: new moon at 0 %, full moon at 100 %.</summary>
public sealed class MoonGauge : FrameworkElement
{
    public static readonly DependencyProperty FractionProperty = Ui.Prop<MoonGauge, double>("Fraction", 0d);
    public double Fraction { get => (double)GetValue(FractionProperty); set => SetValue(FractionProperty, value); }

    static readonly (double X, double Y, double R)[] Craters =
        [(-.34, -.30, .20), (.22, -.48, .11), (.40, -.06, .17), (-.08, .12, .13), (-.50, .22, .12), (.16, .46, .19), (-.22, .60, .08), (.60, .34, .08), (.02, -.20, .06)];

    static MoonGauge() => Ui.DefaultSize(typeof(MoonGauge), 168, 168);

    protected override void OnRender(DrawingContext dc)
    {
        double s = Math.Min(ActualWidth, ActualHeight), r = s * .39;
        var m = new Point(s / 2, s / 2);
        var violet = Ui.Parse(GameArt.Violet);

        dc.DrawEllipse(new RadialGradientBrush(violet.Alpha(70), violet.Alpha(0)), null, m, s / 2, s / 2);
        dc.DrawEllipse(null, new Pen(Ui.Brush(Color.FromRgb(36, 42, 66)), 2), m, s * .46, s * .46);
        if (Fraction > 0)
            dc.DrawGeometry(null, new Pen(Ui.Brush(violet), 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Ui.Arc(m, s * .46, Fraction));

        Disc(Color.FromRgb(38, 42, 62), Color.FromRgb(20, 22, 36), 60);
        if (Fraction <= 0) return;
        dc.PushClip(Lit(m, r, Math.Min(1, Fraction)));
        Disc(Color.FromRgb(250, 249, 255), Color.FromRgb(168, 164, 196), 70);
        dc.Pop();

        void Disc(Color light, Color dark, byte crater)
        {
            dc.DrawEllipse(new RadialGradientBrush(light, dark) { GradientOrigin = new Point(.36, .30), Center = new Point(.42, .38), RadiusX = .72, RadiusY = .72 }, null, m, r, r);
            foreach (var (x, y, cr) in Craters)
                dc.DrawEllipse(Ui.Brush(dark.Alpha(crater)), new Pen(Ui.Brush(light.Alpha(60)), 1), new Point(m.X + x * r, m.Y + y * r), cr * r, cr * r * .92);
        }
    }

    /// <summary>Lit part of the disc: the right edge and the terminator, an ellipse whose width follows the fraction.</summary>
    static Geometry Lit(Point m, double r, double f)
    {
        var g = new StreamGeometry();
        using (var x = g.Open())
        {
            var top = new Point(m.X, m.Y - r);
            x.BeginFigure(top, true, true);
            x.ArcTo(new Point(m.X, m.Y + r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
            double w = Math.Max(.01, Math.Abs(1 - 2 * f) * r);
            x.ArcTo(top, new Size(w, r), 0, false, f > .5 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true, false);
        }
        g.Freeze();
        return g;
    }
}

/// <summary>Heading of a page: icon, path line, title, one sentence, and optional buttons on the right.</summary>
public sealed class PageHead : ContentControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register("Title", typeof(string), typeof(PageHead), new PropertyMetadata("", (d, e) => ((PageHead)d).Caps = ((string)e.NewValue).ToUpper(Loc.Instance.Culture)));
    public static readonly DependencyProperty CapsProperty = Ui.Prop<PageHead, string>("Caps", "");
    public static readonly DependencyProperty SubProperty = Ui.Prop<PageHead, string>("Sub", "");
    public static readonly DependencyProperty PathProperty = Ui.Prop<PageHead, string>("Path", "");
    public static readonly DependencyProperty IconProperty = Ui.Prop<PageHead, string?>("Icon", null);
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Caps { get => (string)GetValue(CapsProperty); set => SetValue(CapsProperty, value); }
    public string Sub { get => (string)GetValue(SubProperty); set => SetValue(SubProperty, value); }
    public string Path { get => (string)GetValue(PathProperty); set => SetValue(PathProperty, value); }
    public string? Icon { get => (string?)GetValue(IconProperty); set => SetValue(IconProperty, value); }
}

/// <summary>Heading of a section: accent bar, title, dividing line, and optional content on the right.</summary>
public sealed class SectionHead : ContentControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register("Title", typeof(string), typeof(SectionHead), new PropertyMetadata("", (d, e) => ((SectionHead)d).Caps = ((string)e.NewValue).ToUpper(Loc.Instance.Culture)));
    public static readonly DependencyProperty CapsProperty = Ui.Prop<SectionHead, string>("Caps", "");
    public static readonly DependencyProperty SubProperty = Ui.Prop<SectionHead, string>("Sub", "");
    public static readonly DependencyProperty CountProperty = Ui.Prop<SectionHead, string>("Count", "");
    public static readonly DependencyProperty IconProperty = Ui.Prop<SectionHead, string?>("Icon", null);
    public static readonly DependencyProperty AccentProperty = Ui.Prop<SectionHead, string?>("Accent", GameArt.Violet);
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Caps { get => (string)GetValue(CapsProperty); set => SetValue(CapsProperty, value); }
    public string Sub { get => (string)GetValue(SubProperty); set => SetValue(SubProperty, value); }
    public string Count { get => (string)GetValue(CountProperty); set => SetValue(CountProperty, value); }
    public string? Icon { get => (string?)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public string? Accent { get => (string?)GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
}

/// <summary>Small rounded tag.</summary>
public sealed class Chip : ContentControl
{
    public static readonly DependencyProperty TextProperty = Ui.Prop<Chip, string>("Text", "");
    public static readonly DependencyProperty AccentProperty = Ui.Prop<Chip, string?>("Accent", GameArt.Cyan);
    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public string? Accent { get => (string?)GetValue(AccentProperty); set => SetValue(AccentProperty, value); }
}

/// <summary>Colour text ("#RRGGBB") to a brush; the parameter is the opacity in percent.</summary>
public sealed class HexBrush : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
        Ui.Brush(Ui.Parse(value as string).Alpha((byte)(parameter is string p ? int.Parse(p) * 255 / 100 : 255)));
    public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Cards in as many equal columns as fit; all cards of a row are equally high.</summary>
public sealed class CardGrid : Panel
{
    public double MinItemWidth { get; set; } = 300;
    public double Gap { get; set; } = 14;
    public int MaxColumns { get; set; } = 6;

    int Columns(double width) => Math.Max(1, Math.Min(MaxColumns, (int)((width + Gap) / (MinItemWidth + Gap))));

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

    IEnumerable<UIElement[]> Rows(int cols) => InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed).Chunk(cols);
}

/// <summary>Puts the research projects of a stage at their places in the tree.</summary>
public sealed class TreePanel : Panel
{
    List<ResearchRow> Rows => [.. InternalChildren.Cast<FrameworkElement>().Select(c => c.DataContext).OfType<ResearchRow>()];

    protected override Size MeasureOverride(Size available)
    {
        var rows = Rows;
        double width = double.IsInfinity(available.Width) ? 900 : available.Width;
        var size = new Size(ResearchMap.Widths(rows, width).Node, ResearchMap.NodeHeight);
        foreach (FrameworkElement c in InternalChildren) c.Measure(size);
        return new Size(width, ResearchMap.Height(rows));
    }

    protected override Size ArrangeOverride(Size final)
    {
        var (node, gap) = ResearchMap.Widths(Rows, final.Width);
        foreach (FrameworkElement c in InternalChildren)
            if (c.DataContext is ResearchRow r) c.Arrange(new Rect(r.Column * (node + gap), r.Line * ResearchMap.LineHeight, node, ResearchMap.NodeHeight));
        return final;
    }
}

/// <summary>The lines of the research tree, drawn behind a <see cref="TreePanel"/> of the same size.</summary>
public sealed class TreeLines : FrameworkElement
{
    IReadOnlyList<ResearchRow> rows = [];
    ResearchRow? selected;
    public IReadOnlyList<ResearchRow> Rows { get => rows; set { rows = value; InvalidateVisual(); } }
    public ResearchRow? Selected { get => selected; set { selected = value; InvalidateVisual(); } }

    public TreeLines()
    {
        IsHitTestVisible = false;
        Loaded += (_, _) => { Row.AnyChanged -= InvalidateVisual; Row.AnyChanged += InvalidateVisual; InvalidateVisual(); };
        Unloaded += (_, _) => Row.AnyChanged -= InvalidateVisual;
    }

    protected override void OnRender(DrawingContext dc)
    {
        // Lines of the chosen project last, on top of the others.
        foreach (var link in ResearchMap.Links(rows, ActualWidth).OrderBy(l => l.From == selected || l.To == selected))
        {
            var style = ResearchMap.StyleOf(link, selected);
            var brush = Ui.Brush(Ui.Parse(style.Colour).Alpha(style.Opacity));
            var pen = new Pen(brush, style.Width) { LineJoin = PenLineJoin.Round, DashCap = PenLineCap.Flat };
            if (style.Dashed) pen.DashStyle = new DashStyle([3, 2], 0);
            var g = new StreamGeometry();
            using (var x = g.Open())
            {
                x.BeginFigure(new Point(link.Corners[0].X, link.Corners[0].Y), false, false);
                foreach (var (px, py) in link.Corners.Skip(1)) x.LineTo(new Point(px, py), true, true);
            }
            g.Freeze();
            dc.DrawGeometry(null, pen, g);
            var (ex, ey) = link.Corners[^1];
            dc.DrawEllipse(brush, null, new Point(ex, ey), 3.5, 3.5);
        }
    }
}
