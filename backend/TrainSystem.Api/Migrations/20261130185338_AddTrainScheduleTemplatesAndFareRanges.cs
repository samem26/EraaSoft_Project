using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrainSystem.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddTrainScheduleTemplatesAndFareRanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Trains_Capacity",
                table: "Trains");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Fares_Price",
                table: "Fares");

            migrationBuilder.AlterColumn<int>(
                name: "Capacity",
                table: "Trains",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<string>(
                name: "City",
                table: "Stations",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AddColumn<decimal>(
                name: "PriceMax",
                table: "Fares",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TrainScheduleTemplates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DepartureTime = table.Column<TimeOnly>(type: "time", nullable: false),
                    ArrivalTime = table.Column<TimeOnly>(type: "time", nullable: false),
                    ArrivalDayOffset = table.Column<int>(type: "int", nullable: false),
                    ScheduleKind = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IntermediateStopsIncluded = table.Column<bool>(type: "bit", nullable: false),
                    TrainId = table.Column<int>(type: "int", nullable: false),
                    OriginStationId = table.Column<int>(type: "int", nullable: false),
                    DestinationStationId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrainScheduleTemplates", x => x.Id);
                    table.CheckConstraint("CK_TrainScheduleTemplates_ArrivalDayOffset", "[ArrivalDayOffset] IN (0, 1)");
                    table.ForeignKey(
                        name: "FK_TrainScheduleTemplates_Stations_DestinationStationId",
                        column: x => x.DestinationStationId,
                        principalTable: "Stations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TrainScheduleTemplates_Stations_OriginStationId",
                        column: x => x.OriginStationId,
                        principalTable: "Stations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TrainScheduleTemplates_Trains_TrainId",
                        column: x => x.TrainId,
                        principalTable: "Trains",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Trains_Capacity",
                table: "Trains",
                sql: "[Capacity] IS NULL OR [Capacity] > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Fares_Price",
                table: "Fares",
                sql: "[Price] >= 0 AND ([PriceMax] IS NULL OR [PriceMax] >= [Price])");

            migrationBuilder.CreateIndex(
                name: "IX_TrainScheduleTemplates_DestinationStationId",
                table: "TrainScheduleTemplates",
                column: "DestinationStationId");

            migrationBuilder.CreateIndex(
                name: "IX_TrainScheduleTemplates_OriginStationId",
                table: "TrainScheduleTemplates",
                column: "OriginStationId");

            migrationBuilder.CreateIndex(
                name: "IX_TrainScheduleTemplates_TrainId_OriginStationId_DestinationStationId_DepartureTime",
                table: "TrainScheduleTemplates",
                columns: new[] { "TrainId", "OriginStationId", "DestinationStationId", "DepartureTime" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [Trains] WHERE [Capacity] IS NULL)
                BEGIN
                    THROW 51003, 'Assign verified train capacities before rolling back nullable capacity.', 1;
                END;
                """);

            migrationBuilder.DropTable(
                name: "TrainScheduleTemplates");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Trains_Capacity",
                table: "Trains");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Fares_Price",
                table: "Fares");

            migrationBuilder.DropColumn(
                name: "PriceMax",
                table: "Fares");

            migrationBuilder.AlterColumn<int>(
                name: "Capacity",
                table: "Trains",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "City",
                table: "Stations",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Trains_Capacity",
                table: "Trains",
                sql: "[Capacity] > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Fares_Price",
                table: "Fares",
                sql: "[Price] >= 0");
        }
    }
}
