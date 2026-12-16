using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class SupportThreadReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ReportedStudentEmail",
                table: "SupportThreads",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupportThreads_ReportedStudentEmail",
                table: "SupportThreads",
                column: "ReportedStudentEmail");

            migrationBuilder.AddForeignKey(
                name: "FK_SupportThreads_Students_ReportedStudentEmail",
                table: "SupportThreads",
                column: "ReportedStudentEmail",
                principalTable: "Students",
                principalColumn: "Email",
                onDelete: ReferentialAction.Restrict);

            // Email keys follow a changed student email (D24); EF Core cannot express ON UPDATE CASCADE.
            migrationBuilder.Sql("""
                ALTER TABLE "SupportThreads" DROP CONSTRAINT "FK_SupportThreads_Students_ReportedStudentEmail";
                ALTER TABLE "SupportThreads" ADD CONSTRAINT "FK_SupportThreads_Students_ReportedStudentEmail"
                    FOREIGN KEY ("ReportedStudentEmail") REFERENCES "Students" ("Email") ON UPDATE CASCADE ON DELETE RESTRICT;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SupportThreads_Students_ReportedStudentEmail",
                table: "SupportThreads");

            migrationBuilder.DropIndex(
                name: "IX_SupportThreads_ReportedStudentEmail",
                table: "SupportThreads");

            migrationBuilder.DropColumn(
                name: "ReportedStudentEmail",
                table: "SupportThreads");
        }
    }
}
