using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace BankHub.Client.Controls;

/// <summary>Вид графика: столбцы, линии или кольцевая диаграмма.</summary>
public enum ChartKind
{
    Bar,
    Line,
    Pie
}

/// <summary>Точка графика: подпись, значение и текст подсказки.</summary>
public sealed class ChartPoint
{
    public string Label { get; init; } = string.Empty;

    public double Value { get; init; }

    /// <summary>Текст подсказки при наведении; пусто — подсказка формируется автоматически.</summary>
    public string Tooltip { get; init; } = string.Empty;

    /// <summary>Цвет точки; null — цвет серии или палитры.</summary>
    public Brush? Color { get; init; }
}

/// <summary>Серия графика: название, цвет и точки. У столбцов и линий серий может быть несколько.</summary>
public sealed class ChartSeries
{
    public string Name { get; init; } = string.Empty;

    public Brush Color { get; init; } = ChartPalette.Brush(0);

    public IReadOnlyList<ChartPoint> Points { get; init; } = Array.Empty<ChartPoint>();
}

/// <summary>Палитра графиков: цвета подобраны под светлую тему приложения.</summary>
public static class ChartPalette
{
    private static readonly Color[] Colors =
    [
        Color.FromRgb(0x2F, 0x6F, 0xED),
        Color.FromRgb(0x22, 0xA0, 0x6B),
        Color.FromRgb(0xF5, 0x9E, 0x0B),
        Color.FromRgb(0xE5, 0x48, 0x4D),
        Color.FromRgb(0x7C, 0x5C, 0xFC),
        Color.FromRgb(0x14, 0xB8, 0xA6),
        Color.FromRgb(0x64, 0x74, 0x8B),
        Color.FromRgb(0xEC, 0x48, 0x99)
    ];

    /// <summary>Цвет по номеру; цвета заморожены и безопасны для повторного использования.</summary>
    public static Brush Brush(int index)
    {
        var brush = new SolidColorBrush(Colors[Math.Abs(index) % Colors.Length]);
        brush.Freeze();
        return brush;
    }

    /// <summary>Цвет доходов.</summary>
    public static Brush Income { get; } = Brush(1);

    /// <summary>Цвет расходов.</summary>
    public static Brush Expense { get; } = Brush(3);
}

/// <summary>
/// График на чистом WPF без внешних библиотек: столбцы, линии и кольцевая диаграмма.
/// Рисуется в <see cref="OnRender"/> по коллекции серий; при смене свойств перерисовывается.
/// </summary>
public sealed class ChartControl : FrameworkElement
{
    private static readonly Typeface Font = new("Segoe UI");
    private static readonly Brush AxisBrush = Solid(Color.FromRgb(0x9A, 0xA3, 0xAF));
    private static readonly Brush GridBrush = Solid(Color.FromRgb(0xE5, 0xE7, 0xEB));
    private static readonly Brush LabelBrush = Solid(Color.FromRgb(0x4B, 0x55, 0x63));

