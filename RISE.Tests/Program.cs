using System.Security.Claims;
using System.Text;
using RISE.API.Models;
using RISE.API.Services;

var passed = 0;
var failed = 0;

void Check(string name, bool condition, string? detail = null)
{
    if (condition) { passed++; Console.WriteLine($"PASS  {name}"); }
    else { failed++; Console.WriteLine($"FAIL  {name}{(detail is null ? "" : " :: " + detail)}"); }
}

// --- Farmer display name (canonical name generation) -----------------------
Check("FullName: last, first", Farmer.BuildDisplayName("Juan", "Dela Cruz", null) == "Dela Cruz, Juan");
Check("FullName: last, first middle", Farmer.BuildDisplayName("Juan", "Dela Cruz", "Santos") == "Dela Cruz, Juan Santos");
Check("FullName: first only", Farmer.BuildDisplayName("Juan", null, null) == "Juan");
Check("FullName: fallback", Farmer.BuildDisplayName(null, null, null, "Legacy Name") == "Legacy Name");

// --- Season classification -------------------------------------------------
Check("Season: June is Wet", DistributionScheduleHelper.GetCroppingSeason(new DateOnly(2026, 6, 1)) == "Wet");
Check("Season: November is Wet", DistributionScheduleHelper.GetCroppingSeason(new DateOnly(2026, 11, 30)) == "Wet");
Check("Season: December is Dry", DistributionScheduleHelper.GetCroppingSeason(new DateOnly(2026, 12, 1)) == "Dry");
Check("Season: May is Dry", DistributionScheduleHelper.GetCroppingSeason(new DateOnly(2026, 5, 31)) == "Dry");
Check("Season key: January belongs to previous year's Dry season", DistributionScheduleHelper.GetSeasonKey(new DateOnly(2027, 1, 1)) == "2026-Dry");
Check("Season key: December starts that year's Dry season", DistributionScheduleHelper.GetSeasonKey(new DateOnly(2026, 12, 1)) == "2026-Dry");
var wetSeason = DistributionScheduleHelper.GetSeasonDateRange("2026-Wet");
Check("Season range: Wet starts June 1", wetSeason?.Start == new DateOnly(2026, 6, 1));
Check("Season range: Wet ends before December 1", wetSeason?.EndExclusive == new DateOnly(2026, 12, 1));
var drySeason = DistributionScheduleHelper.GetSeasonDateRange("2026-Dry");
Check("Season range: Dry starts December 1", drySeason?.Start == new DateOnly(2026, 12, 1));
Check("Season range: Dry crosses into the next year", drySeason?.EndExclusive == new DateOnly(2027, 6, 1));
Check("Season range: rejects unknown keys", DistributionScheduleHelper.GetSeasonDateRange("2026-Spring") is null);
Check("Season setting: resolves legacy active season for matching owner history",
    SeasonSettingsHelper.ResolveLegacyActiveSeason("2027-Wet",
        new[] { "2026-Dry", "2027-Wet" }, new[] { "2026-Dry" }) == "2027-Wet");
Check("Season setting: rejects legacy season without owner-history overlap",
    SeasonSettingsHelper.ResolveLegacyActiveSeason("2027-Wet",
        new[] { "2026-Dry", "2027-Wet" }, new[] { "2026-Wet" }) is null);
Check("Season setting: rejects invalid legacy active season",
    SeasonSettingsHelper.ResolveLegacyActiveSeason("2027-Spring",
        new[] { "2026-Dry" }, new[] { "2026-Dry" }) is null);

// --- Assistance classification --------------------------------------------
Check("Classify seeds", DistributionScheduleHelper.ClassifyAssistanceType("Seeds", "Certified Rice Seeds") == "Seeds");
Check("Classify fertilizer", DistributionScheduleHelper.ClassifyAssistanceType("Fertilizer", "Urea") == "Fertilizer");
Check("Classify other", DistributionScheduleHelper.ClassifyAssistanceType("Tools", "Sprayer") == "Other");

// --- OOXML workbook round-trip ---------------------------------------------
var columns = new[]
{
    new XlsxService.Column { Header = "No.", Kind = XlsxService.CellKind.Integer },
    new XlsxService.Column { Header = "Name" },
    new XlsxService.Column { Header = "Date", Kind = XlsxService.CellKind.Date }
};
var sheet = new XlsxService.Sheet
{
    Name = "Test Records",
    Columns = columns,
    Rows = new object?[][] { new object?[] { 1, "Juan Dela Cruz", new DateTime(2026, 11, 30) } }
};
var bytes = XlsxService.Write(new[] { sheet }, "RISE Test Workbook");
Check("XLSX: non-empty workbook", bytes.Length > 1000, $"{bytes.Length} bytes");
Check("XLSX: ZIP signature", bytes.Take(2).SequenceEqual(new byte[] { 0x50, 0x4B }));
using (var stream = new MemoryStream(bytes))
{
    var names = XlsxService.SheetNames(stream);
    Check("XLSX: sheet name", names.Contains("Test Records"), string.Join(",", names));
}
using (var stream = new MemoryStream(bytes))
{
    var rows = XlsxService.Read(stream, "Test Records");
    Check("XLSX: row count", rows.Count == 1, $"{rows.Count} rows");
    Check("XLSX: cell value", rows.FirstOrDefault()?.GetValueOrDefault("Name") == "Juan Dela Cruz");
}

// --- Login rate limiter ----------------------------------------------------
var limiter = new LoginRateLimiter(maxFailures: 3, windowMinutes: 15);
Check("Rate limit: open initially", !limiter.IsLocked("user|ip"));
limiter.RecordFailure("user|ip"); limiter.RecordFailure("user|ip");
Check("Rate limit: still open below threshold", !limiter.IsLocked("user|ip"));
limiter.RecordFailure("user|ip");
Check("Rate limit: locked after threshold", limiter.IsLocked("user|ip"));
limiter.Clear("user|ip");
Check("Rate limit: cleared after success", !limiter.IsLocked("user|ip"));

// --- Owner claim resolution ------------------------------------------------
var identity = new ClaimsIdentity(new[]
{
    new Claim(ClaimTypes.NameIdentifier, "42"),
    new Claim("userId", "42")
}, "Test");
var principal = new ClaimsPrincipal(identity);
Check("OwnerScope: resolves user id", OwnerScope.UserId(principal) == 42);

Console.WriteLine();
Console.WriteLine($"TOTAL: {passed + failed} tests, {passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;
