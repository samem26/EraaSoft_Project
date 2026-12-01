using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrainSystem.Api.Migrations
{
    /// <inheritdoc />
    public partial class ReconcileRailwayImportModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A script starting at the booking migration would skip the earlier import migrations.
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'[TrainScheduleTemplates]', N'U') IS NULL OR COL_LENGTH(N'Fares', N'PriceMax') IS NULL
                BEGIN
                    THROW 51004, 'Railway import migrations are missing. Use a full idempotent migration script.', 1;
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // This migration records the combined model and changes no railway rows.
        }
    }
}
