using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using WinSlim.Core.Models;

namespace WinSlim.App.Converters;

// Kumpulan converter UI untuk badge status, tingkat risiko, dan level log berbasis palet GitHub Dark
public static class StatusConverters
{
    private static readonly IImmutableSolidColorBrush GreenBrush = new ImmutableSolidColorBrush(Color.Parse("#3fb950"));
    private static readonly IImmutableSolidColorBrush OrangeBrush = new ImmutableSolidColorBrush(Color.Parse("#d29922"));
    private static readonly IImmutableSolidColorBrush YellowBrush = new ImmutableSolidColorBrush(Color.Parse("#e3b341"));
    private static readonly IImmutableSolidColorBrush RedBrush = new ImmutableSolidColorBrush(Color.Parse("#f85149"));
    private static readonly IImmutableSolidColorBrush BlueBrush = new ImmutableSolidColorBrush(Color.Parse("#58a6ff"));
    private static readonly IImmutableSolidColorBrush SecondaryBrush = new ImmutableSolidColorBrush(Color.Parse("#8b949e"));
    private static readonly IImmutableSolidColorBrush MutedBrush = new ImmutableSolidColorBrush(Color.Parse("#7d8590"));

    public static readonly IValueConverter RiskToBrush = new FuncValueConverter<RiskLevel, IBrush>(risk => risk switch
    {
        RiskLevel.Safe => GreenBrush,
        RiskLevel.Moderate => OrangeBrush,
        RiskLevel.Advanced => RedBrush,
        _ => SecondaryBrush
    });

    public static readonly IValueConverter StatusToBrush = new FuncValueConverter<TweakStatus, IBrush>(status => status switch
    {
        TweakStatus.Applied => GreenBrush,
        TweakStatus.Partial => YellowBrush,
        TweakStatus.Default => SecondaryBrush,
        TweakStatus.NotApplicable => MutedBrush,
        _ => MutedBrush
    });

    public static readonly IValueConverter AppxSafetyToBrush = new FuncValueConverter<AppxSafetyClassification, IBrush>(c => c switch
    {
        AppxSafetyClassification.SafeToRemove => GreenBrush,
        AppxSafetyClassification.Optional => BlueBrush,
        AppxSafetyClassification.Protected => RedBrush,
        _ => SecondaryBrush
    });

    public static readonly IValueConverter LogLevelToBrush = new FuncValueConverter<LogLevel, IBrush>(level => level switch
    {
        LogLevel.Success => GreenBrush,
        LogLevel.Warning => YellowBrush,
        LogLevel.Error => RedBrush,
        LogLevel.Info => BlueBrush,
        _ => SecondaryBrush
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
