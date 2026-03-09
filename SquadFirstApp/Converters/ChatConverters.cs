using System.Globalization;
using SquadFirstApp.Models;

namespace SquadFirstApp.Converters;

/// <summary>
/// Aligns user messages to the right and assistant/system messages to the left.
/// </summary>
public class RoleToAlignmentConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is MessageRole role && role == MessageRole.User)
            return LayoutOptions.End;
        return LayoutOptions.Start;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

/// <summary>
/// Returns the bubble background color: Primary for user, Gray200/Gray600 for assistant (theme-aware).
/// </summary>
public class RoleToColorConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is MessageRole role && role == MessageRole.User)
            return Color.FromArgb("#512BD4"); // Primary

        bool isDark = Application.Current?.RequestedTheme == AppTheme.Dark;
        return isDark ? Color.FromArgb("#404040") : Color.FromArgb("#C8C8C8"); // Gray600 : Gray200
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

/// <summary>
/// Returns white text for user bubbles, dark/light for assistant depending on theme.
/// </summary>
public class RoleToTextColorConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is MessageRole role && role == MessageRole.User)
            return Colors.White;

        bool isDark = Application.Current?.RequestedTheme == AppTheme.Dark;
        return isDark ? Colors.White : Color.FromArgb("#212121"); // Gray900
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotImplementedException();
}

/// <summary>
/// Returns the display name for the message sender ("Vous" for user, "Assistant" otherwise).
/// </summary>
public class RoleToSenderNameConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is MessageRole role && role == MessageRole.User)
            return "Vous";
        return "Assistant";
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotImplementedException();
}
