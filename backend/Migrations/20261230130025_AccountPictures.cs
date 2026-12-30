using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class AccountPictures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AccountPictures",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AccountEmail = table.Column<string>(type: "text", nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    UploadedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountPictures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AccountPictures_Accounts_AccountEmail",
                        column: x => x.AccountEmail,
                        principalTable: "Accounts",
                        principalColumn: "Email",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccountPictures_AccountEmail_Kind",
                table: "AccountPictures",
                columns: new[] { "AccountEmail", "Kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccountPictures_Name",
                table: "AccountPictures",
                column: "Name",
                unique: true);

            // EF Core has no setting for ON UPDATE CASCADE, which every key to an email address needs (DATABASE_V2.md).
            migrationBuilder.Sql("""
                ALTER TABLE "AccountPictures" DROP CONSTRAINT "FK_AccountPictures_Accounts_AccountEmail";
                ALTER TABLE "AccountPictures" ADD CONSTRAINT "FK_AccountPictures_Accounts_AccountEmail"
                    FOREIGN KEY ("AccountEmail") REFERENCES "Accounts" ("Email") ON UPDATE CASCADE ON DELETE CASCADE;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccountPictures");
        }
    }
}
