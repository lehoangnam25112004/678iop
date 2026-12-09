using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace _678iop.Migrations
{
    /// <inheritdoc />
    public partial class AddBooksAndLoanSlips : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Books",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Author = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    PublicationYear = table.Column<int>(type: "INTEGER", nullable: false),
                    IsCirculating = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Books", x => x.Id);
                    table.CheckConstraint("CK_Books_PublicationYear", "\"PublicationYear\" BETWEEN 1 AND 9999");
                });

            migrationBuilder.CreateTable(
                name: "LoanSlips",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    BorrowerName = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    LoanDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    DueDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    LoanFee = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                    BookId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoanSlips", x => x.Id);
                    table.CheckConstraint("CK_LoanSlips_Dates", "\"LoanDate\" <> '0001-01-01' AND \"DueDate\" <> '0001-01-01' AND \"DueDate\" >= \"LoanDate\"");
                    table.CheckConstraint("CK_LoanSlips_LoanFee", "CAST(\"LoanFee\" AS REAL) >= 0");
                    table.ForeignKey(
                        name: "FK_LoanSlips_Books_BookId",
                        column: x => x.BookId,
                        principalTable: "Books",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "Books",
                columns: new[] { "Id", "Author", "Code", "IsCirculating", "PublicationYear", "Title" },
                values: new object[,]
                {
                    { 1, "Tác giả A", "SACH001", true, 2020, "Hành trình tri thức" },
                    { 2, "Tác giả B", "SACH002", true, 2021, "Khám phá thiên nhiên" },
                    { 3, "Tác giả C", "SACH003", false, 2018, "Những trang lịch sử" }
                });

            migrationBuilder.InsertData(
                table: "LoanSlips",
                columns: new[] { "Id", "BookId", "BorrowerName", "Code", "DueDate", "LoanDate", "LoanFee" },
                values: new object[,]
                {
                    { 1, 1, "Bạn đọc 01", "PM001", new DateOnly(2026, 1, 19), new DateOnly(2026, 1, 5), 10000m },
                    { 2, 1, "Bạn đọc 02", "PM002", new DateOnly(2026, 2, 15), new DateOnly(2026, 2, 1), 15000m },
                    { 3, 2, "Bạn đọc 03", "PM003", new DateOnly(2026, 3, 24), new DateOnly(2026, 3, 10), 0m }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Books_Code",
                table: "Books",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LoanSlips_BookId",
                table: "LoanSlips",
                column: "BookId");

            migrationBuilder.CreateIndex(
                name: "IX_LoanSlips_Code",
                table: "LoanSlips",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LoanSlips");

            migrationBuilder.DropTable(
                name: "Books");
        }
    }
}
