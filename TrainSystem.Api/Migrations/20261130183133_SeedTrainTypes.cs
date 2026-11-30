using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace TrainSystem.Api.Migrations
{
    /// <inheritdoc />
    public partial class SeedTrainTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "TrainTypes",
                columns: new[] { "Id", "Description", "Name" },
                values: new object[,]
                {
                    { 1, "First-class air-conditioned train service.", "FirstAirConditioned" },
                    { 2, "Second-class air-conditioned train service.", "SecondAirConditioned" },
                    { 3, "Third-class air-conditioned train service.", "ThirdAirConditioned" },
                    { 4, "Third-class ventilated train service.", "ThirdVentilated" },
                    { 5, "VIP train service.", "Vip" },
                    { 6, "Talgo train service.", "Talgo" },
                    { 7, "Sleeper train service.", "Sleeper" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "TrainTypes",
                keyColumn: "Id",
                keyValue: 1);

            migrationBuilder.DeleteData(
                table: "TrainTypes",
                keyColumn: "Id",
                keyValue: 2);

            migrationBuilder.DeleteData(
                table: "TrainTypes",
                keyColumn: "Id",
                keyValue: 3);

            migrationBuilder.DeleteData(
                table: "TrainTypes",
                keyColumn: "Id",
                keyValue: 4);

            migrationBuilder.DeleteData(
                table: "TrainTypes",
                keyColumn: "Id",
                keyValue: 5);

            migrationBuilder.DeleteData(
                table: "TrainTypes",
                keyColumn: "Id",
                keyValue: 6);

            migrationBuilder.DeleteData(
                table: "TrainTypes",
                keyColumn: "Id",
                keyValue: 7);
        }
    }
}
