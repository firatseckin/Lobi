using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lobi.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class OyuncuProfilleri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Biyografi",
                table: "Oyuncular",
                type: "TEXT",
                maxLength: 600,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TakimaKatilmaTarihi",
                table: "Oyuncular",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MvpOyuncuId",
                table: "Maclar",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TransferKayitlari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    OyuncuId = table.Column<int>(type: "INTEGER", nullable: false),
                    EskiTakimId = table.Column<int>(type: "INTEGER", nullable: true),
                    EskiTakimAdi = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    YeniTakimId = table.Column<int>(type: "INTEGER", nullable: true),
                    YeniTakimAdi = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Tarih = table.Column<DateTime>(type: "TEXT", nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TransferKayitlari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TransferKayitlari_Oyuncular_OyuncuId",
                        column: x => x.OyuncuId,
                        principalTable: "Oyuncular",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TransferKayitlari_Takimlar_EskiTakimId",
                        column: x => x.EskiTakimId,
                        principalTable: "Takimlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_TransferKayitlari_Takimlar_YeniTakimId",
                        column: x => x.YeniTakimId,
                        principalTable: "Takimlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Maclar_MvpOyuncuId",
                table: "Maclar",
                column: "MvpOyuncuId");

            migrationBuilder.CreateIndex(
                name: "IX_TransferKayitlari_EskiTakimId",
                table: "TransferKayitlari",
                column: "EskiTakimId");

            migrationBuilder.CreateIndex(
                name: "IX_TransferKayitlari_OyuncuId_Tarih",
                table: "TransferKayitlari",
                columns: new[] { "OyuncuId", "Tarih" });

            migrationBuilder.CreateIndex(
                name: "IX_TransferKayitlari_YeniTakimId",
                table: "TransferKayitlari",
                column: "YeniTakimId");

            migrationBuilder.AddForeignKey(
                name: "FK_Maclar_Oyuncular_MvpOyuncuId",
                table: "Maclar",
                column: "MvpOyuncuId",
                principalTable: "Oyuncular",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Maclar_Oyuncular_MvpOyuncuId",
                table: "Maclar");

            migrationBuilder.DropTable(
                name: "TransferKayitlari");

            migrationBuilder.DropIndex(
                name: "IX_Maclar_MvpOyuncuId",
                table: "Maclar");

            migrationBuilder.DropColumn(
                name: "Biyografi",
                table: "Oyuncular");

            migrationBuilder.DropColumn(
                name: "TakimaKatilmaTarihi",
                table: "Oyuncular");

            migrationBuilder.DropColumn(
                name: "MvpOyuncuId",
                table: "Maclar");
        }
    }
}
