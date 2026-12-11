using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RISE.API.Data;
using RISE.API.Dtos;
using RISE.API.Services;

namespace RISE.API.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Policy = "AnyAuthenticated")]
public sealed class ReportsController : ControllerBase
{
    private int OwnerId => OwnerScope.UserId(User);

    private readonly RiseDbContext _context;

    public ReportsController(RiseDbContext context)
    {
        _context = context;
    }

    [HttpGet("dashboard")]
    public async Task<ActionResult<object>> GetDashboard(
        [FromQuery] string? season,
        CancellationToken cancellationToken)
    {
        var totalFarmers = await _context.Farmers.CountAsync(f => f.IsActive && f.OwnerUserId == OwnerId, cancellationToken);
        var selectedSeason = season?.Trim();
        if (string.IsNullOrWhiteSpace(selectedSeason))
            selectedSeason = await SeasonSettingsHelper.GetActiveSeasonAsync(_context, OwnerId, cancellationToken);

        if (!string.IsNullOrWhiteSpace(selectedSeason))
        {
            if (!DistributionScheduleHelper.GetSeasonDateRange(selectedSeason).HasValue)
                return BadRequest("Season must use the YYYY-Wet or YYYY-Dry format.");
        }

        var completedDistributions = _context.Distributions.AsNoTracking()
            .Where(d => d.Status == "Distributed" &&
                d.Farmer.OwnerUserId == OwnerId && d.Items.Any());
        var distributedItems = _context.DistributionItems.AsNoTracking()
            .Where(i => i.Distribution.Status == "Distributed" &&
                i.Distribution.Farmer.OwnerUserId == OwnerId);
        var utilization = _context.UtilizationMonitorings.AsNoTracking()
            .Where(u => u.DistributionItem.Distribution.Status == "Distributed" &&
                u.DistributionItem.Distribution.Farmer.OwnerUserId == OwnerId);
        if (!string.IsNullOrWhiteSpace(selectedSeason))
        {
            completedDistributions = completedDistributions.Where(d => d.SeasonKey == selectedSeason);
            distributedItems = distributedItems.Where(i => i.Distribution.SeasonKey == selectedSeason);
            utilization = utilization.Where(u => u.DistributionItem.Distribution.SeasonKey == selectedSeason);
        }

        var receivedFarmerIds = completedDistributions
            .Where(d => d.Farmer.IsActive)
            .Select(d => d.FarmerId).Distinct();
        var receivedFarmers = await receivedFarmerIds.CountAsync(cancellationToken);
        var distributed = await distributedItems.SumAsync(i => (decimal?)i.Quantity, cancellationToken) ?? 0;
        var used = await utilization.SumAsync(x => x.QuantityUsed ?? 0m, cancellationToken);
        var stocked = await utilization.SumAsync(x => x.QuantityStillStocked ?? 0m, cancellationToken);
        var disposed = await utilization.SumAsync(x => x.QuantityDisposed ?? 0m, cancellationToken);
        var unreported = await distributedItems
            .SumAsync(i => (decimal?)i.Quantity - (decimal?)(
                i.UtilizationMonitoring == null ? 0m :
                (i.UtilizationMonitoring.QuantityUsed ?? 0m) +
                (i.UtilizationMonitoring.QuantityStillStocked ?? 0m) +
                (i.UtilizationMonitoring.QuantityDisposed ?? 0m)), cancellationToken) ?? 0m;

        var farmersByStatus = new[]
        {
            new { name = "Received", count = receivedFarmers },
            new { name = "Not yet received", count = Math.Max(0, totalFarmers - receivedFarmers) }
        };
        var byType = await distributedItems.GroupBy(i => new
            {
                name = i.Supply.Category.Name,
                unit = i.Supply.UnitOfMeasure
            })
            .Select(g => new { g.Key.name, g.Key.unit, quantity = g.Sum(i => i.Quantity) })
            .OrderByDescending(x => x.quantity).ToListAsync(cancellationToken);
        var byBarangay = await completedDistributions
            .GroupBy(d => d.Farmer.Barangay ?? "Unspecified")
            .Select(g => new { name = g.Key, count = g.Select(x => x.FarmerId).Distinct().Count() })
            .OrderByDescending(x => x.count).ToListAsync(cancellationToken);

        return Ok(new {
            totalFarmers, receivedFarmers, notReceivedFarmers = Math.Max(0, totalFarmers - receivedFarmers),
            totalDistributed = distributed, quantityUsed = used, quantityStillStocked = stocked,
            quantityDisposed = disposed,
            quantityUnreported = Math.Max(0, unreported),
            farmersByStatus, distributionByType = byType, distributionByBarangay = byBarangay,
            utilizationByStatus = new[] {
                new { name = "Used", quantity = used },
                new { name = "Still stocked", quantity = stocked },
                new { name = "Disposed", quantity = disposed },
                new { name = "Unreported", quantity = Math.Max(0, unreported) }
            }
        });
    }

