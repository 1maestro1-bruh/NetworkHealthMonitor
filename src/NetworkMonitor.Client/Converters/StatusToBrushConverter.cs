using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using NetworkMonitor.Core.Enums;

namespace NetworkMonitor.Client.Converters;

public class StatusToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush OnlineBrush = new((Color)ColorConverter.ConvertFromString("#10B981"));
    private static readonly SolidColorBrush WarningBrush = new((Color)ColorConverter.ConvertFromString("#F59E0B"));
    private static readonly SolidColorBrush OfflineBrush = new((Color)ColorConverter.ConvertFromString("#EF4444"));
    private static readonly SolidColorBrush DefaultBrush = new((Color)ColorConverter.ConvertFromString("#94A3B8"));

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is ServiceStatus status)
        {
            return status switch
            {
                ServiceStatus.Online => OnlineBrush,
                ServiceStatus.Warning => WarningBrush,
                ServiceStatus.Offline => OfflineBrush,
                _ => DefaultBrush
            };
        }

        if (value is string str)
        {
            if (str.Contains("Offline", StringComparison.OrdinalIgnoreCase)) return OfflineBrush;
            if (str.Contains("Latency", StringComparison.OrdinalIgnoreCase) || str.Contains("Warning", StringComparison.OrdinalIgnoreCase)) return WarningBrush;
            return OnlineBrush;
        }

        return DefaultBrush;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

public class StatusToTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is ServiceStatus status)
        {
            return status switch
            {
                ServiceStatus.Online => "● ONLINE",
                ServiceStatus.Warning => "▲ WARNING",
                ServiceStatus.Offline => "✖ OFFLINE",
                _ => "UNKNOWN"
            };
        }
        return "UNKNOWN";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotImplementedException();
}