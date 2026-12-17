using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class CollegeScopedChallengesAndEvaluators : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CollegeId",
                table: "Evaluators",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CollegeId",
                table: "Challenges",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Evaluators_CollegeId",
                table: "Evaluators",
                column: "CollegeId");

            migrationBuilder.CreateIndex(
                name: "IX_Challenges_CollegeId",
                table: "Challenges",
                column: "CollegeId");

            migrationBuilder.AddForeignKey(
                name: "FK_Challenges_Colleges_CollegeId",
                table: "Challenges",
                column: "CollegeId",
                principalTable: "Colleges",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Evaluators_Colleges_CollegeId",
                table: "Evaluators",
                column: "CollegeId",
                principalTable: "Colleges",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Challenges_Colleges_CollegeId",
                table: "Challenges");

            migrationBuilder.DropForeignKey(
                name: "FK_Evaluators_Colleges_CollegeId",
                table: "Evaluators");

            migrationBuilder.DropIndex(
                name: "IX_Evaluators_CollegeId",
                table: "Evaluators");

            migrationBuilder.DropIndex(
                name: "IX_Challenges_CollegeId",
                table: "Challenges");

            migrationBuilder.DropColumn(
                name: "CollegeId",
                table: "Evaluators");

            migrationBuilder.DropColumn(
                name: "CollegeId",
                table: "Challenges");
        }
    }
}
