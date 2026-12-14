using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Travel_Agency_DataBase.Migrations
{
    /// <inheritdoc />
    public partial class SingleOfferForeignKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SingleOfferId",
                table: "Packages",
                type: "uuid",
                nullable: true);

            // until now a single offer package was found by the name of its offer
            migrationBuilder.Sql(
                """
                UPDATE "Packages" AS p SET "SingleOfferId" = o."Id"
                FROM "Offers" AS o
                WHERE p."IsSingleOffer" AND p."Name" = o."Name";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Packages_SingleOfferId",
                table: "Packages",
                column: "SingleOfferId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Packages_Offers_SingleOfferId",
                table: "Packages",
                column: "SingleOfferId",
                principalTable: "Offers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Packages_Offers_SingleOfferId",
                table: "Packages");

            migrationBuilder.DropIndex(
                name: "IX_Packages_SingleOfferId",
                table: "Packages");

            migrationBuilder.DropColumn(
                name: "SingleOfferId",
                table: "Packages");
        }
    }
}
