using System.Globalization;
using System.Text.RegularExpressions;

namespace OpdSimulator.App.Services;

internal static class MinuteDisplay
{
    // Keep positive sub-minute delays distinct from a genuinely empty queue.
    internal static string Precise(double value, string format = "0.###", IFormatProvider? provider = null) =>
        value.ToString(value is > 0 and < 0.001 ? "G3" : format, provider ?? CultureInfo.CurrentCulture);

    internal static string Round(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out double value)
            ? value.ToString("F0") : text;

    // Keep rates, probabilities and intermediate formula inputs at their original precision.
    internal static string Calculation(string text) => Regex.Replace(text,
        @"\d+[.,]\d+(?= (?:/ \d+[.,]\d+ )*min\b)", m => Round(m.Value));

    /// <summary>
    /// Formats a minute count using the smallest duration format that fits:
    /// HH:MM:SS below one day, DD:HH:MM:SS below 30 days, and
    /// MM:DD:HH:MM:SS from 30 days onward (30-day display months).
    /// </summary>
    internal static string HoursMinutesSeconds(double minutes)
    {
        long totalSeconds = (long)Math.Round(Math.Max(0, minutes) * 60, MidpointRounding.AwayFromZero);
        long days = totalSeconds / 86400;
        long hours = totalSeconds % 86400 / 3600;
        long mins = totalSeconds % 3600 / 60;
        long secs = totalSeconds % 60;

        if (days == 0)
        {
            return $"{hours:00}:{mins:00}:{secs:00}";
        }

        if (days < 30)
        {
            return $"{days:00}:{hours:00}:{mins:00}:{secs:00}";
        }

        long months = days / 30;
        long remainingDays = days % 30;
        return $"{months:00}:{remainingDays:00}:{hours:00}:{mins:00}:{secs:00}";
    }

    /// <summary>Returns the label format matching <see cref="HoursMinutesSeconds"/> for a minute count.</summary>
    internal static string DurationFormat(double minutes)
    {
        long totalSeconds = (long)Math.Round(Math.Max(0, minutes) * 60, MidpointRounding.AwayFromZero);
        long days = totalSeconds / 86400;
        return days == 0 ? "HH:MM:SS"
            : days < 30 ? "DD:HH:MM:SS"
            : "MM:DD:HH:MM:SS";
    }
}
