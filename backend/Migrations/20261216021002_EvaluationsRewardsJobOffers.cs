using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class EvaluationsRewardsJobOffers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Challenges_Teams_CompletedByTeamId",
                table: "Challenges");

            migrationBuilder.DropIndex(
                name: "IX_Evaluations_SubmissionId",
                table: "Evaluations");

            migrationBuilder.DropIndex(
                name: "IX_Challenges_CompletedByTeamId",
                table: "Challenges");

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "Rewards",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Evaluations",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "Evaluations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WhatToImprove",
                table: "Evaluations",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "WhatWorkedWell",
                table: "Evaluations",
                type: "text",
                nullable: false,
                defaultValue: "");

            // Hand-written: keep any existing data before the old column goes (D48, D50). No evaluations or rewards
            // were written before this migration (no API created them), so this only guards other databases.
            migrationBuilder.Sql("""
                UPDATE "Evaluations" SET "WhatWorkedWell" = COALESCE("Feedback", '-'), "WhatToImprove" = COALESCE("Feedback", '-'), "CreatedAt" = now();
                UPDATE "Rewards" SET "Description" = "RewardType" WHERE "Description" = '';
                """);

            migrationBuilder.DropColumn(
                name: "Feedback",
                table: "Evaluations");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Rewards_Amount",
                table: "Rewards",
                sql: "(\"RewardType\" = 'Cash' AND \"Amount\" > 0) OR (\"RewardType\" = 'Prize' AND (\"Amount\" IS NULL OR \"Amount\" > 0)) OR (\"RewardType\" IN ('Certificate', 'Internship') AND \"Amount\" IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_Evaluations_SubmissionId_EvaluatorId",
                table: "Evaluations",
                columns: new[] { "SubmissionId", "EvaluatorId" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Evaluations_Score",
                table: "Evaluations",
                sql: "\"Score\" BETWEEN 0 AND 100");

            migrationBuilder.CreateIndex(
                name: "IX_Challenges_CompletedByTeamId_Id",
                table: "Challenges",
                columns: new[] { "CompletedByTeamId", "Id" });

            migrationBuilder.AddForeignKey(
                name: "FK_Challenges_Teams_CompletedByTeamId_Id",
                table: "Challenges",
                columns: new[] { "CompletedByTeamId", "Id" },
                principalTable: "Teams",
                principalColumns: new[] { "Id", "ChallengeId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Challenges_Teams_CompletedByTeamId_Id",
                table: "Challenges");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Rewards_Amount",
                table: "Rewards");

            migrationBuilder.DropIndex(
                name: "IX_Evaluations_SubmissionId_EvaluatorId",
                table: "Evaluations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Evaluations_Score",
                table: "Evaluations");

            migrationBuilder.DropIndex(
                name: "IX_Challenges_CompletedByTeamId_Id",
                table: "Challenges");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "Rewards");

            migrationBuilder.AddColumn<string>(
                name: "Feedback",
                table: "Evaluations",
                type: "text",
                nullable: true);

            // Hand-written: fold the two feedback texts back into the single column.
            migrationBuilder.Sql("""
                UPDATE "Evaluations" SET "Feedback" = 'What worked well: ' || "WhatWorkedWell" || E'\n' || 'What to improve: ' || "WhatToImprove";
                """);

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Evaluations");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Evaluations");

            migrationBuilder.DropColumn(
                name: "WhatToImprove",
                table: "Evaluations");

            migrationBuilder.DropColumn(
                name: "WhatWorkedWell",
                table: "Evaluations");

            migrationBuilder.CreateIndex(
                name: "IX_Evaluations_SubmissionId",
                table: "Evaluations",
                column: "SubmissionId");

            migrationBuilder.CreateIndex(
                name: "IX_Challenges_CompletedByTeamId",
                table: "Challenges",
                column: "CompletedByTeamId");

            migrationBuilder.AddForeignKey(
                name: "FK_Challenges_Teams_CompletedByTeamId",
                table: "Challenges",
                column: "CompletedByTeamId",
                principalTable: "Teams",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
