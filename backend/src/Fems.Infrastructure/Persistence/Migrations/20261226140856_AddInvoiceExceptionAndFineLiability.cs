using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fems.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddInvoiceExceptionAndFineLiability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FineLiability",
                table: "ExpenseRequests",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InvoiceExceptionReason",
                table: "ExpenseRequests",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsInvoiceException",
                table: "ExpenseRequests",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<long>(
                name: "WorkflowStepId",
                table: "ApprovalSteps",
                type: "bigint",
                nullable: true,
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.AddColumn<bool>(
                name: "IsFineDecision",
                table: "ApprovalSteps",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsInvoiceException",
                table: "ApprovalSteps",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "FineLiability",
                table: "ApprovalHistory",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FineLiability",
                table: "ExpenseRequests");

            migrationBuilder.DropColumn(
                name: "InvoiceExceptionReason",
                table: "ExpenseRequests");

            migrationBuilder.DropColumn(
                name: "IsInvoiceException",
                table: "ExpenseRequests");

            migrationBuilder.DropColumn(
                name: "IsFineDecision",
                table: "ApprovalSteps");

            migrationBuilder.DropColumn(
                name: "IsInvoiceException",
                table: "ApprovalSteps");

            migrationBuilder.DropColumn(
                name: "FineLiability",
                table: "ApprovalHistory");

            migrationBuilder.AlterColumn<long>(
                name: "WorkflowStepId",
                table: "ApprovalSteps",
                type: "bigint",
                nullable: false,
                defaultValue: 0L,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true);
        }
    }
}
