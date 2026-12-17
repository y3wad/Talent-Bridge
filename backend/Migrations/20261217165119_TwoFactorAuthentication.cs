using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class TwoFactorAuthentication : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "TwoFactorEnabledAt",
                table: "Accounts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "TwoFactorLastTimeStep",
                table: "Accounts",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TwoFactorSecret",
                table: "Accounts",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TwoFactorEvents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AccountEmail = table.Column<string>(type: "text", nullable: false),
                    Kind = table.Column<string>(type: "text", nullable: false),
                    ByAdminEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    At = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TwoFactorEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TwoFactorEvents_Accounts_AccountEmail",
                        column: x => x.AccountEmail,
                        principalTable: "Accounts",
                        principalColumn: "Email",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TwoFactorRecoveryCodes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AccountEmail = table.Column<string>(type: "text", nullable: false),
                    CodeHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UsedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TwoFactorRecoveryCodes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TwoFactorRecoveryCodes_Accounts_AccountEmail",
                        column: x => x.AccountEmail,
                        principalTable: "Accounts",
                        principalColumn: "Email",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TwoFactorEvents_AccountEmail_At",
                table: "TwoFactorEvents",
                columns: new[] { "AccountEmail", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_TwoFactorRecoveryCodes_AccountEmail",
                table: "TwoFactorRecoveryCodes",
                column: "AccountEmail");

            // Hand-written (EF cannot express it): follow an account email change, like the
            // other email foreign keys in InitialSchema. Keep this when regenerating.
            migrationBuilder.Sql("""
                ALTER TABLE "TwoFactorRecoveryCodes" DROP CONSTRAINT "FK_TwoFactorRecoveryCodes_Accounts_AccountEmail";
                ALTER TABLE "TwoFactorRecoveryCodes" ADD CONSTRAINT "FK_TwoFactorRecoveryCodes_Accounts_AccountEmail"
                    FOREIGN KEY ("AccountEmail") REFERENCES "Accounts" ("Email") ON UPDATE CASCADE ON DELETE CASCADE;
                ALTER TABLE "TwoFactorEvents" DROP CONSTRAINT "FK_TwoFactorEvents_Accounts_AccountEmail";
                ALTER TABLE "TwoFactorEvents" ADD CONSTRAINT "FK_TwoFactorEvents_Accounts_AccountEmail"
                    FOREIGN KEY ("AccountEmail") REFERENCES "Accounts" ("Email") ON UPDATE CASCADE ON DELETE RESTRICT;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TwoFactorEvents");

            migrationBuilder.DropTable(
                name: "TwoFactorRecoveryCodes");

            migrationBuilder.DropColumn(
                name: "TwoFactorEnabledAt",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "TwoFactorLastTimeStep",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "TwoFactorSecret",
                table: "Accounts");
        }
    }
}
