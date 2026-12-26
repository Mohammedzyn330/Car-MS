using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fems.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRequestNumbers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CategoryNameAr",
                table: "ExpenseRequests",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CategoryNameEn",
                table: "ExpenseRequests",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CategoryPolicyVersion",
                table: "ExpenseRequests",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CurrentVersion",
                table: "ExpenseRequests",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "RequestNo",
                table: "ExpenseRequests",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ExpenseRequestVersions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RequestId = table.Column<long>(type: "bigint", nullable: false),
                    VersionNo = table.Column<int>(type: "int", nullable: false),
                    Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<long>(type: "bigint", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExpenseRequestVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExpenseRequestVersions_ExpenseRequests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "ExpenseRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RequestNumberSequences",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Year = table.Column<int>(type: "int", nullable: false),
                    LastNumber = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<long>(type: "bigint", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RequestNumberSequences", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseRequests_RequestNo",
                table: "ExpenseRequests",
                column: "RequestNo",
                unique: true,
                filter: "[RequestNo] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ExpenseRequestVersions_RequestId_VersionNo",
                table: "ExpenseRequestVersions",
                columns: new[] { "RequestId", "VersionNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RequestNumberSequences_Year",
                table: "RequestNumberSequences",
                column: "Year",
                unique: true);

            // What was sent stays as it was, for every account (as the audit log).
            migrationBuilder.Sql("""
                EXEC('CREATE TRIGGER TR_ExpenseRequestVersions_AppendOnly ON ExpenseRequestVersions INSTEAD OF UPDATE, DELETE AS
                THROW 51001, ''A sent version cannot be changed or deleted.'', 1;')
                """);
            migrationBuilder.Sql("""
                IF DATABASE_PRINCIPAL_ID('fems_app') IS NOT NULL DENY UPDATE, DELETE ON dbo.ExpenseRequestVersions TO fems_app;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExpenseRequestVersions");

            migrationBuilder.DropTable(
                name: "RequestNumberSequences");

            migrationBuilder.DropIndex(
                name: "IX_ExpenseRequests_RequestNo",
                table: "ExpenseRequests");

            migrationBuilder.DropColumn(
                name: "CategoryNameAr",
                table: "ExpenseRequests");

            migrationBuilder.DropColumn(
                name: "CategoryNameEn",
                table: "ExpenseRequests");

            migrationBuilder.DropColumn(
                name: "CategoryPolicyVersion",
                table: "ExpenseRequests");

            migrationBuilder.DropColumn(
                name: "CurrentVersion",
                table: "ExpenseRequests");

            migrationBuilder.DropColumn(
                name: "RequestNo",
                table: "ExpenseRequests");
        }
    }
}
