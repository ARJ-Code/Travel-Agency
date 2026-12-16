using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelAgency.DataBase.Migrations
{
    /// <inheritdoc />
    public partial class AgencyFeePayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FeePaidAt",
                table: "Agencies",
                type: "timestamp with time zone",
                nullable: true);

            // the agencies approved before #8 already work
            migrationBuilder.Sql("UPDATE \"Agencies\" SET \"FeePaidAt\" = COALESCE(\"ReviewedAt\", \"CreatedAt\") WHERE \"Status\" = 'Approved'");

            migrationBuilder.CreateTable(
                name: "AgencyFeePayments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AgencyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    ProviderPaymentId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PaidAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AgencyFeePayments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AgencyFeePayments_Agencies_AgencyId",
                        column: x => x.AgencyId,
                        principalTable: "Agencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AgencyFeePayments_AgencyId",
                table: "AgencyFeePayments",
                column: "AgencyId");

            migrationBuilder.CreateIndex(
                name: "IX_AgencyFeePayments_Id",
                table: "AgencyFeePayments",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AgencyFeePayments_ProviderPaymentId",
                table: "AgencyFeePayments",
                column: "ProviderPaymentId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AgencyFeePayments");

            migrationBuilder.DropColumn(
                name: "FeePaidAt",
                table: "Agencies");
        }
    }
}
