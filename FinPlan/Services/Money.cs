using System.Globalization;

namespace FinPlan.Services;

/// <summary>
/// Culture-stable money formatting/parsing (UI shows USD-style, invariant internally).
/// The single source of "$" rendering in the app: every component calls
/// <see cref="Fmt"/> or <see cref="Fmt0"/> instead of formatting doubles itself,
/// so decimal separators and digit grouping never depend on the device locale.
/// </summary>
public static class Money
{
    /// <summary>Format with two decimals, e.g. <c>$1,234.56</c>; negative values get a leading "-".</summary>
    public static string Fmt(double v)
    {
        // Sign handled explicitly (not by the format string) so the "$" always
        // sits between the sign and the magnitude: "-$12.50", never "$-12.50".
        string sign = v < 0 ? "-" : "";
        return sign + "$" + Math.Abs(v).ToString("0.00", CultureInfo.InvariantCulture);
    }

    /// <summary>Format with no decimals, e.g. <c>$1,235</c>; for large KPI numbers.</summary>
    public static string Fmt0(double v)
    {
        string sign = v < 0 ? "-" : "";
        return sign + "$" + Math.Abs(v).ToString("0", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Parse user input into a double: trims whitespace, strips "$" and grouping
    /// commas, and parses with the invariant culture. Returns null when the
    /// text is empty or not a number — callers treat null as "not entered"
    /// (typically defaulting to 0 or showing a validation error).
    /// </summary>
    public static double? Parse(string? s)
        => double.TryParse((s ?? "").Trim().Replace("$", "").Replace(",", ""),
            NumberStyles.Float, CultureInfo.InvariantCulture, out double r) ? r : (double?)null;
}
