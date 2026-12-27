using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lobi.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class CanliMac : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SeriUzunlugu",
                table: "Turnuvalar",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "YayinBaglantisi",
                table: "Maclar",
                type: "TEXT",
                maxLength: 300,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MacOlaylari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    MacId = table.Column<int>(type: "INTEGER", nullable: false),
                    Tur = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    TakimId = table.Column<int>(type: "INTEGER", nullable: false),
                    OyuncuId = table.Column<int>(type: "INTEGER", nullable: true),
                    AsistOyuncuId = table.Column<int>(type: "INTEGER", nullable: true),
                    Dakika = table.Column<int>(type: "INTEGER", nullable: true),
                    HaritaAdi = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    HaritaSkor1 = table.Column<int>(type: "INTEGER", nullable: true),
                    HaritaSkor2 = table.Column<int>(type: "INTEGER", nullable: true),
                    Zaman = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MacOlaylari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MacOlaylari_Maclar_MacId",
                        column: x => x.MacId,
                        principalTable: "Maclar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MacOlaylari_Oyuncular_AsistOyuncuId",
                        column: x => x.AsistOyuncuId,
                        principalTable: "Oyuncular",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_MacOlaylari_Oyuncular_OyuncuId",
                        column: x => x.OyuncuId,
                        principalTable: "Oyuncular",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_MacOlaylari_Takimlar_TakimId",
                        column: x => x.TakimId,
                        principalTable: "Takimlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OyuncuMacIstatistikleri",
                columns: table => new
                {
                    MacId = table.Column<int>(type: "INTEGER", nullable: false),
                    OyuncuId = table.Column<int>(type: "INTEGER", nullable: false),
                    Deger1 = table.Column<int>(type: "INTEGER", nullable: false),
                    Deger2 = table.Column<int>(type: "INTEGER", nullable: false),
                    Deger3 = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OyuncuMacIstatistikleri", x => new { x.MacId, x.OyuncuId });
                    table.ForeignKey(
                        name: "FK_OyuncuMacIstatistikleri_Maclar_MacId",
                        column: x => x.MacId,
                        principalTable: "Maclar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OyuncuMacIstatistikleri_Oyuncular_OyuncuId",
                        column: x => x.OyuncuId,
                        principalTable: "Oyuncular",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MacOlaylari_AsistOyuncuId",
                table: "MacOlaylari",
                column: "AsistOyuncuId");

            migrationBuilder.CreateIndex(
                name: "IX_MacOlaylari_MacId",
                table: "MacOlaylari",
                column: "MacId");

            migrationBuilder.CreateIndex(
                name: "IX_MacOlaylari_OyuncuId",
                table: "MacOlaylari",
                column: "OyuncuId");

            migrationBuilder.CreateIndex(
                name: "IX_MacOlaylari_TakimId",
                table: "MacOlaylari",
                column: "TakimId");

            migrationBuilder.CreateIndex(
                name: "IX_OyuncuMacIstatistikleri_OyuncuId",
                table: "OyuncuMacIstatistikleri",
                column: "OyuncuId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MacOlaylari");

            migrationBuilder.DropTable(
                name: "OyuncuMacIstatistikleri");

            migrationBuilder.DropColumn(
                name: "SeriUzunlugu",
                table: "Turnuvalar");

            migrationBuilder.DropColumn(
                name: "YayinBaglantisi",
                table: "Maclar");
        }
    }
}
