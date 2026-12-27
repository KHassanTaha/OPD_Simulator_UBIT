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

    internal static string OperatingMinutes(double minutes) =>
        Math.Round(minutes, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);
}
