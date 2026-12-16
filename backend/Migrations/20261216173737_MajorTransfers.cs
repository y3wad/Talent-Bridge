using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class MajorTransfers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MajorId",
                table: "StudentVerifications",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MajorTransfers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    StudentEmail = table.Column<string>(type: "text", nullable: false),
                    FromMajorId = table.Column<int>(type: "integer", nullable: false),
                    ToMajorId = table.Column<int>(type: "integer", nullable: false),
                    RequestedByEmail = table.Column<string>(type: "text", nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Status = table.Column<string>(type: "text", nullable: false),
                    DecidedByEmail = table.Column<string>(type: "text", nullable: true),
                    DecisionNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DecidedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MajorTransfers", x => x.Id);
                    table.CheckConstraint("CK_MajorTransfers_DifferentMajors", "\"FromMajorId\" <> \"ToMajorId\"");
                    table.ForeignKey(
                        name: "FK_MajorTransfers_Accounts_DecidedByEmail",
                        column: x => x.DecidedByEmail,
                        principalTable: "Accounts",
                        principalColumn: "Email",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MajorTransfers_Accounts_RequestedByEmail",
                        column: x => x.RequestedByEmail,
                        principalTable: "Accounts",
                        principalColumn: "Email",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MajorTransfers_Majors_FromMajorId",
                        column: x => x.FromMajorId,
                        principalTable: "Majors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MajorTransfers_Majors_ToMajorId",
                        column: x => x.ToMajorId,
                        principalTable: "Majors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MajorTransfers_Students_StudentEmail",
                        column: x => x.StudentEmail,
                        principalTable: "Students",
                        principalColumn: "Email",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StudentVerifications_MajorId",
                table: "StudentVerifications",
                column: "MajorId");

            migrationBuilder.CreateIndex(
                name: "IX_MajorTransfers_DecidedByEmail",
                table: "MajorTransfers",
                column: "DecidedByEmail");

            migrationBuilder.CreateIndex(
                name: "IX_MajorTransfers_FromMajorId",
                table: "MajorTransfers",
                column: "FromMajorId");

            migrationBuilder.CreateIndex(
                name: "IX_MajorTransfers_RequestedByEmail",
                table: "MajorTransfers",
                column: "RequestedByEmail");

            migrationBuilder.CreateIndex(
                name: "IX_MajorTransfers_StudentEmail_Pending",
                table: "MajorTransfers",
                column: "StudentEmail",
                unique: true,
                filter: "\"Status\" = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "IX_MajorTransfers_ToMajorId",
                table: "MajorTransfers",
                column: "ToMajorId");

            migrationBuilder.AddForeignKey(
                name: "FK_StudentVerifications_Majors_MajorId",
                table: "StudentVerifications",
                column: "MajorId",
                principalTable: "Majors",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Email keys follow a changed email (D24); EF Core cannot express ON UPDATE CASCADE.
            migrationBuilder.Sql("""
                ALTER TABLE "MajorTransfers" DROP CONSTRAINT "FK_MajorTransfers_Students_StudentEmail";
                ALTER TABLE "MajorTransfers" ADD CONSTRAINT "FK_MajorTransfers_Students_StudentEmail"
                    FOREIGN KEY ("StudentEmail") REFERENCES "Students" ("Email") ON UPDATE CASCADE ON DELETE RESTRICT;
                ALTER TABLE "MajorTransfers" DROP CONSTRAINT "FK_MajorTransfers_Accounts_RequestedByEmail";
                ALTER TABLE "MajorTransfers" ADD CONSTRAINT "FK_MajorTransfers_Accounts_RequestedByEmail"
                    FOREIGN KEY ("RequestedByEmail") REFERENCES "Accounts" ("Email") ON UPDATE CASCADE ON DELETE RESTRICT;
                ALTER TABLE "MajorTransfers" DROP CONSTRAINT "FK_MajorTransfers_Accounts_DecidedByEmail";
                ALTER TABLE "MajorTransfers" ADD CONSTRAINT "FK_MajorTransfers_Accounts_DecidedByEmail"
                    FOREIGN KEY ("DecidedByEmail") REFERENCES "Accounts" ("Email") ON UPDATE CASCADE ON DELETE RESTRICT;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StudentVerifications_Majors_MajorId",
                table: "StudentVerifications");

            migrationBuilder.DropTable(
                name: "MajorTransfers");

            migrationBuilder.DropIndex(
                name: "IX_StudentVerifications_MajorId",
                table: "StudentVerifications");

            migrationBuilder.DropColumn(
                name: "MajorId",
                table: "StudentVerifications");
        }
    }
}