    [HttpGet("summary")]
    public async Task<ActionResult<object>> GetAssistanceSummary(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] string? barangay, [FromQuery] string? assistanceType,
        [FromQuery] string? season,
        CancellationToken ct)
    {
        if (from.HasValue && to.HasValue && from.Value > to.Value)
            return BadRequest("The start date must be on or before the end date.");
        var distributions = _context.Distributions.Where(d => d.Status == "Distributed" && d.Farmer.OwnerUserId == OwnerId);
        if (!string.IsNullOrWhiteSpace(season))
        {
            if (!DistributionScheduleHelper.GetSeasonDateRange(season).HasValue)
                return BadRequest("Season must use the YYYY-Wet or YYYY-Dry format.");
            distributions = distributions.Where(d => d.SeasonKey == season.Trim());
        }
        if (from.HasValue) distributions = distributions.Where(d => d.DistributionDate >= from.Value);
        if (to.HasValue) distributions = distributions.Where(d => d.DistributionDate <= to.Value);
        if (!string.IsNullOrWhiteSpace(barangay))
            distributions = distributions.Where(d => d.Farmer.Barangay != null && d.Farmer.Barangay.Contains(barangay));
        var items = distributions.SelectMany(d => d.Items);
        if (!string.IsNullOrWhiteSpace(assistanceType))
            items = items.Where(i => i.Supply.Name.Contains(assistanceType));
        var records = await items
            .OrderBy(i => i.Distribution.Farmer.FullName)
            .ThenBy(i => i.Supply.Name)
            .ThenBy(i => i.Distribution.DistributionDate)
            .Select(i => new {
            i.DistributionItemId, i.DistributionId, i.Distribution.DistributionDate,
            i.Distribution.CreatedAtUtc,
            Farmer = i.Distribution.Farmer.FullName, Barangay = i.Distribution.Farmer.Barangay,
            Item = i.Supply.Name,
            CategoryName = i.Supply.Category == null ? null : i.Supply.Category.Name,
            Unit = i.Supply.UnitOfMeasure, i.Quantity,
            Used = i.UtilizationMonitoring == null ? (decimal?)null : i.UtilizationMonitoring.QuantityUsed,
            Stocked = i.UtilizationMonitoring == null ? (decimal?)null : i.UtilizationMonitoring.QuantityStillStocked,
            Disposed = i.UtilizationMonitoring == null ? (decimal?)null : i.UtilizationMonitoring.QuantityDisposed
        }).ToListAsync(ct);
        return Ok(records);
    }

    [HttpGet("distributions")]
    public async Task<ActionResult<IReadOnlyList<DistributionReportDto>>> GetDistributionReport(
        [FromQuery] int? year,
        CancellationToken cancellationToken)
    {
        var query = _context.DistributionItems.AsNoTracking()
            .Where(item => item.Distribution.Status == "Distributed");
        if (year.HasValue)
        {
            query = query.Where(item => item.Distribution.DistributionDate.Year == year.Value);
        }

        var reportRows = await query
            .Select(item => new
            {
                Year = item.Distribution.DistributionDate.Year,
                Month = item.Distribution.DistributionDate.Month,
                Category = item.Supply.Category.Name,
                item.DistributionId,
                item.Distribution.FarmerId,
                item.Quantity
            })
            .GroupBy(item => new { item.Year, item.Month, item.Category })
            .Select(group => new
            {
                group.Key.Year,
                group.Key.Month,
                SupplyCategory = group.Key.Category,
                DistributionCount = group.Select(item => item.DistributionId).Distinct().Count(),
                FarmerCount = group.Select(item => item.FarmerId).Distinct().Count(),
                TotalQuantity = group.Sum(item => item.Quantity)
            })
            .OrderByDescending(item => item.Year)
            .ThenByDescending(item => item.Month)
            .ThenBy(item => item.SupplyCategory)
            .ToListAsync(cancellationToken);
        var report = reportRows
            .Select(item => new DistributionReportDto(
                item.Year, item.Month, item.SupplyCategory,
                item.DistributionCount, item.FarmerCount,
                item.TotalQuantity))
            .ToList();
        return Ok(report);
    }

    [HttpGet("distribution-schedule")]
    public async Task<ActionResult<IReadOnlyList<DistributionScheduleDto>>> GetDistributionSchedule(
        [FromQuery] int? year,
        [FromQuery] string? season,
        [FromQuery] string? barangay,
        [FromQuery] string? type,
        CancellationToken cancellationToken)
    {
        var query = _context.Distributions
            .AsNoTracking()
            .Where(distribution => distribution.Farmer.IsActive && distribution.Farmer.OwnerUserId == OwnerId)
            .AsQueryable();

        if (year.HasValue)
            query = query.Where(distribution => distribution.DistributionDate.Year == year.Value);
        if (!string.IsNullOrWhiteSpace(barangay))
            query = query.Where(distribution => distribution.Farmer.Barangay != null &&
                distribution.Farmer.Barangay.Contains(barangay));
        if (!string.IsNullOrWhiteSpace(season))
        {
            var isWet = season.Trim().Equals("Wet", StringComparison.OrdinalIgnoreCase);
            query = query.Where(distribution => isWet
                ? distribution.DistributionDate.Month >= RISE.API.Services.DistributionScheduleHelper.WetStartMonth &&
                  distribution.DistributionDate.Month <= RISE.API.Services.DistributionScheduleHelper.WetEndMonth
                : distribution.DistributionDate.Month < RISE.API.Services.DistributionScheduleHelper.WetStartMonth ||
                  distribution.DistributionDate.Month > RISE.API.Services.DistributionScheduleHelper.WetEndMonth);
        }

        var rows = await query
            .Select(distribution => new
            {
                distribution.DistributionId,
                FarmerName = distribution.Farmer.FullName,
                distribution.DistributionDate,
                distribution.Status,
                distribution.FarmerId,
                Barangay = distribution.Farmer.Barangay,
                distribution.CreatedAtUtc,
                Items = distribution.Items.Select(item => new
                {
                    item.Quantity,
                    Category = item.Supply.Category == null ? null : item.Supply.Category.Name,
                    item.Supply.Name
                }).ToList()
            })
            .ToListAsync(cancellationToken);

        var result = rows.SelectMany(row => row.Items.Select(item =>
            new DistributionScheduleDto(
                row.DistributionId,
                row.FarmerName,
                row.DistributionDate,
                RISE.API.Services.DistributionScheduleHelper.ClassifyAssistanceType(item.Category, item.Name),
                item.Name,
                RISE.API.Services.DistributionScheduleHelper.GetCroppingSeason(row.DistributionDate),
                item.Quantity,
                1,
                row.Barangay ?? "—",
                row.Status,
                row.CreatedAtUtc))).ToList();

        if (!string.IsNullOrWhiteSpace(type))
            result = result.Where(row => string.Equals(row.AssistanceType, type, StringComparison.OrdinalIgnoreCase)).ToList();

        return Ok(result
            .OrderByDescending(row => row.CreatedAtUtc)
            .ThenByDescending(row => row.DistributionId)
            .ToList());
    }
}
