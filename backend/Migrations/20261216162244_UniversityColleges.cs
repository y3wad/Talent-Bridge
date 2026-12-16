using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class UniversityColleges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Major",
                table: "Students");

            migrationBuilder.AddColumn<int>(
                name: "CollegeId",
                table: "SupportThreads",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MajorId",
                table: "Students",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CollegeId",
                table: "Representatives",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsLead",
                table: "Representatives",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "Colleges",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UniversityId = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Colleges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Colleges_Organizations_UniversityId",
                        column: x => x.UniversityId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Majors",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CollegeId = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    CategoryId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Majors", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Majors_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Majors_Colleges_CollegeId",
                        column: x => x.CollegeId,
                        principalTable: "Colleges",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SupportThreads_CollegeId",
                table: "SupportThreads",
                column: "CollegeId");

            migrationBuilder.CreateIndex(
                name: "IX_Students_MajorId",
                table: "Students",
                column: "MajorId");

            migrationBuilder.CreateIndex(
                name: "IX_Representatives_CollegeId",
                table: "Representatives",
                column: "CollegeId");

            migrationBuilder.CreateIndex(
                name: "IX_Representatives_OneLeadPerOrganization",
                table: "Representatives",
                column: "OrganizationId",
                unique: true,
                filter: "\"IsLead\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Representatives_LeadHasNoCollege",
                table: "Representatives",
                sql: "NOT \"IsLead\" OR \"CollegeId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Colleges_UniversityId",
                table: "Colleges",
                column: "UniversityId");

            migrationBuilder.CreateIndex(
                name: "IX_Majors_CategoryId",
                table: "Majors",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Majors_CollegeId",
                table: "Majors",
                column: "CollegeId");

            migrationBuilder.AddForeignKey(
                name: "FK_Representatives_Colleges_CollegeId",
                table: "Representatives",
                column: "CollegeId",
                principalTable: "Colleges",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Students_Majors_MajorId",
                table: "Students",
                column: "MajorId",
                principalTable: "Majors",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SupportThreads_Colleges_CollegeId",
                table: "SupportThreads",
                column: "CollegeId",
                principalTable: "Colleges",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Names are unique ignoring case: colleges within their university, majors within their college (D55).
            // Majors are also unique within the whole university, which the service checks.
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX \"IX_Colleges_UniversityId_LowerName\" ON \"Colleges\" (\"UniversityId\", lower(\"Name\"));");
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX \"IX_Majors_CollegeId_LowerName\" ON \"Majors\" (\"CollegeId\", lower(\"Name\"));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_Majors_CollegeId_LowerName\";");
            migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_Colleges_UniversityId_LowerName\";");

            migrationBuilder.DropForeignKey(
                name: "FK_Representatives_Colleges_CollegeId",
                table: "Representatives");

            migrationBuilder.DropForeignKey(
                name: "FK_Students_Majors_MajorId",
                table: "Students");

            migrationBuilder.DropForeignKey(
                name: "FK_SupportThreads_Colleges_CollegeId",
                table: "SupportThreads");

            migrationBuilder.DropTable(
                name: "Majors");

            migrationBuilder.DropTable(
                name: "Colleges");

            migrationBuilder.DropIndex(
                name: "IX_SupportThreads_CollegeId",
                table: "SupportThreads");

            migrationBuilder.DropIndex(
                name: "IX_Students_MajorId",
                table: "Students");

            migrationBuilder.DropIndex(
                name: "IX_Representatives_CollegeId",
                table: "Representatives");

            migrationBuilder.DropIndex(
                name: "IX_Representatives_OneLeadPerOrganization",
                table: "Representatives");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Representatives_LeadHasNoCollege",
                table: "Representatives");

            migrationBuilder.DropColumn(
                name: "CollegeId",
                table: "SupportThreads");

            migrationBuilder.DropColumn(
                name: "MajorId",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "CollegeId",
                table: "Representatives");

            migrationBuilder.DropColumn(
                name: "IsLead",
                table: "Representatives");

            migrationBuilder.AddColumn<string>(
                name: "Major",
                table: "Students",
                type: "text",
                nullable: true);
        }
    }
}
