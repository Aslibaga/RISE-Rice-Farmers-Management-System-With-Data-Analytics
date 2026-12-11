using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RISE.API.Migrations;

/// <inheritdoc />
public partial class _20261130012027_ScopeAppSettingsPerAccount : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_AppSettings_Key",
            table: "AppSettings");

        migrationBuilder.DeleteData(
            table: "AppSettings",
            keyColumn: "AppSettingId",
            keyValue: 1);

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

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_AppSettings_Key_OwnerUserId",
            table: "AppSettings");

        migrationBuilder.DropColumn(
            name: "OwnerUserId",
            table: "AppSettings");

        migrationBuilder.InsertData(
            table: "AppSettings",
            columns: new[] { "AppSettingId", "Key", "Value" },
            values: new object[] { 1, "ActiveSeason", "2026-Wet" });

        migrationBuilder.CreateIndex(
            name: "IX_AppSettings_Key",
            table: "AppSettings",
            column: "Key",
            unique: true);
    }
}
