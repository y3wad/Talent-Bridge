using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class TeamsAndSubmissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Teams.ChallengeId and TeamMembers.ChallengeId are added as required columns with an empty default.
            // No database holds teams before this migration (the teams API arrives with it); if one did, the new
            // foreign keys below would refuse its rows, so the migration fails rather than guess a challenge.
            migrationBuilder.DropForeignKey(
                name: "FK_Submissions_Teams_TeamId",
                table: "Submissions");

            migrationBuilder.DropForeignKey(
                name: "FK_TeamMembers_Teams_TeamId",
                table: "TeamMembers");

            migrationBuilder.DropIndex(
                name: "IX_Teams_UniversityId",
                table: "Teams");

            migrationBuilder.DropIndex(
                name: "IX_Submissions_TeamId",
                table: "Submissions");

            migrationBuilder.AddColumn<Guid>(
                name: "ChallengeId",
                table: "Teams",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Teams",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "RepresentationDecidedAt",
                table: "Teams",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RepresentationDecidedByEmail",
                table: "Teams",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RepresentationRequestedAt",
                table: "Teams",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RepresentationStatus",
                table: "Teams",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ChallengeId",
                table: "TeamMembers",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Teams_Id_ChallengeId",
                table: "Teams",
                columns: new[] { "Id", "ChallengeId" });

            migrationBuilder.CreateTable(
                name: "SubmissionMembers",
                columns: table => new
                {
                    SubmissionId = table.Column<int>(type: "integer", nullable: false),
                    StudentEmail = table.Column<string>(type: "text", nullable: false),
                    MemberRole = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubmissionMembers", x => new { x.SubmissionId, x.StudentEmail });
                    table.ForeignKey(
                        name: "FK_SubmissionMembers_Students_StudentEmail",
                        column: x => x.StudentEmail,
                        principalTable: "Students",
                        principalColumn: "Email",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubmissionMembers_Submissions_SubmissionId",
                        column: x => x.SubmissionId,
                        principalTable: "Submissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TeamInvitations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TeamId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentEmail = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RespondedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeamInvitations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TeamInvitations_Students_StudentEmail",
                        column: x => x.StudentEmail,
                        principalTable: "Students",
                        principalColumn: "Email",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TeamInvitations_Teams_TeamId",
                        column: x => x.TeamId,
                        principalTable: "Teams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Teams_ChallengeId",
                table: "Teams",
                column: "ChallengeId");

            migrationBuilder.CreateIndex(
                name: "IX_Teams_RepresentationDecidedByEmail",
                table: "Teams",
                column: "RepresentationDecidedByEmail");

            migrationBuilder.CreateIndex(
                name: "IX_Teams_UniversityId_RepresentationStatus",
                table: "Teams",
                columns: new[] { "UniversityId", "RepresentationStatus" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Teams_Representation",
                table: "Teams",
                sql: "(\"RepresentationStatus\" IS NULL) = (\"UniversityId\" IS NULL) AND (\"RepresentationStatus\" IS NULL) = (\"RepresentationRequestedAt\" IS NULL) AND COALESCE(\"RepresentationStatus\" IN ('Approved', 'Declined'), FALSE) = (\"RepresentationDecidedByEmail\" IS NOT NULL) AND (\"RepresentationDecidedByEmail\" IS NULL) = (\"RepresentationDecidedAt\" IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_TeamMembers_ChallengeId_StudentEmail",
                table: "TeamMembers",
                columns: new[] { "ChallengeId", "StudentEmail" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TeamMembers_TeamId_ChallengeId",
                table: "TeamMembers",
                columns: new[] { "TeamId", "ChallengeId" });

            migrationBuilder.CreateIndex(
                name: "IX_Submissions_TeamId",
                table: "Submissions",
                column: "TeamId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Submissions_TeamId_ChallengeId",
                table: "Submissions",
                columns: new[] { "TeamId", "ChallengeId" });

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionMembers_StudentEmail",
                table: "SubmissionMembers",
                column: "StudentEmail");

            migrationBuilder.CreateIndex(
                name: "IX_TeamInvitations_StudentEmail_Status",
                table: "TeamInvitations",
                columns: new[] { "StudentEmail", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_TeamInvitations_TeamId_StudentEmail_Pending",
                table: "TeamInvitations",
                columns: new[] { "TeamId", "StudentEmail" },
                unique: true,
                filter: "\"Status\" = 'Pending'");

            migrationBuilder.AddForeignKey(
                name: "FK_Submissions_Teams_TeamId_ChallengeId",
                table: "Submissions",
                columns: new[] { "TeamId", "ChallengeId" },
                principalTable: "Teams",
                principalColumns: new[] { "Id", "ChallengeId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TeamMembers_Teams_TeamId_ChallengeId",
                table: "TeamMembers",
                columns: new[] { "TeamId", "ChallengeId" },
                principalTable: "Teams",
                principalColumns: new[] { "Id", "ChallengeId" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Teams_Accounts_RepresentationDecidedByEmail",
                table: "Teams",
                column: "RepresentationDecidedByEmail",
                principalTable: "Accounts",
                principalColumn: "Email",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Teams_Challenges_ChallengeId",
                table: "Teams",
                column: "ChallengeId",
                principalTable: "Challenges",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Hand-written (EF cannot express it): follow an email change, like the other email foreign keys in
            // InitialSchema. Keep this when regenerating.
            migrationBuilder.Sql("""
                ALTER TABLE "TeamInvitations" DROP CONSTRAINT "FK_TeamInvitations_Students_StudentEmail";
                ALTER TABLE "TeamInvitations" ADD CONSTRAINT "FK_TeamInvitations_Students_StudentEmail"
                    FOREIGN KEY ("StudentEmail") REFERENCES "Students" ("Email") ON UPDATE CASCADE ON DELETE RESTRICT;
                ALTER TABLE "SubmissionMembers" DROP CONSTRAINT "FK_SubmissionMembers_Students_StudentEmail";
                ALTER TABLE "SubmissionMembers" ADD CONSTRAINT "FK_SubmissionMembers_Students_StudentEmail"
                    FOREIGN KEY ("StudentEmail") REFERENCES "Students" ("Email") ON UPDATE CASCADE ON DELETE RESTRICT;
                ALTER TABLE "Teams" DROP CONSTRAINT "FK_Teams_Accounts_RepresentationDecidedByEmail";
                ALTER TABLE "Teams" ADD CONSTRAINT "FK_Teams_Accounts_RepresentationDecidedByEmail"
                    FOREIGN KEY ("RepresentationDecidedByEmail") REFERENCES "Accounts" ("Email") ON UPDATE CASCADE ON DELETE RESTRICT;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Submissions_Teams_TeamId_ChallengeId",
                table: "Submissions");

            migrationBuilder.DropForeignKey(
                name: "FK_TeamMembers_Teams_TeamId_ChallengeId",
                table: "TeamMembers");

            migrationBuilder.DropForeignKey(
                name: "FK_Teams_Accounts_RepresentationDecidedByEmail",
                table: "Teams");

            migrationBuilder.DropForeignKey(
                name: "FK_Teams_Challenges_ChallengeId",
                table: "Teams");

            migrationBuilder.DropTable(
                name: "SubmissionMembers");

            migrationBuilder.DropTable(
                name: "TeamInvitations");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Teams_Id_ChallengeId",
                table: "Teams");

            migrationBuilder.DropIndex(
                name: "IX_Teams_ChallengeId",
                table: "Teams");

            migrationBuilder.DropIndex(
                name: "IX_Teams_RepresentationDecidedByEmail",
                table: "Teams");

            migrationBuilder.DropIndex(
                name: "IX_Teams_UniversityId_RepresentationStatus",
                table: "Teams");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Teams_Representation",
                table: "Teams");

            migrationBuilder.DropIndex(
                name: "IX_TeamMembers_ChallengeId_StudentEmail",
                table: "TeamMembers");

            migrationBuilder.DropIndex(
                name: "IX_TeamMembers_TeamId_ChallengeId",
                table: "TeamMembers");

            migrationBuilder.DropIndex(
                name: "IX_Submissions_TeamId",
                table: "Submissions");

            migrationBuilder.DropIndex(
                name: "IX_Submissions_TeamId_ChallengeId",
                table: "Submissions");

            migrationBuilder.DropColumn(
                name: "ChallengeId",
                table: "Teams");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Teams");

            migrationBuilder.DropColumn(
                name: "RepresentationDecidedAt",
                table: "Teams");

            migrationBuilder.DropColumn(
                name: "RepresentationDecidedByEmail",
                table: "Teams");

            migrationBuilder.DropColumn(
                name: "RepresentationRequestedAt",
                table: "Teams");

            migrationBuilder.DropColumn(
                name: "RepresentationStatus",
                table: "Teams");

            migrationBuilder.DropColumn(
                name: "ChallengeId",
                table: "TeamMembers");

            migrationBuilder.CreateIndex(
                name: "IX_Teams_UniversityId",
                table: "Teams",
                column: "UniversityId");

            migrationBuilder.CreateIndex(
                name: "IX_Submissions_TeamId",
                table: "Submissions",
                column: "TeamId");

            migrationBuilder.AddForeignKey(
                name: "FK_Submissions_Teams_TeamId",
                table: "Submissions",
                column: "TeamId",
                principalTable: "Teams",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TeamMembers_Teams_TeamId",
                table: "TeamMembers",
                column: "TeamId",
                principalTable: "Teams",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
