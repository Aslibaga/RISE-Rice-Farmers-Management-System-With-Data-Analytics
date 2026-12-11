using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RISE.API.Migrations;

/// <inheritdoc />
public partial class _20261211150820_PersistDistributionSeason : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "SeasonKey",
            table: "Distributions",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true);

        migrationBuilder.Sql("""
            UPDATE Distributions
            SET SeasonKey =
                CONVERT(nvarchar(4), CASE
                    WHEN MONTH(DistributionDate) < 6 AND YEAR(DistributionDate) > 1
                        THEN YEAR(DistributionDate) - 1
                    ELSE YEAR(DistributionDate)
                END) + N'-' +
                CASE
                    WHEN MONTH(DistributionDate) BETWEEN 6 AND 11 THEN N'Wet'
                    ELSE N'Dry'
                END;
            """);

        migrationBuilder.AlterColumn<string>(
            name: "SeasonKey",
            table: "Distributions",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldNullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Distributions_SeasonKey",
            table: "Distributions",
            column: "SeasonKey");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Distributions_SeasonKey",
            table: "Distributions");

        migrationBuilder.DropColumn(
            name: "SeasonKey",
            table: "Distributions");
    }
}
