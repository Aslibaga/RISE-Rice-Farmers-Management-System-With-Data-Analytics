using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RISE.API.Migrations;

/// <inheritdoc />
public partial class _20261209230407_ShareSeasonSettings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Consolidate per-account season settings into one office-wide season.
        // Keep every season name that existed in any account's history or active season.
        migrationBuilder.Sql(@"
DECLARE @history NVARCHAR(MAX) = N'';
SELECT @history = @history + CASE WHEN @history = N'' THEN N'' ELSE N',' END + Name
FROM (
    SELECT DISTINCT LTRIM(RTRIM(part.item.value(N'.', N'nvarchar(max)'))) AS Name
    FROM AppSettings s
    CROSS APPLY (SELECT CAST(N'<i>' + REPLACE(REPLACE(s.Value, N'&', N'&amp;'), N',', N'</i><i>') + N'</i>' AS XML) AS XmlValue) x
    CROSS APPLY x.XmlValue.nodes(N'/i') AS part(item)
    WHERE s.[Key] IN (N'SeasonHistory', N'ActiveSeason')
      AND LTRIM(RTRIM(part.item.value(N'.', N'nvarchar(max)'))) <> N''
) names
ORDER BY Name;
UPDATE AppSettings SET Value = @history WHERE [Key] = N'SeasonHistory';
DELETE FROM AppSettings
WHERE AppSettingId NOT IN (SELECT MAX(AppSettingId) FROM AppSettings GROUP BY [Key]);
");

        migrationBuilder.DropIndex(
            name: "IX_AppSettings_Key_OwnerUserId",
            table: "AppSettings");

        migrationBuilder.DropColumn(
            name: "OwnerUserId",
            table: "AppSettings");

        migrationBuilder.CreateIndex(
            name: "IX_AppSettings_Key",
            table: "AppSettings",
            column: "Key",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_AppSettings_Key",
            table: "AppSettings");

        migrationBuilder.AddColumn<int>(
            name: "OwnerUserId",
            table: "AppSettings",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.CreateIndex(
            name: "IX_AppSettings_Key_OwnerUserId",
            table: "AppSettings",
            columns: new[] { "Key", "OwnerUserId" },
            unique: true);
    }
}
