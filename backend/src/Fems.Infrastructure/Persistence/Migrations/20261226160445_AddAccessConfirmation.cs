using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fems.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAccessConfirmation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "PendingPasswordAt",
                table: "Users",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "PendingPasswordBy",
                table: "Users",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PendingPasswordHash",
                table: "Users",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Confirmation",
                table: "UserRoleAssignments",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_PendingPasswordBy",
                table: "Users",
                column: "PendingPasswordBy");

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Users_PendingPasswordBy",
                table: "Users",
                column: "PendingPasswordBy",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Users_Users_PendingPasswordBy",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_PendingPasswordBy",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PendingPasswordAt",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PendingPasswordBy",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PendingPasswordHash",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Confirmation",
                table: "UserRoleAssignments");
        }
    }
}
