using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TravelAgency.DataBase.Migrations;

[DbContext(typeof(TravelAgencyContext))]
[Migration("20261217190000_PublicSearchIndexes")]
public class PublicSearchIndexes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE EXTENSION IF NOT EXISTS pg_trgm;
        CREATE INDEX "IX_Packages_SearchText" ON "Packages" USING gin (("Name" || ' ' || "Description") gin_trgm_ops);
        CREATE INDEX "IX_Offers_SearchText" ON "Offers" USING gin (("Name" || ' ' || "Description") gin_trgm_ops);
        CREATE INDEX "IX_Packages_SearchPrice" ON "Packages" ("Price") WHERE "IsActive";
        CREATE INDEX "IX_Offers_SearchStartDate" ON "Offers" ("StartDate") WHERE "IsActive";
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP INDEX "IX_Offers_SearchStartDate", "IX_Packages_SearchPrice", "IX_Offers_SearchText", "IX_Packages_SearchText";
        """);
}
