using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fems.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAdvanceQuotationSwitch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AdvanceNeedsQuotation",
                table: "ExpenseCategories",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AdvanceNeedsQuotation",
                table: "ExpenseCategories");
        }
    }
}
