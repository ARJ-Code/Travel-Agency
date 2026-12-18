using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelAgency.DataBase.Migrations
{
    /// <inheritdoc />
    public partial class ReservesPaidWithStripe : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreditCard",
                table: "Payments");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ExpiresAt",
                table: "Reserves",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "Reserves",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "Confirmed");

            migrationBuilder.CreateIndex(
                name: "IX_Reserves_Status_ExpiresAt",
                table: "Reserves",
                columns: new[] { "Status", "ExpiresAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Reserves_Status_ExpiresAt",
                table: "Reserves");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "Reserves");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Reserves");

            migrationBuilder.AddColumn<string>(
                name: "CreditCard",
                table: "Payments",
                type: "text",
                nullable: true);
        }
    }
}
