using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TravelAgency.DataBase.Migrations
{
    /// <inheritdoc />
    public partial class AgencyProfileReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<long>(
                name: "FaxNumber",
                table: "Agencies",
                type: "bigint",
                nullable: true,
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.AddColumn<string>(
                name: "ContactEmail",
                table: "Agencies",
                type: "character varying(254)",
                maxLength: 254,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Country",
                table: "Agencies",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                table: "Agencies",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "Agencies",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegalName",
                table: "Agencies",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "LogoId",
                table: "Agencies",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Phone",
                table: "Agencies",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "RegistrationFee",
                table: "Agencies",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RejectionReason",
                table: "Agencies",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReviewedAt",
                table: "Agencies",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReviewedById",
                table: "Agencies",
                type: "uuid",
                nullable: true);

            // the existing agencies were never reviewed: they keep working, as approved
            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "Agencies",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Approved");
            migrationBuilder.Sql("""ALTER TABLE "Agencies" ALTER COLUMN "Status" DROP DEFAULT;""");

            migrationBuilder.AddColumn<string>(
                name: "TaxId",
                table: "Agencies",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Website",
                table: "Agencies",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AgencyDocuments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AgencyId = table.Column<Guid>(type: "uuid", nullable: true),
                    Type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AgencyDocuments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AgencyDocuments_Agencies_AgencyId",
                        column: x => x.AgencyId,
                        principalTable: "Agencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AgencyFees",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    From = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AgencyFees", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Agencies_LogoId",
                table: "Agencies",
                column: "LogoId");

            migrationBuilder.CreateIndex(
                name: "IX_Agencies_Status",
                table: "Agencies",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_AgencyDocuments_AgencyId",
                table: "AgencyDocuments",
                column: "AgencyId");

            migrationBuilder.CreateIndex(
                name: "IX_AgencyDocuments_Id",
                table: "AgencyDocuments",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AgencyFees_From",
                table: "AgencyFees",
                column: "From");

            migrationBuilder.CreateIndex(
                name: "IX_AgencyFees_Id",
                table: "AgencyFees",
                column: "Id",
                unique: true);

            // the profile of the existing agencies: their name as the legal one and the email of their admin as
            // the contact, until they or the app complete it
            migrationBuilder.Sql("""
                UPDATE "Agencies" a SET "LegalName" = a."Name",
                    "ContactEmail" = COALESCE((SELECT u."Email" FROM "Users" u
                        WHERE u."AgencyId" = a."Id" AND u."Role" = 'AdminAgency' LIMIT 1), '');
                """);

            // the initial registration fee of agencies
            migrationBuilder.InsertData(
                table: "AgencyFees",
                columns: ["Id", "Amount", "Currency", "From", "UserId"],
                values: new object[]
                {
                    new Guid("6a3b3c1e-4f0b-4d6e-9a51-6f1f2b9c0a01"), 100.00m, "USD",
                    new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero), null!
                });

            migrationBuilder.AddForeignKey(
                name: "FK_Agencies_Images_LogoId",
                table: "Agencies",
                column: "LogoId",
                principalTable: "Images",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Agencies_Images_LogoId",
                table: "Agencies");

            migrationBuilder.DropTable(
                name: "AgencyDocuments");

            migrationBuilder.DropTable(
                name: "AgencyFees");

            migrationBuilder.DropIndex(
                name: "IX_Agencies_LogoId",
                table: "Agencies");

            migrationBuilder.DropIndex(
                name: "IX_Agencies_Status",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "ContactEmail",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "Country",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "Currency",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "LegalName",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "LogoId",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "Phone",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "RegistrationFee",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "RejectionReason",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "ReviewedById",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "TaxId",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "Website",
                table: "Agencies");

            migrationBuilder.AlterColumn<long>(
                name: "FaxNumber",
                table: "Agencies",
                type: "bigint",
                nullable: false,
                defaultValue: 0L,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true);
        }
    }
}
