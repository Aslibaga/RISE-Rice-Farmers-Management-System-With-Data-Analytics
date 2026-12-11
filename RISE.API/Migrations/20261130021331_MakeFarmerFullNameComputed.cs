using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RISE.API.Migrations;

/// <inheritdoc />
public partial class _20261130021331_MakeFarmerFullNameComputed : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "FullName",
            table: "Farmers",
            type: "nvarchar(450)",
            nullable: false,
            computedColumnSql: "LTRIM(RTRIM(COALESCE([LastName], N'') + CASE WHEN COALESCE([LastName], N'') <> N'' AND COALESCE([FirstName], N'') <> N'' THEN N', ' ELSE N' ' END + COALESCE([FirstName], N'') + CASE WHEN NULLIF(LTRIM(RTRIM(COALESCE([MiddleName], N''))), N'') IS NOT NULL THEN N' ' + LTRIM(RTRIM([MiddleName])) ELSE N'' END))",
            stored: true,
            oldClrType: typeof(string),
            oldType: "nvarchar(150)",
            oldMaxLength: 150);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "FullName",
            table: "Farmers",
            type: "nvarchar(150)",
            maxLength: 150,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(450)",
            oldComputedColumnSql: "LTRIM(RTRIM(COALESCE([LastName], N'') + CASE WHEN COALESCE([LastName], N'') <> N'' AND COALESCE([FirstName], N'') <> N'' THEN N', ' ELSE N' ' END + COALESCE([FirstName], N'') + CASE WHEN NULLIF(LTRIM(RTRIM(COALESCE([MiddleName], N''))), N'') IS NOT NULL THEN N' ' + LTRIM(RTRIM([MiddleName])) ELSE N'' END))");
    }
}
