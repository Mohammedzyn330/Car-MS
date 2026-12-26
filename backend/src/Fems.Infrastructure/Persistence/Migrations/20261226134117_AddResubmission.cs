using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fems.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddResubmission : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ApprovalHistory_Remarks",
                table: "ApprovalHistory");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApprovalHistory_Remarks",
                table: "ApprovalHistory",
                sql: "Action IN ('Approve', 'Resubmit') OR Remarks IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ApprovalHistory_Remarks",
                table: "ApprovalHistory");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApprovalHistory_Remarks",
                table: "ApprovalHistory",
                sql: "Action = 'Approve' OR Remarks IS NOT NULL");
        }
    }
}
