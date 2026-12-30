using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class TwoFactorSelfReset : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "PasswordResetAt",
                table: "Accounts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TwoFactorResets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AccountEmail = table.Column<string>(type: "text", nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    TakesEffectAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CancelTokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CancelledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DoneAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TwoFactorResets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TwoFactorResets_Accounts_AccountEmail",
                        column: x => x.AccountEmail,
                        principalTable: "Accounts",
                        principalColumn: "Email",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TwoFactorResets_CancelTokenHash",
                table: "TwoFactorResets",
                column: "CancelTokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TwoFactorResets_Waiting",
                table: "TwoFactorResets",
                column: "AccountEmail",
                unique: true,
                filter: "\"CancelledAt\" IS NULL AND \"DoneAt\" IS NULL");

            // Hand-written (EF cannot express it): follow a changed account email, like the other email foreign keys (D24).
            migrationBuilder.Sql("""
                ALTER TABLE "TwoFactorResets" DROP CONSTRAINT "FK_TwoFactorResets_Accounts_AccountEmail";
                ALTER TABLE "TwoFactorResets" ADD CONSTRAINT "FK_TwoFactorResets_Accounts_AccountEmail"
                    FOREIGN KEY ("AccountEmail") REFERENCES "Accounts" ("Email") ON UPDATE CASCADE ON DELETE CASCADE;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TwoFactorResets");

            migrationBuilder.DropColumn(
                name: "PasswordResetAt",
                table: "Accounts");
        }
    }
}
