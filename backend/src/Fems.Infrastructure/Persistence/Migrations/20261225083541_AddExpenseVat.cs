using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fems.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddExpenseVat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "TaxableAmount",
                table: "ExpenseRequests",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "VatAmount",
                table: "ExpenseRequests",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "VatRate",
                table: "ExpenseRequests",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ExpenseRequests_Vat",
                table: "ExpenseRequests",
                sql: "TaxableAmount + VatAmount = TotalAmount");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ExpenseRequests_Vat",
                table: "ExpenseRequests");

            migrationBuilder.DropColumn(
                name: "TaxableAmount",
                table: "ExpenseRequests");

            migrationBuilder.DropColumn(
                name: "VatAmount",
                table: "ExpenseRequests");

            migrationBuilder.DropColumn(
                name: "VatRate",
                table: "ExpenseRequests");
        }
    }
}
