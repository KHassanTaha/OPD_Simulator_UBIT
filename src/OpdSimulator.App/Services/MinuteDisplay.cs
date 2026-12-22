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
}
