using Microsoft.EntityFrameworkCore;
using RISE.API.Data;

namespace RISE.API.Services;

public static class SeasonSettingsHelper
{
    public static string OwnerKey(string key, int ownerId) => $"{key}:{ownerId}";

    public static async Task<string?> GetActiveSeasonAsync(
        RiseDbContext context,
        int ownerId,
        CancellationToken cancellationToken)
    {
        var ownerKey = OwnerKey("ActiveSeason", ownerId);
        var activeSeason = await context.AppSettings.AsNoTracking()
            .Where(setting => setting.Key == ownerKey)
            .Select(setting => setting.Value)
            .FirstOrDefaultAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(activeSeason))
            return activeSeason.Trim();

        var historyKey = OwnerKey("SeasonHistory", ownerId);
        var storedSeasons = await context.AppSettings.AsNoTracking()
            .Where(setting => setting.Key == historyKey)
            .Select(setting => setting.Value)
            .FirstOrDefaultAsync(cancellationToken);
        var latestStoredSeason = LatestSeason(
            (storedSeasons ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        if (!string.IsNullOrWhiteSpace(latestStoredSeason))
            return latestStoredSeason;

        var ownedSeasons = await context.Distributions.AsNoTracking()
            .Where(distribution => distribution.Farmer.OwnerUserId == ownerId)
            .Select(distribution => distribution.SeasonKey)
            .Distinct()
            .ToListAsync(cancellationToken);
        var legacyActiveSeason = await context.AppSettings.AsNoTracking()
            .Where(setting => setting.Key == "ActiveSeason")
            .Select(setting => setting.Value)
            .FirstOrDefaultAsync(cancellationToken);
        var legacySeasonHistory = await context.AppSettings.AsNoTracking()
            .Where(setting => setting.Key == "SeasonHistory")
            .Select(setting => setting.Value)
            .FirstOrDefaultAsync(cancellationToken);
        var resolvedLegacySeason = ResolveLegacyActiveSeason(
            legacyActiveSeason,
            (legacySeasonHistory ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            ownedSeasons);
        if (!string.IsNullOrWhiteSpace(resolvedLegacySeason))
            return resolvedLegacySeason;

        return await context.Distributions.AsNoTracking()
            .Where(distribution => distribution.Farmer.OwnerUserId == ownerId)
            .OrderByDescending(distribution => distribution.DistributionDate)
            .ThenByDescending(distribution => distribution.DistributionId)
            .Select(distribution => distribution.SeasonKey)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public static string? ResolveLegacyActiveSeason(
        string? activeSeason,
        IEnumerable<string> legacyHistory,
        IEnumerable<string> ownedSeasons)
    {
        var active = activeSeason?.Trim();
        if (string.IsNullOrWhiteSpace(active) ||
            !DistributionScheduleHelper.GetSeasonDateRange(active).HasValue)
            return null;

        var history = legacyHistory.ToHashSet(StringComparer.Ordinal);
        if (!history.Contains(active) ||
            !ownedSeasons.Any(season => history.Contains(season.Trim())))
            return null;

        return active;
    }

    private static string? LatestSeason(IEnumerable<string> seasons) =>
        seasons.Where(season => !string.IsNullOrWhiteSpace(season))
            .Distinct()
            .OrderBy(season => DistributionScheduleHelper.GetSeasonDateRange(season)?.Start ?? DateOnly.MinValue)
            .ThenBy(season => season, StringComparer.Ordinal)
            .LastOrDefault();
}
