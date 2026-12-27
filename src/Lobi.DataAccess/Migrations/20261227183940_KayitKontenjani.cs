using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lobi.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class KayitKontenjani : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Kontenjan",
                table: "Turnuvalar",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Davetli",
                table: "Basvurular",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Kontenjan",
                table: "Turnuvalar");

            migrationBuilder.DropColumn(
                name: "Davetli",
                table: "Basvurular");
        }
    }
}
