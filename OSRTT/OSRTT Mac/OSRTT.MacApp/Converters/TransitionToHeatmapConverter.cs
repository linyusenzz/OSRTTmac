using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace OSRTT.MacApp.Converters;

public sealed class TransitionToHeatmapConverter : IValueConverter
{
    private static readonly Color GoodColor = Color.Parse("#2ECC71");    // Green - fast response
    private static readonly Color MediumColor = Color.Parse("#F39C12");  // Orange - medium response
    private static readonly Color BadColor = Color.Parse("#E74C3C");     // Red - slow response

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is double responseTime)
        {
            // Map response time to a color gradient
            // Good: < 5ms, Medium: 5-15ms, Bad: > 15ms
            double normalized = Math.Clamp(responseTime / 30.0, 0, 1);

            Color color;
            if (normalized < 0.5)
            {
                // Interpolate between Good and Medium
                double t = normalized * 2;
                color = InterpolateColor(GoodColor, MediumColor, t);
            }
            else
            {
                // Interpolate between Medium and Bad
                double t = (normalized - 0.5) * 2;
                color = InterpolateColor(MediumColor, BadColor, t);
            }

            return new SolidColorBrush(color);
        }

        return new SolidColorBrush(Colors.Gray);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }

    private static Color InterpolateColor(Color from, Color to, double t)
    {
        byte r = (byte)(from.R + (to.R - from.R) * t);
        byte g = (byte)(from.G + (to.G - from.G) * t);
        byte b = (byte)(from.B + (to.B - from.B) * t);
        return Color.FromRgb(r, g, b);
    }
}
