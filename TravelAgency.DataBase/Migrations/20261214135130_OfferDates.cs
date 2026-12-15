using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelAgency.DataBase.Migrations
{
    /// <inheritdoc />
    public partial class OfferDates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // the dates of the offers were Unix milliseconds: the same instants as timestamptz
            migrationBuilder.Sql("""
                ALTER TABLE "Offers"
                    ALTER COLUMN "StartDate" TYPE timestamp with time zone USING to_timestamp("StartDate" / 1000.0),
                    ALTER COLUMN "EndDate" TYPE timestamp with time zone USING to_timestamp("EndDate" / 1000.0);
                """);

            // the existing rows have no date of creation: the moment of the migration
            foreach (var table in new[] { "Reserves", "Payments", "Agencies" })
            {
                migrationBuilder.AddColumn<DateTimeOffset>(
                    name: "CreatedAt",
                    table: table,
                    type: "timestamp with time zone",
                    nullable: false,
                    defaultValueSql: "now()");
                migrationBuilder.Sql($"""ALTER TABLE "{table}" ALTER COLUMN "CreatedAt" DROP DEFAULT;""");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var table in new[] { "Reserves", "Payments", "Agencies" })
                migrationBuilder.DropColumn(name: "CreatedAt", table: table);

            migrationBuilder.Sql("""
                ALTER TABLE "Offers"
                    ALTER COLUMN "StartDate" TYPE bigint USING (extract(epoch from "StartDate") * 1000)::bigint,
                    ALTER COLUMN "EndDate" TYPE bigint USING (extract(epoch from "EndDate") * 1000)::bigint;
                """);
        }
    }
}
