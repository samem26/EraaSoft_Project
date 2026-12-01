using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrainSystem.Api.Migrations
{
    /// <inheritdoc />
    public partial class SeedTrainTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO [TrainTypes] ([Name], [Description])
                SELECT seed.[Name], seed.[Description]
                FROM (VALUES
                    (N'FirstAirConditioned', N'First-class air-conditioned train service.'),
                    (N'SecondAirConditioned', N'Second-class air-conditioned train service.'),
                    (N'ThirdAirConditioned', N'Third-class air-conditioned train service.'),
                    (N'ThirdVentilated', N'Third-class ventilated train service.'),
                    (N'Vip', N'VIP train service.'),
                    (N'Talgo', N'Talgo train service.'),
                    (N'Sleeper', N'Sleeper train service.')
                ) AS seed ([Name], [Description])
                WHERE NOT EXISTS (
                    SELECT 1 FROM [TrainTypes] AS existing
                    WHERE existing.[Name] COLLATE Latin1_General_100_CI_AS = seed.[Name]
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Rows may predate this migration or be referenced by trains and fares.
        }
    }
}
