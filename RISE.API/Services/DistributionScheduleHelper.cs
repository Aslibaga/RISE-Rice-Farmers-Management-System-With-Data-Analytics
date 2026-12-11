namespace RISE.API.Services;

/// <summary>
/// Shared cropping-season date and assistance classification helpers.
/// </summary>
public static class DistributionScheduleHelper
{
    public const int WetStartMonth = 6;   // June
    public const int WetEndMonth = 11;    // November

    public static string GetCroppingSeason(DateOnly date) =>
        date.Month >= WetStartMonth && date.Month <= WetEndMonth ? "Wet" : "Dry";

    public static string GetSeasonKey(DateOnly date)
    {
        var season = GetCroppingSeason(date);
        var year = season == "Dry" && date.Month < WetStartMonth ? date.Year - 1 : date.Year;
        return $"{year}-{season}";
    }

    public static bool MatchesCroppingSeason(DateOnly date, string? season) =>
        string.IsNullOrWhiteSpace(season) ||
        string.Equals(GetCroppingSeason(date), season, StringComparison.OrdinalIgnoreCase);

    public static (DateOnly Start, DateOnly EndExclusive)? GetSeasonDateRange(string? seasonKey)
    {
        if (string.IsNullOrWhiteSpace(seasonKey)) return null;
        var parts = seasonKey.Trim().Split('-', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 || !int.TryParse(parts[0], out var year) || year < 1 || year >= 9999)
            return null;

        if (string.Equals(parts[1], "Wet", StringComparison.OrdinalIgnoreCase))
            return (new DateOnly(year, WetStartMonth, 1), new DateOnly(year, WetEndMonth + 1, 1));
        if (string.Equals(parts[1], "Dry", StringComparison.OrdinalIgnoreCase))
            return (new DateOnly(year, WetEndMonth + 1, 1), new DateOnly(year + 1, WetStartMonth, 1));
        return null;
    }

    public static string ClassifyAssistanceType(string? categoryName, string? supplyName)
    {
        var text = $"{categoryName} {supplyName}";
        if (text.Contains("seed", StringComparison.OrdinalIgnoreCase)) return "Seeds";
        if (text.Contains("fertil", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("urea", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("14-14-14", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("14x14", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("npk", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("ammonium", StringComparison.OrdinalIgnoreCase)) return "Fertilizer";
        return "Other";
    }
}