    private readonly List<HitRegion> _hitRegions = [];
    private string? _tooltip;
    private PieLayout? _pie;

    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(
        nameof(Kind), typeof(ChartKind), typeof(ChartControl),
        new FrameworkPropertyMetadata(ChartKind.Bar, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SeriesProperty = DependencyProperty.Register(
        nameof(Series), typeof(IEnumerable), typeof(ChartControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ValueFormatProperty = DependencyProperty.Register(
        nameof(ValueFormat), typeof(string), typeof(ChartControl),
        new FrameworkPropertyMetadata("N0", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowValuesProperty = DependencyProperty.Register(
        nameof(ShowValues), typeof(bool), typeof(ChartControl),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty EmptyTextProperty = DependencyProperty.Register(
        nameof(EmptyText), typeof(string), typeof(ChartControl),
        new FrameworkPropertyMetadata("Нет данных за выбранный период", FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Создаёт график.</summary>
    public ChartControl()
    {
        ClipToBounds = true;
    }

    /// <summary>Вид графика.</summary>
    public ChartKind Kind
    {
        get => (ChartKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    /// <summary>Серии данных; у кольцевой диаграммы используется первая.</summary>
    public IEnumerable? Series
    {
        get => (IEnumerable?)GetValue(SeriesProperty);
        set => SetValue(SeriesProperty, value);
    }

    /// <summary>Формат чисел на осях и в подсказках (например, «N0» или «N2»).</summary>
    public string ValueFormat
    {
        get => (string)GetValue(ValueFormatProperty);
        set => SetValue(ValueFormatProperty, value);
    }

    /// <summary>Показывать значения над столбцами (только при одной серии).</summary>
    public bool ShowValues
    {
        get => (bool)GetValue(ShowValuesProperty);
        set => SetValue(ShowValuesProperty, value);
    }

    /// <summary>Текст, когда данных нет.</summary>
    public string EmptyText
    {
        get => (string)GetValue(EmptyTextProperty);
        set => SetValue(EmptyTextProperty, value);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 480 : availableSize.Width;
        var height = double.IsInfinity(availableSize.Height) ? 260 : availableSize.Height;
        return new Size(Math.Max(120, width), Math.Max(120, height));
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        return finalSize;
    }

    // Элемент без фона не попадает под курсор: подсказки должны работать на всей области графика
    /// <inheritdoc />
    protected override HitTestResult? HitTestCore(PointHitTestParameters hitTestParameters)
    {
        return new PointHitTestResult(this, hitTestParameters.HitPoint);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext dc)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        _hitRegions.Clear();
        _pie = null;
        if (width < 60 || height < 60)
        {
            return;
        }

        var series = (Series as IEnumerable)?.Cast<ChartSeries>().Where(s => s is not null).ToList()
                     ?? new List<ChartSeries>();
        if (series.Count == 0 || series.All(s => s.Points.Count == 0))
        {
            DrawText(dc, EmptyText, width / 2, height / 2 - 8, 13, LabelBrush, center: true);
            return;
        }

        if (Kind == ChartKind.Pie)
        {
            DrawPie(dc, series[0], width, height);
        }
        else
        {
            DrawCartesian(dc, series, width, height);
        }
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var position = e.GetPosition(this);
        SetTooltip(FindTooltip(position));
    }

    /// <inheritdoc />
    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        SetTooltip(null);
    }

    private void SetTooltip(string? text)
    {
        if (string.Equals(text, _tooltip, StringComparison.Ordinal))
        {
            return;
        }

        _tooltip = text;
        ToolTip = string.IsNullOrEmpty(text) ? null : text;
    }

    private string? FindTooltip(Point position)
    {
        if (_pie is { } pie)
        {
            return pie.Hit(position);
        }

        foreach (var region in _hitRegions)
        {
            if (region.Rect.Contains(position))
            {
                return region.Tooltip;
            }
        }

        return null;
    }

    // Столбцы и линии: общая система координат с сеткой и подписями осей
    private void DrawCartesian(DrawingContext dc, List<ChartSeries> series, double width, double height)
    {
        var legendHeight = series.Count > 1 ? 22 : 0;
        const double left = 58;
        const double right = 12;
        const double top = 10;
        const double bottom = 30;
        var plot = new Rect(left, top + legendHeight, Math.Max(10, width - left - right), Math.Max(10, height - top - bottom - legendHeight));

        var count = series.Max(s => s.Points.Count);
        var max = series.SelectMany(s => s.Points).Select(p => p.Value).DefaultIfEmpty(0).Max();
        if (max <= 0)
        {
            max = 1;
        }

        var (niceMax, step) = NiceScale(max);

        var gridPen = new Pen(GridBrush, 1);
        for (var value = 0.0; value <= niceMax + step / 2; value += step)
        {
            var y = plot.Bottom - plot.Height * value / niceMax;
            dc.DrawLine(gridPen, new Point(plot.Left, y), new Point(plot.Right, y));
            DrawText(dc, FormatValue(value), plot.Left - 6, y - 7, 10.5, LabelBrush, alignRight: true);
        }

        dc.DrawLine(new Pen(AxisBrush, 1), new Point(plot.Left, plot.Bottom), new Point(plot.Right, plot.Bottom));

        if (Kind == ChartKind.Bar)
        {
            DrawBars(dc, series, plot, count, niceMax);
        }
        else
        {
            DrawLines(dc, series, plot, count, niceMax);
        }

        // Подписи оси X: при большом числе точек показывается каждая n-я, чтобы они не слипались
        var slot = Kind == ChartKind.Bar ? plot.Width / count : count > 1 ? plot.Width / (count - 1) : 0;
        var skip = Math.Max(1, (int)Math.Ceiling(count / Math.Max(1, plot.Width / 72)));
        for (var i = 0; i < count; i += skip)
        {
            var label = series.FirstOrDefault(s => i < s.Points.Count)?.Points[i].Label ?? string.Empty;
            var x = Kind == ChartKind.Bar ? plot.Left + slot * (i + 0.5) : count > 1 ? plot.Left + slot * i : plot.Left + plot.Width / 2;
            DrawText(dc, label, x, plot.Bottom + 7, 10.5, LabelBrush, center: true);
        }

        if (series.Count > 1)
        {
            DrawSeriesLegend(dc, series, left, 8);
        }
    }

    private void DrawBars(DrawingContext dc, List<ChartSeries> series, Rect plot, int count, double niceMax)
    {
        var groupWidth = plot.Width / count;
        var barWidth = Math.Max(2, Math.Min(38, groupWidth * 0.7 / series.Count));

        for (var i = 0; i < count; i++)
        {
            var groupLeft = plot.Left + groupWidth * i + (groupWidth - barWidth * series.Count) / 2;
            for (var s = 0; s < series.Count; s++)
            {
                var point = i < series[s].Points.Count ? series[s].Points[i] : null;
                var value = point?.Value ?? 0;
                var barHeight = plot.Height * Math.Min(Math.Max(value, 0), niceMax) / niceMax;
                var rect = new Rect(groupLeft + barWidth * s, plot.Bottom - barHeight, barWidth, barHeight);
                dc.DrawRectangle(point?.Color ?? series[s].Color, null, rect);
                _hitRegions.Add(new HitRegion(rect, TooltipFor(series, i)));

                if (ShowValues && series.Count == 1 && count <= 14 && value > 0)
                {
                    DrawText(dc, FormatValue(value), rect.Left + rect.Width / 2, rect.Top - 15, 10, LabelBrush, center: true);
                }
            }
        }
    }

    private void DrawLines(DrawingContext dc, List<ChartSeries> series, Rect plot, int count, double niceMax)
    {
        var slot = count > 1 ? plot.Width / (count - 1) : 0;

        foreach (var item in series)
        {
            var points = new List<Point>(item.Points.Count);
            for (var i = 0; i < item.Points.Count; i++)
            {
                var value = Math.Min(Math.Max(item.Points[i].Value, 0), niceMax);
                var x = count > 1 ? plot.Left + slot * i : plot.Left + plot.Width / 2;
                points.Add(new Point(x, plot.Bottom - plot.Height * value / niceMax));
            }

            if (points.Count == 0)
            {
                continue;
            }

            // Полупрозрачная заливка под линией делает динамику нагляднее
            var area = new StreamGeometry();
            using (var ctx = area.Open())
            {
                ctx.BeginFigure(new Point(points[0].X, plot.Bottom), true, false);
                foreach (var point in points)
                {
                    ctx.LineTo(point, true, false);
                }

                ctx.LineTo(new Point(points[^1].X, plot.Bottom), true, false);
                ctx.Close();
            }

            area.Freeze();
            var fill = item.Color.Clone();
            fill.Opacity = 0.16;
            fill.Freeze();
            dc.DrawGeometry(fill, null, area);

            var line = new StreamGeometry();
            using (var ctx = line.Open())
            {
                ctx.BeginFigure(points[0], false, false);
                for (var i = 1; i < points.Count; i++)
                {
                    ctx.LineTo(points[i], true, false);
                }
            }

            line.Freeze();
            dc.DrawGeometry(null, new Pen(item.Color, 2), line);

            if (points.Count <= 90)
            {
                foreach (var point in points)
                {
                    dc.DrawEllipse(item.Color, null, point, 2.5, 2.5);
                }
            }
        }

        // Подсказка линии: вертикальная полоса вокруг точки, текст собирает значения всех серий
        for (var i = 0; i < count; i++)
        {
            var x = count > 1 ? plot.Left + slot * i : plot.Left + plot.Width / 2;
            var half = count > 1 ? slot / 2 : plot.Width / 2;
            var left = Math.Max(plot.Left, x - half);
            var right = Math.Min(plot.Right, x + half);
            _hitRegions.Add(new HitRegion(new Rect(left, plot.Top, Math.Max(1, right - left), plot.Height), TooltipFor(series, i)));
        }
    }

    // Масштаб текста берётся из DPI окна: без него подписи рисуются нечётко при масштабировании экрана
    private double PixelsPerDip => VisualTreeHelper.GetDpi(this).PixelsPerDip;

    private void DrawSeriesLegend(DrawingContext dc, List<ChartSeries> series, double x, double y)
    {
        foreach (var item in series)
        {
            dc.DrawRectangle(item.Color, null, new Rect(x, y + 4, 10, 10));
            var text = new FormattedText(item.Name, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Font, 11,
                LabelBrush, PixelsPerDip);
            dc.DrawText(text, new Point(x + 15, y));
            x += 15 + text.Width + 18;
        }
    }

    // Кольцевая диаграмма: секторы по первой серии, справа — легенда с суммами и долями
    private void DrawPie(DrawingContext dc, ChartSeries series, double width, double height)
    {
        var points = series.Points.Where(p => p.Value > 0).ToList();
        if (points.Count == 0)
        {
            DrawText(dc, EmptyText, width / 2, height / 2 - 8, 13, LabelBrush, center: true);
            return;
        }

        var total = points.Sum(p => p.Value);
        var legendWidth = Math.Min(230, width * 0.45);
        var radius = Math.Max(20, Math.Min(width - legendWidth - 24, height - 24) / 2);
        var inner = radius * 0.55;
        var center = new Point(radius + 12, height / 2);
        var layout = new PieLayout(center, radius, inner);
        var startAngle = -90.0;

        for (var i = 0; i < points.Count; i++)
        {
            var sweep = 360.0 * points[i].Value / total;
            var color = points[i].Color ?? ChartPalette.Brush(i);
            var share = points[i].Value / total * 100;
            var tooltip = string.IsNullOrEmpty(points[i].Tooltip)
                ? $"{points[i].Label}: {FormatValue(points[i].Value)} ({share:0.#}%)"
                : points[i].Tooltip;

            dc.DrawGeometry(color, new Pen(Brushes.White, 1), BuildSlice(center, radius, inner, startAngle, sweep));
            layout.Add(startAngle, sweep, tooltip);
            startAngle += sweep;
        }

        _pie = layout;

        var legendX = center.X + radius + 16;
        var legendY = Math.Max(6, center.Y - points.Count * 10);
        var maxChars = Math.Max(8, (int)((width - legendX - 16) / 6.6));
        for (var i = 0; i < points.Count; i++)
        {
            var y = legendY + i * 20;
            dc.DrawRectangle(points[i].Color ?? ChartPalette.Brush(i), null, new Rect(legendX, y + 4, 10, 10));
            var share = points[i].Value / total * 100;
            var text = $"{points[i].Label} — {FormatValue(points[i].Value)} ({share:0.#}%)";
            DrawText(dc, Truncate(text, maxChars), legendX + 16, y, 11, LabelBrush);
        }
    }

    // Сектор кольца; круг из одного сектора рисуется двумя полудугами, иначе дуга вырождается
    private static StreamGeometry BuildSlice(Point center, double radius, double inner, double startAngle, double sweep)
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            if (sweep >= 359.99)
            {
                ctx.BeginFigure(OnCircle(center, radius, startAngle), true, true);
                ctx.ArcTo(OnCircle(center, radius, startAngle + 180), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
                ctx.ArcTo(OnCircle(center, radius, startAngle + 360), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
                ctx.LineTo(OnCircle(center, inner, startAngle + 360), true, false);
                ctx.ArcTo(OnCircle(center, inner, startAngle + 180), new Size(inner, inner), 0, false, SweepDirection.Counterclockwise, true, false);
                ctx.ArcTo(OnCircle(center, inner, startAngle), new Size(inner, inner), 0, false, SweepDirection.Counterclockwise, true, false);
                ctx.Close();
            }
            else
            {
                var endAngle = startAngle + sweep;
                ctx.BeginFigure(OnCircle(center, radius, startAngle), true, true);
                ctx.ArcTo(OnCircle(center, radius, endAngle), new Size(radius, radius), 0, sweep > 180, SweepDirection.Clockwise, true, false);
                ctx.LineTo(OnCircle(center, inner, endAngle), true, false);
                ctx.ArcTo(OnCircle(center, inner, startAngle), new Size(inner, inner), 0, sweep > 180, SweepDirection.Counterclockwise, true, false);
                ctx.Close();
            }
        }

        geometry.Freeze();
        return geometry;
    }

    private string TooltipFor(List<ChartSeries> series, int index)
    {
        var parts = new List<string>();
        foreach (var item in series)
        {
            if (index >= item.Points.Count)
            {
                continue;
            }

            var point = item.Points[index];
            parts.Add(string.IsNullOrEmpty(point.Tooltip)
                ? $"{point.Label}: {FormatValue(point.Value)}"
                : point.Tooltip);
        }

        return string.Join(Environment.NewLine, parts);
    }

    private string FormatValue(double value)
    {
        return value.ToString(ValueFormat, CultureInfo.CurrentCulture);
    }

    // «Круглые» максимум и шаг сетки: 1, 2, 2.5 или 5, умноженные на степень десятки
    private static (double Max, double Step) NiceScale(double max)
    {
        var rawStep = max / 4.0;
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(rawStep)));
        var residual = rawStep / magnitude;
        var nice = residual <= 1 ? 1 : residual <= 2 ? 2 : residual <= 2.5 ? 2.5 : residual <= 5 ? 5 : 10;
        var step = nice * magnitude;
        return (Math.Ceiling(max / step) * step, step);
    }

    private static Point OnCircle(Point center, double radius, double angleDegrees)
    {
        var angle = angleDegrees * Math.PI / 180.0;
        return new Point(center.X + radius * Math.Cos(angle), center.Y + radius * Math.Sin(angle));
    }

    private void DrawText(DrawingContext dc, string text, double x, double y, double size, Brush brush,
        bool alignRight = false, bool center = false)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        var formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Font, size, brush,
            PixelsPerDip);
        if (alignRight)
        {
            x -= formatted.Width;
        }
        else if (center)
        {
            x -= formatted.Width / 2;
        }

        dc.DrawText(formatted, new Point(x, y));
    }

    private static string Truncate(string text, int maxLength)
    {
        return text.Length <= maxLength ? text : text[..Math.Max(1, maxLength - 1)] + "…";
    }

    private static Brush Solid(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private readonly record struct HitRegion(Rect Rect, string Tooltip);

    // Геометрия кольцевой диаграммы для подсказок: сектор ищется по углу и расстоянию до центра
    private sealed class PieLayout(Point center, double radius, double inner)
    {
        private readonly List<(double Start, double Sweep, string Tooltip)> _slices = [];

        public void Add(double start, double sweep, string tooltip)
        {
            _slices.Add((start, sweep, tooltip));
        }

        public string? Hit(Point position)
        {
            var dx = position.X - center.X;
            var dy = position.Y - center.Y;
            var distance = Math.Sqrt(dx * dx + dy * dy);
            if (distance < inner || distance > radius)
            {
                return null;
            }

            var angle = Math.Atan2(dy, dx) * 180.0 / Math.PI;
            if (_slices.Count == 0)
            {
                return null;
            }

            var relative = (angle - _slices[0].Start + 720.0) % 360.0;
            foreach (var (start, sweep, tooltip) in _slices)
            {
                var from = (start - _slices[0].Start + 720.0) % 360.0;
                if (relative >= from && relative < from + sweep)
                {
                    return tooltip;
                }
            }

            return null;
        }
    }
}
