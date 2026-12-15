using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class ChallengeTemplateV2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Hand-written: PostgreSQL cannot cast text to text[] on its own. An existing value becomes a one-item list.
            migrationBuilder.Sql("ALTER TABLE \"Challenges\" ALTER COLUMN \"EvaluationCriteria\" TYPE text[] USING ARRAY[\"EvaluationCriteria\"];");
            migrationBuilder.Sql("ALTER TABLE \"Challenges\" ALTER COLUMN \"Deliverables\" TYPE text[] USING ARRAY[\"Deliverables\"];");

            migrationBuilder.AddColumn<string>(
                name: "Difficulty",
                table: "Challenges",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EstimatedHours",
                table: "Challenges",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Goals",
                table: "Challenges",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "MaxTeamSize",
                table: "Challenges",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MinTeamSize",
                table: "Challenges",
                type: "integer",
                nullable: true);

            // Hand-written: existing rows get an empty list; the default is then dropped to match the model.
            migrationBuilder.Sql("ALTER TABLE \"Challenges\" ADD \"Objectives\" text[] NOT NULL DEFAULT '{}';");
            migrationBuilder.Sql("ALTER TABLE \"Challenges\" ALTER COLUMN \"Objectives\" DROP DEFAULT;");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Challenges_EstimatedHours",
                table: "Challenges",
                sql: "\"EstimatedHours\" IS NULL OR \"EstimatedHours\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Challenges_TeamSize",
                table: "Challenges",
                sql: "(\"MinTeamSize\" IS NULL OR \"MinTeamSize\" >= 1) AND (\"MaxTeamSize\" IS NULL OR \"MaxTeamSize\" >= COALESCE(\"MinTeamSize\", 1))");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Challenges_EstimatedHours",
                table: "Challenges");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Challenges_TeamSize",
                table: "Challenges");

            migrationBuilder.DropColumn(
                name: "Difficulty",
                table: "Challenges");

            migrationBuilder.DropColumn(
                name: "EstimatedHours",
                table: "Challenges");

            migrationBuilder.DropColumn(
                name: "Goals",
                table: "Challenges");

            migrationBuilder.DropColumn(
                name: "MaxTeamSize",
                table: "Challenges");

            migrationBuilder.DropColumn(
                name: "MinTeamSize",
                table: "Challenges");

            migrationBuilder.DropColumn(
                name: "Objectives",
                table: "Challenges");

            // Hand-written: list items are joined with line breaks.
            migrationBuilder.Sql("ALTER TABLE \"Challenges\" ALTER COLUMN \"EvaluationCriteria\" TYPE text USING array_to_string(\"EvaluationCriteria\", E'\\n');");
            migrationBuilder.Sql("ALTER TABLE \"Challenges\" ALTER COLUMN \"Deliverables\" TYPE text USING array_to_string(\"Deliverables\", E'\\n');");
        }
    }
}
