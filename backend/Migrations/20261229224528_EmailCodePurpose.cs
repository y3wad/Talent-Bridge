using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class EmailCodePurpose : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Purpose",
                table: "EmailConfirmations",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Registration"); // what every code was for until now

            migrationBuilder.AddColumn<bool>(
                name: "SendsEmail",
                table: "EmailConfirmations",
                type: "boolean",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Purpose",
                table: "EmailConfirmations");

            migrationBuilder.DropColumn(
                name: "SendsEmail",
                table: "EmailConfirmations");
        }
    }
}
