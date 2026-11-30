using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TrainSystem.Api.Migrations
{
    /// <inheritdoc />
    public partial class SupportSegmentBasedSeatReuse : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (
                    SELECT 1
                    FROM [Fares] AS legacy
                    INNER JOIN [Fares] AS canonical
                        ON canonical.[TrainTypeId] = legacy.[TrainTypeId]
                        AND canonical.[OriginStationId] = legacy.[OriginStationId]
                        AND canonical.[DestinationStationId] = legacy.[DestinationStationId]
                        AND canonical.[TravelClass] = CASE legacy.[TravelClass]
                            WHEN N'FirstClass' THEN N'First'
                            WHEN N'SecondClass' THEN N'Second'
                            WHEN N'ThirdClass' THEN N'Third'
                        END
                )
                BEGIN
                    THROW 51001, 'Conflicting legacy and canonical fare rows exist. Reconcile the fare keys and prices before applying this migration.', 1;
                END;

                UPDATE [Fares]
                SET [TravelClass] = CASE [TravelClass]
                    WHEN N'FirstClass' THEN N'First'
                    WHEN N'SecondClass' THEN N'Second'
                    WHEN N'ThirdClass' THEN N'Third'
                END
                WHERE [TravelClass] IN (N'FirstClass', N'SecondClass', N'ThirdClass');

                UPDATE [Tickets]
                SET [TravelClass] = CASE [TravelClass]
                    WHEN N'FirstClass' THEN N'First'
                    WHEN N'SecondClass' THEN N'Second'
                    WHEN N'ThirdClass' THEN N'Third'
                END
                WHERE [TravelClass] IN (N'FirstClass', N'SecondClass', N'ThirdClass');

                UPDATE payment
                SET [Status] = N'Cancelled'
                FROM [Payments] AS payment
                INNER JOIN [Bookings] AS booking ON booking.[Id] = payment.[BookingId]
                WHERE booking.[Status] = N'Cancelled'
                  AND payment.[Status] = N'Pending';
                """);

            migrationBuilder.DropIndex(
                name: "IX_Tickets_JourneyId_SeatNumber",
                table: "Tickets");

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_JourneyId_SeatNumber",
                table: "Tickets",
                columns: new[] { "JourneyId", "SeatNumber" },
                filter: "[IsCancelled] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Keep normalized classes and corrected payments. Their previous values cannot be inferred.
            migrationBuilder.Sql("""
                IF EXISTS (
                    SELECT 1
                    FROM [Tickets]
                    WHERE [IsCancelled] = 0
                    GROUP BY [JourneyId], [SeatNumber]
                    HAVING COUNT(*) > 1
                )
                BEGIN
                    THROW 51002, 'Multiple active tickets share a journey seat. Reconcile them before restoring the unique index.', 1;
                END;
                """);

            migrationBuilder.DropIndex(
                name: "IX_Tickets_JourneyId_SeatNumber",
                table: "Tickets");

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_JourneyId_SeatNumber",
                table: "Tickets",
                columns: new[] { "JourneyId", "SeatNumber" },
                unique: true,
                filter: "[IsCancelled] = 0");
        }
    }
}
