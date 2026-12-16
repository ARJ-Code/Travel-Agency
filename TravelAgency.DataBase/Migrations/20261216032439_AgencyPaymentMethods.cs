using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelAgency.DataBase.Migrations
{
    /// <inheritdoc />
    public partial class AgencyPaymentMethods : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "SavePaymentMethod",
                table: "Settlements",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<Guid>(
                name: "TouristId",
                table: "SavedPaymentMethods",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "AgencyId",
                table: "SavedPaymentMethods",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SavePaymentMethod",
                table: "AgencyFeePayments",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "StripeCustomerId",
                table: "Agencies",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SavedPaymentMethods_AgencyId_ProviderMethodId",
                table: "SavedPaymentMethods",
                columns: new[] { "AgencyId", "ProviderMethodId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_SavedPaymentMethods_Agencies_AgencyId",
                table: "SavedPaymentMethods",
                column: "AgencyId",
                principalTable: "Agencies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SavedPaymentMethods_Agencies_AgencyId",
                table: "SavedPaymentMethods");

            migrationBuilder.DropIndex(
                name: "IX_SavedPaymentMethods_AgencyId_ProviderMethodId",
                table: "SavedPaymentMethods");

            migrationBuilder.DropColumn(
                name: "SavePaymentMethod",
                table: "Settlements");

            migrationBuilder.DropColumn(
                name: "AgencyId",
                table: "SavedPaymentMethods");

            migrationBuilder.DropColumn(
                name: "SavePaymentMethod",
                table: "AgencyFeePayments");

            migrationBuilder.DropColumn(
                name: "StripeCustomerId",
                table: "Agencies");

            migrationBuilder.AlterColumn<Guid>(
                name: "TouristId",
                table: "SavedPaymentMethods",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
