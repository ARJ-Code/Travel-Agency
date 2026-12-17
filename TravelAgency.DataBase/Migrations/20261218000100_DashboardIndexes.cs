using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace TravelAgency.DataBase.Migrations;

// The dashboards (#11, #12) read the confirmed reserves, the movements of the balance and the
// registrations of a period
[DbContext(typeof(TravelAgencyContext))]
[Migration("20261218000100_DashboardIndexes")]
public class DashboardIndexes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE INDEX "IX_Reserves_Confirmed_CreatedAt" ON "Reserves" ("CreatedAt") WHERE "Status" = 'Confirmed';
        CREATE INDEX "IX_LedgerEntries_CreatedAt" ON "LedgerEntries" ("CreatedAt", "AgencyId");
        CREATE INDEX "IX_Users_Role_CreatedAt" ON "Users" ("Role", "CreatedAt");
        CREATE INDEX "IX_Agencies_CreatedAt" ON "Agencies" ("CreatedAt");
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP INDEX "IX_Agencies_CreatedAt", "IX_Users_Role_CreatedAt", "IX_LedgerEntries_CreatedAt", "IX_Reserves_Confirmed_CreatedAt";
        """);
}
