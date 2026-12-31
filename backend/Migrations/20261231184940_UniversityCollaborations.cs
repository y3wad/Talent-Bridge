using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class UniversityCollaborations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "OpenedBeforeCollaborations",
                table: "Challenges",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Revision",
                table: "Challenges",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "Collaborations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ChallengeId = table.Column<Guid>(type: "uuid", nullable: false),
                    UniversityId = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    Title = table.Column<string>(type: "text", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DecidedByEmail = table.Column<string>(type: "text", nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeclineReason = table.Column<string>(type: "text", nullable: true),
                    EndedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Collaborations", x => x.Id);
                    table.CheckConstraint("CK_Collaborations_Decision", "(\"Status\" IN ('Accepted', 'Declined', 'Ended')) = (\"DecidedByEmail\" IS NOT NULL) AND (\"DecidedByEmail\" IS NULL) = (\"DecidedAt\" IS NULL) AND (\"Status\" = 'Declined') = (\"DeclineReason\" IS NOT NULL)");
                    table.CheckConstraint("CK_Collaborations_End", "(\"Status\" IN ('Cancelled', 'Ended')) = (\"EndedAt\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_Collaborations_Accounts_DecidedByEmail",
                        column: x => x.DecidedByEmail,
                        principalTable: "Accounts",
                        principalColumn: "Email",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Collaborations_Challenges_ChallengeId",
                        column: x => x.ChallengeId,
                        principalTable: "Challenges",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Collaborations_Organizations_UniversityId",
                        column: x => x.UniversityId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Collaborations_ChallengeId_UniversityId",
                table: "Collaborations",
                columns: new[] { "ChallengeId", "UniversityId" });

            migrationBuilder.CreateIndex(
                name: "IX_Collaborations_DecidedByEmail",
                table: "Collaborations",
                column: "DecidedByEmail");

            migrationBuilder.CreateIndex(
                name: "IX_Collaborations_OneLivePerChallenge",
                table: "Collaborations",
                column: "ChallengeId",
                unique: true,
                filter: "\"Status\" IN ('Pending', 'Accepted')");

            migrationBuilder.CreateIndex(
                name: "IX_Collaborations_UniversityId_Status",
                table: "Collaborations",
                columns: new[] { "UniversityId", "Status" });

            // EF Core has no setting for ON UPDATE CASCADE, which every key to an email address needs (DATABASE_V2.md).
            migrationBuilder.Sql("""
                ALTER TABLE "Collaborations" DROP CONSTRAINT "FK_Collaborations_Accounts_DecidedByEmail";
                ALTER TABLE "Collaborations" ADD CONSTRAINT "FK_Collaborations_Accounts_DecidedByEmail"
                    FOREIGN KEY ("DecidedByEmail") REFERENCES "Accounts" ("Email") ON UPDATE CASCADE ON DELETE RESTRICT;
                """);

            // A company's challenge for one university that is open now stays open, although its university was never asked (D135).
            // One that is blocked or waits for a review asks its university once its text is approved.
            migrationBuilder.Sql("""
                UPDATE "Challenges" SET "OpenedBeforeCollaborations" = TRUE
                WHERE "Status" = 'Open' AND "TargetUniversityId" IS NOT NULL AND "TargetUniversityId" <> "PostedByOrganizationId";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The version before this one does not know these. An archived challenge is hidden from everybody but its organization too.
            migrationBuilder.Sql("""
                UPDATE "Challenges" SET "Status" = 'Archived' WHERE "Status" IN ('PendingUniversity', 'DeclinedByUniversity', 'Withdrawn');
                DELETE FROM "Notifications" WHERE "Kind" LIKE 'Collaboration%' OR "Kind" = 'ChallengeAtUniversity';
                """);

            migrationBuilder.DropTable(
                name: "Collaborations");

            migrationBuilder.DropColumn(
                name: "OpenedBeforeCollaborations",
                table: "Challenges");

            migrationBuilder.DropColumn(
                name: "Revision",
                table: "Challenges");
        }
    }
}
