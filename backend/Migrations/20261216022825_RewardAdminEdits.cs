using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class RewardAdminEdits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "Rewards",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UpdatedByAdminId",
                table: "Rewards",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Rewards_UpdatedByAdminId",
                table: "Rewards",
                column: "UpdatedByAdminId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Rewards_UpdateRecorded",
                table: "Rewards",
                sql: "(\"UpdatedAt\" IS NULL) = (\"UpdatedByAdminId\" IS NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_Rewards_Admins_UpdatedByAdminId",
                table: "Rewards",
                column: "UpdatedByAdminId",
                principalTable: "Admins",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Rewards_Admins_UpdatedByAdminId",
                table: "Rewards");

            migrationBuilder.DropIndex(
                name: "IX_Rewards_UpdatedByAdminId",
                table: "Rewards");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Rewards_UpdateRecorded",
                table: "Rewards");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Rewards");

            migrationBuilder.DropColumn(
                name: "UpdatedByAdminId",
                table: "Rewards");
        }
    }
}
