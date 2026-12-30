using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class ArchivedAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ArchivedAt",
                table: "Accounts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeletedAt",
                table: "Accounts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Accounts_ArchivedIsInactive",
                table: "Accounts",
                sql: "\"ArchivedAt\" IS NULL OR NOT \"IsActive\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Accounts_DeletedIsArchived",
                table: "Accounts",
                sql: "\"DeletedAt\" IS NULL OR \"ArchivedAt\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Accounts_ArchivedIsInactive",
                table: "Accounts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Accounts_DeletedIsArchived",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "ArchivedAt",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "Accounts");
        }
    }
}
