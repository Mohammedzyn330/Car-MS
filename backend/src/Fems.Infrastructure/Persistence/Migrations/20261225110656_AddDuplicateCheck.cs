using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fems.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDuplicateCheck : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "DuplicateSuspected",
                table: "ExpenseRequests",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "InvoiceDate",
                table: "ExpenseRequests",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvoiceNumber",
                table: "ExpenseRequests",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvoiceNumberKey",
                table: "ExpenseRequests",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseRequests_InvoiceNumberKey",
                table: "ExpenseRequests",
                column: "InvoiceNumberKey");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseRequests_TotalAmount",
                table: "ExpenseRequests",
                column: "TotalAmount");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ExpenseRequests_InvoiceNumberKey",
                table: "ExpenseRequests");

            migrationBuilder.DropIndex(
                name: "IX_ExpenseRequests_TotalAmount",
                table: "ExpenseRequests");

            migrationBuilder.DropColumn(
                name: "DuplicateSuspected",
                table: "ExpenseRequests");

            migrationBuilder.DropColumn(
                name: "InvoiceDate",
                table: "ExpenseRequests");

            migrationBuilder.DropColumn(
                name: "InvoiceNumber",
                table: "ExpenseRequests");

            migrationBuilder.DropColumn(
                name: "InvoiceNumberKey",
                table: "ExpenseRequests");
        }
    }
}
