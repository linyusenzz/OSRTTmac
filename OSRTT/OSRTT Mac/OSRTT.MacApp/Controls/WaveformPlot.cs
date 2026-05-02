using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace OSRTT.MacApp.Controls;

public sealed class WaveformPlot : Control
{
    public static readonly StyledProperty<IReadOnlyList<Point>> PointsProperty =
        AvaloniaProperty.Register<WaveformPlot, IReadOnlyList<Point>>(nameof(Points), Array.Empty<Point>());

    private static readonly SolidColorBrush BgBrush = new(Color.Parse("#111827"));
    private static readonly SolidColorBrush PlotBgBrush = new(Color.Parse("#0D1117"));
    private static readonly SolidColorBrush AxisBrush = new(Color.Parse("#374151"));
    private static readonly SolidColorBrush GridBrush = new(Color.Parse("#1F2937"));
    private static readonly SolidColorBrush LabelBrush = new(Color.Parse("#6B7280"));
    private static readonly SolidColorBrush LineBrush = new(Color.Parse("#38BDF8"));
    private static readonly SolidColorBrush NoDataBrush = new(Color.Parse("#374151"));
    private static readonly Pen AxisPen = new(AxisBrush, 1);
    private static readonly Pen GridPen = new(GridBrush, 1);
    private static readonly Pen LinePen = new(LineBrush, 1.5);

    public IReadOnlyList<Point> Points
    {
        get => GetValue(PointsProperty);
        set => SetValue(PointsProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var w = double.IsInfinity(availableSize.Width) ? 400 : availableSize.Width;
        var h = double.IsInfinity(availableSize.Height) ? 160 : Math.Max(120, availableSize.Height * 0.4);
        return new Size(w, h);
    }

    private static FormattedText MakeText(string text, double size, IBrush brush) =>
        new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            Typeface.Default,
            size,
            brush);

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var w = Bounds.Width;
        var h = Bounds.Height;

        const double plotLeft = 8.0;
        const double plotTop = 4.0;
        const double plotBottom = 20.0;
        var plotRight = w - 4;
        var plotW = plotRight - plotLeft;
        var plotH = h - plotTop - plotBottom;

        context.FillRectangle(BgBrush, new Rect(0, 0, w, h));
        context.FillRectangle(PlotBgBrush, new Rect(plotLeft, plotTop, plotW, plotH));
        context.DrawLine(AxisPen, new Point(plotLeft, plotTop + plotH), new Point(plotRight, plotTop + plotH));

        for (var i = 1; i <= 3; i++)
        {
            var y = plotTop + plotH * i / 4.0;
            context.DrawLine(GridPen, new Point(plotLeft, y), new Point(plotRight, y));
        }

        var xLabel = MakeText("← samples →", 10, LabelBrush);
        context.DrawText(xLabel, new Point(plotLeft + plotW / 2 - 30, h - 14));

        if (Points is null || Points.Count < 2)
        {
            var noData = MakeText("No waveform data", 12, NoDataBrush);
            context.DrawText(noData, new Point(plotLeft + plotW / 2 - 56, plotTop + plotH / 2 - 8));
            return;
        }

        var maxX = Points.Max(p => p.X);
        var maxY = Points.Max(p => p.Y);
        if (maxX <= 0 || maxY <= 0) return;

        for (var i = 1; i < Points.Count; i++)
        {
            var x0 = plotLeft + Points[i - 1].X / maxX * plotW;
            var y0 = plotTop + Points[i - 1].Y / maxY * plotH;
            var x1 = plotLeft + Points[i].X / maxX * plotW;
            var y1 = plotTop + Points[i].Y / maxY * plotH;
            context.DrawLine(LinePen, new Point(x0, y0), new Point(x1, y1));
        }
    }
}
