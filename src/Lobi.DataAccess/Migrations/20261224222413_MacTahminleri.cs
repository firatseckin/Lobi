using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lobi.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class MacTahminleri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AiTahmin",
                table: "Maclar",
                type: "TEXT",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TahminSkor1",
                table: "Maclar",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TahminSkor2",
                table: "Maclar",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TahminTarihi",
                table: "Maclar",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AiTahmin",
                table: "Maclar");

            migrationBuilder.DropColumn(
                name: "TahminSkor1",
                table: "Maclar");

            migrationBuilder.DropColumn(
                name: "TahminSkor2",
                table: "Maclar");

            migrationBuilder.DropColumn(
                name: "TahminTarihi",
                table: "Maclar");
        }
    }
}
