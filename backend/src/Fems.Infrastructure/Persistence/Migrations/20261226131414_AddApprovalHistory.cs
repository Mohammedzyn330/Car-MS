using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fems.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddApprovalHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "BranchId",
                table: "ApprovalRouteSnapshots",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "DepartmentId",
                table: "ApprovalRouteSnapshots",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            // Routes that exist already: where the employee works today.
            migrationBuilder.Sql("""
                UPDATE r SET BranchId = e.BranchId, DepartmentId = e.DepartmentId
                FROM ApprovalRouteSnapshots r
                JOIN ExpenseRequests q ON q.Id = r.RequestId
                JOIN Employees e ON e.Id = q.RequesterEmployeeId;
                """);

            migrationBuilder.CreateTable(
                name: "ApprovalHistory",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RequestId = table.Column<long>(type: "bigint", nullable: false),
                    StepId = table.Column<long>(type: "bigint", nullable: false),
                    StepOrder = table.Column<int>(type: "int", nullable: false),
                    ActorUserId = table.Column<long>(type: "bigint", nullable: false),
                    OnBehalfOfUserId = table.Column<long>(type: "bigint", nullable: true),
                    Action = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    FromStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ToStatus = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<long>(type: "bigint", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovalHistory", x => x.Id);
                    table.CheckConstraint("CK_ApprovalHistory_Remarks", "Action = 'Approve' OR Remarks IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_ApprovalHistory_ApprovalSteps_StepId",
                        column: x => x.StepId,
                        principalTable: "ApprovalSteps",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ApprovalHistory_ExpenseRequests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "ExpenseRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ApprovalHistory_Users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ApprovalHistory_Users_OnBehalfOfUserId",
                        column: x => x.OnBehalfOfUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalRouteSnapshots_BranchId",
                table: "ApprovalRouteSnapshots",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalRouteSnapshots_DepartmentId",
                table: "ApprovalRouteSnapshots",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalHistory_ActorUserId",
                table: "ApprovalHistory",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalHistory_OnBehalfOfUserId",
                table: "ApprovalHistory",
                column: "OnBehalfOfUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalHistory_RequestId",
                table: "ApprovalHistory",
                column: "RequestId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalHistory_StepId",
                table: "ApprovalHistory",
                column: "StepId");

            migrationBuilder.AddForeignKey(
                name: "FK_ApprovalRouteSnapshots_Branches_BranchId",
                table: "ApprovalRouteSnapshots",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ApprovalRouteSnapshots_Departments_DepartmentId",
                table: "ApprovalRouteSnapshots",
                column: "DepartmentId",
                principalTable: "Departments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // A decision stays as it was, for every account (as the audit log).
            migrationBuilder.Sql("""
                EXEC('CREATE TRIGGER TR_ApprovalHistory_AppendOnly ON ApprovalHistory INSTEAD OF UPDATE, DELETE AS
                THROW 51002, ''A decision cannot be changed or deleted.'', 1;')
                """);
            migrationBuilder.Sql("""
                IF DATABASE_PRINCIPAL_ID('fems_app') IS NOT NULL DENY UPDATE, DELETE ON dbo.ApprovalHistory TO fems_app;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ApprovalRouteSnapshots_Branches_BranchId",
                table: "ApprovalRouteSnapshots");

            migrationBuilder.DropForeignKey(
                name: "FK_ApprovalRouteSnapshots_Departments_DepartmentId",
                table: "ApprovalRouteSnapshots");

            migrationBuilder.DropTable(
                name: "ApprovalHistory");

            migrationBuilder.DropIndex(
                name: "IX_ApprovalRouteSnapshots_BranchId",
                table: "ApprovalRouteSnapshots");

            migrationBuilder.DropIndex(
                name: "IX_ApprovalRouteSnapshots_DepartmentId",
                table: "ApprovalRouteSnapshots");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "ApprovalRouteSnapshots");

            migrationBuilder.DropColumn(
                name: "DepartmentId",
                table: "ApprovalRouteSnapshots");
        }
    }
}
