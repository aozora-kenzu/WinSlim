using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using WinSlim.Core.Models;

namespace WinSlim.App.Converters;

// Kumpulan converter UI untuk badge status, tingkat risiko, dan level log berbasis palet GitHub Dark
public static class StatusConverters
{
    public static readonly IValueConverter RiskToBrush = new FuncValueConverter<RiskLevel, IBrush>(risk => risk switch
    {
        RiskLevel.Safe => new SolidColorBrush(Color.Parse("#3fb950")),
        RiskLevel.Moderate => new SolidColorBrush(Color.Parse("#d29922")),
        RiskLevel.Advanced => new SolidColorBrush(Color.Parse("#f85149")),
        _ => new SolidColorBrush(Color.Parse("#8b949e"))
    });

    public static readonly IValueConverter StatusToBrush = new FuncValueConverter<TweakStatus, IBrush>(status => status switch
    {
        TweakStatus.Applied => new SolidColorBrush(Color.Parse("#3fb950")),
        TweakStatus.Partial => new SolidColorBrush(Color.Parse("#e3b341")),
        TweakStatus.Default => new SolidColorBrush(Color.Parse("#8b949e")),
        _ => new SolidColorBrush(Color.Parse("#7d8590"))
    });

    public static readonly IValueConverter AppxSafetyToBrush = new FuncValueConverter<AppxSafetyClassification, IBrush>(c => c switch
    {
        AppxSafetyClassification.SafeToRemove => new SolidColorBrush(Color.Parse("#3fb950")),
        AppxSafetyClassification.Optional => new SolidColorBrush(Color.Parse("#58a6ff")),
        AppxSafetyClassification.Protected => new SolidColorBrush(Color.Parse("#f85149")),
        _ => new SolidColorBrush(Color.Parse("#8b949e"))
    });

    public static readonly IValueConverter LogLevelToBrush = new FuncValueConverter<LogLevel, IBrush>(level => level switch
    {
        LogLevel.Success => new SolidColorBrush(Color.Parse("#3fb950")),
        LogLevel.Warning => new SolidColorBrush(Color.Parse("#e3b341")),
        LogLevel.Error => new SolidColorBrush(Color.Parse("#f85149")),
        LogLevel.Info => new SolidColorBrush(Color.Parse("#58a6ff")),
        _ => new SolidColorBrush(Color.Parse("#8b949e"))
    });

    public static readonly IValueConverter StringEquals = new StringEqualsConverter();
}

public sealed class StringEqualsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        string.Equals(value?.ToString(), parameter?.ToString(), StringComparison.OrdinalIgnoreCase);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
