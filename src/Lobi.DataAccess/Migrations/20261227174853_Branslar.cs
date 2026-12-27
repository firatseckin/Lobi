using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lobi.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class Branslar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BransTuru",
                table: "Oyunlar",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BransTuru",
                table: "Oyunlar");
        }
    }
}
