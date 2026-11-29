using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrainSystem.Api.Migrations
{
    public partial class AllowCancelledSeatReuse : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Tickets_JourneyId_SeatNumber",
                table: "Tickets");

            migrationBuilder.AddColumn<bool>(
                name: "IsCancelled",
                table: "Tickets",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("""
                UPDATE Tickets
                SET IsCancelled = 1
                FROM Tickets
                INNER JOIN Bookings ON Tickets.BookingId = Bookings.Id
                WHERE Bookings.Status = N'Cancelled';
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_JourneyId_SeatNumber",
                table: "Tickets",
                columns: new[] { "JourneyId", "SeatNumber" },
                unique: true,
                filter: "[IsCancelled] = 0");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Tickets_JourneyId_SeatNumber",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "IsCancelled",
                table: "Tickets");

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_JourneyId_SeatNumber",
                table: "Tickets",
                columns: new[] { "JourneyId", "SeatNumber" },
                unique: true);
        }
    }
}