using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RISE.API.Migrations;

/// <inheritdoc />
public partial class _20261209231846_AddSeasonStartKeys : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
DECLARE @active NVARCHAR(50);
SELECT TOP(1) @active = Value FROM AppSettings WHERE [Key] = N'ActiveSeason';

IF NOT EXISTS (SELECT 1 FROM AppSettings WHERE [Key] = N'SeasonStartUtc:' + @active)
    INSERT INTO AppSettings ([Key], Value)
    SELECT N'SeasonStartUtc:' + @active, Value FROM AppSettings WHERE [Key] = N'SeasonStartedAtUtc';

-- Previous season boundaries are taken from the actual creation time of its records.
IF NOT EXISTS (SELECT 1 FROM AppSettings WHERE [Key] = N'SeasonStartUtc:2026-Wet')
BEGIN
    DECLARE @wetStart NVARCHAR(50);
    SELECT TOP(1) @wetStart = CONVERT(NVARCHAR(50), MIN(d.CreatedAtUtc), 127)
    FROM UtilizationSeasonRecords a
    INNER JOIN DistributionItems i ON a.DistributionItemId = i.DistributionItemId
    INNER JOIN Distributions d ON i.DistributionId = d.DistributionId
    WHERE a.SeasonKey = N'2026-Wet';
    IF @wetStart IS NOT NULL
        INSERT INTO AppSettings ([Key], Value) VALUES (N'SeasonStartUtc:2026-Wet', @wetStart);
END
");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {

    }
}
