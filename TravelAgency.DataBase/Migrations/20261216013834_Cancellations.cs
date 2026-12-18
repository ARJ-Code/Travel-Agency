using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelAgency.DataBase.Migrations
{
    /// <inheritdoc />
    public partial class Cancellations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CancellationPolicy",
                table: "Reserves",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'[]'::jsonb");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CancelledAt",
                table: "Reserves",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CancelledById",
                table: "Reserves",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RefundAmount",
                table: "Reserves",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "StartsAt",
                table: "Reserves",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancellationPolicy",
                table: "Agencies",
                type: "jsonb",
                nullable: true);

            // the reserves before #15: the policy of the platform and the start of their trip
            migrationBuilder.Sql("""
                UPDATE "Reserves" r SET
                    "CancellationPolicy" = '[{"daysBefore":7,"refundPercent":100},{"daysBefore":2,"refundPercent":50}]'::jsonb,
                    "StartsAt" = COALESCE(r."TravelDate", (SELECT MIN(o."StartDate") FROM "OfferReserve" x
                        JOIN "Offers" o ON o."Id" = x."OffersId" WHERE x."ReservesId" = r."Id"))
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CancellationPolicy",
                table: "Reserves");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                table: "Reserves");

            migrationBuilder.DropColumn(
                name: "CancelledById",
                table: "Reserves");

            migrationBuilder.DropColumn(
                name: "RefundAmount",
                table: "Reserves");

            migrationBuilder.DropColumn(
                name: "StartsAt",
                table: "Reserves");

            migrationBuilder.DropColumn(
                name: "CancellationPolicy",
                table: "Agencies");
        }
    }
}
