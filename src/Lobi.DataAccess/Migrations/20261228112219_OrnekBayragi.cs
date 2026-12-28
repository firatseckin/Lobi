using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lobi.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class OrnekBayragi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Ornek",
                table: "Turnuvalar",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "Ornek",
                table: "Takimlar",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "Ornek",
                table: "Oyunlar",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "Ornek",
                table: "Oyuncular",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "Ornek",
                table: "BasvuruOyunculari",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "Ornek",
                table: "Basvurular",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Ornek",
                table: "Turnuvalar");

            migrationBuilder.DropColumn(
                name: "Ornek",
                table: "Takimlar");

            migrationBuilder.DropColumn(
                name: "Ornek",
                table: "Oyunlar");

            migrationBuilder.DropColumn(
                name: "Ornek",
                table: "Oyuncular");

            migrationBuilder.DropColumn(
                name: "Ornek",
                table: "BasvuruOyunculari");

            migrationBuilder.DropColumn(
                name: "Ornek",
                table: "Basvurular");
        }
    }
}
