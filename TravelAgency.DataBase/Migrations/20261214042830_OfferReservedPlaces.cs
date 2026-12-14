using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelAgency.DataBase.Migrations
{
    /// <inheritdoc />
    public partial class OfferReservedPlaces : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Reserved",
                table: "Offers",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // the places reserved so far: the quantities of the reserves of every offer
            migrationBuilder.Sql(
                """
                UPDATE "Offers" AS o SET "Reserved" = COALESCE((
                    SELECT SUM(r."Quantity")
                    FROM "Reserves" AS r
                    JOIN "OfferReserve" AS orr ON orr."ReservesId" = r."Id"
                    WHERE orr."OffersId" = o."Id"), 0);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Reserved",
                table: "Offers");
        }
    }
}
