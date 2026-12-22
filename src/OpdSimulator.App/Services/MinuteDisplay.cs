using System.Globalization;
using System.Text.RegularExpressions;

namespace OpdSimulator.App.Services;

internal static class MinuteDisplay
{
    internal static string Round(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out double value)
            ? value.ToString("F0") : text;

    // Keep rates, probabilities and intermediate formula inputs at their original precision.
    internal static string Calculation(string text) => Regex.Replace(text,
        @"\d+[.,]\d+(?= (?:/ \d+[.,]\d+ )*min\b)", m => Round(m.Value));

    /// <summary>Formats a minute count as HH:MM:SS (hours are not wrapped at 24).</summary>
    internal static string HoursMinutesSeconds(double minutes)
    {
        long totalSeconds = (long)Math.Round(Math.Max(0, minutes) * 60, MidpointRounding.AwayFromZero);
        long hours = totalSeconds / 3600;
        long mins = totalSeconds % 3600 / 60;
        long secs = totalSeconds % 60;
        return $"{hours:00}:{mins:00}:{secs:00}";
    }
}
