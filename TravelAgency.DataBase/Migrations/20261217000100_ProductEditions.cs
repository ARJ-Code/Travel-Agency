using Microsoft.EntityFrameworkCore.Migrations;

namespace TravelAgency.DataBase.Migrations;

public partial class ProductEditions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => ReplaceIndexes(migrationBuilder, false);

    protected override void Down(MigrationBuilder migrationBuilder) => ReplaceIndexes(migrationBuilder, true);

    private static void ReplaceIndexes(MigrationBuilder migrationBuilder, bool unique)
    {
        foreach (var table in new[] { "Offers", "Packages" })
        {
            var index = $"IX_{table}_Name";
            migrationBuilder.DropIndex(name: index, table: table);
            migrationBuilder.CreateIndex(name: index, table: table, column: "Name", unique: unique);
        }
    }
}
