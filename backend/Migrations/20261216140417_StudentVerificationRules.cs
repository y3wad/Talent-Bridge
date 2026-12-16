using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class StudentVerificationRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_StudentVerifications_PendingHasPassword",
                table: "StudentVerifications",
                sql: "\"Status\" <> 'Pending' OR \"PasswordHash\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StudentVerifications_ProofForIdRoute",
                table: "StudentVerifications",
                sql: "\"Method\" <> 'StudentIdProof' OR \"ProofReference\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StudentVerifications_RejectionHasNote",
                table: "StudentVerifications",
                sql: "\"Status\" <> 'Rejected' OR \"ReviewNote\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StudentVerifications_University",
                table: "StudentVerifications",
                sql: "\"OrganizationId\" IS NOT NULL OR \"NewUniversityName\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_StudentVerifications_PendingHasPassword",
                table: "StudentVerifications");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StudentVerifications_ProofForIdRoute",
                table: "StudentVerifications");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StudentVerifications_RejectionHasNote",
                table: "StudentVerifications");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StudentVerifications_University",
                table: "StudentVerifications");
        }
    }
}
