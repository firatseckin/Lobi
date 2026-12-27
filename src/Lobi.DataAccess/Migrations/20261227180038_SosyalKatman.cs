using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lobi.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class SosyalKatman : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Basvurular",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TurnuvaId = table.Column<int>(type: "INTEGER", nullable: false),
                    MevcutTakimId = table.Column<int>(type: "INTEGER", nullable: true),
                    TakimAdi = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Kisaltma = table.Column<string>(type: "TEXT", maxLength: 5, nullable: false),
                    RozetRengi = table.Column<string>(type: "TEXT", maxLength: 7, nullable: false),
                    Durum = table.Column<string>(type: "TEXT", maxLength: 15, nullable: false),
                    Tarih = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Basvurular", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Basvurular_Takimlar_MevcutTakimId",
                        column: x => x.MevcutTakimId,
                        principalTable: "Takimlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Basvurular_Turnuvalar_TurnuvaId",
                        column: x => x.TurnuvaId,
                        principalTable: "Turnuvalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TaraftarOylari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    MacId = table.Column<int>(type: "INTEGER", nullable: false),
                    CihazKimligi = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Tur = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    TakimId = table.Column<int>(type: "INTEGER", nullable: true),
                    OyuncuId = table.Column<int>(type: "INTEGER", nullable: true),
                    Tarih = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaraftarOylari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TaraftarOylari_Maclar_MacId",
                        column: x => x.MacId,
                        principalTable: "Maclar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TaraftarOylari_Oyuncular_OyuncuId",
                        column: x => x.OyuncuId,
                        principalTable: "Oyuncular",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TaraftarOylari_Takimlar_TakimId",
                        column: x => x.TakimId,
                        principalTable: "Takimlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TepkiSayaclari",
                columns: table => new
                {
                    MacId = table.Column<int>(type: "INTEGER", nullable: false),
                    Emoji = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                    Adet = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TepkiSayaclari", x => new { x.MacId, x.Emoji });
                    table.ForeignKey(
                        name: "FK_TepkiSayaclari_Maclar_MacId",
                        column: x => x.MacId,
                        principalTable: "Maclar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BasvuruOyunculari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    BasvuruId = table.Column<int>(type: "INTEGER", nullable: false),
                    Nick = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Rol = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BasvuruOyunculari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BasvuruOyunculari_Basvurular_BasvuruId",
                        column: x => x.BasvuruId,
                        principalTable: "Basvurular",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ErisimAnahtarlari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Anahtar = table.Column<string>(type: "TEXT", maxLength: 22, nullable: false),
                    Tur = table.Column<string>(type: "TEXT", maxLength: 15, nullable: false),
                    TurnuvaId = table.Column<int>(type: "INTEGER", nullable: true),
                    TakimId = table.Column<int>(type: "INTEGER", nullable: true),
                    MacId = table.Column<int>(type: "INTEGER", nullable: true),
                    BasvuruId = table.Column<int>(type: "INTEGER", nullable: true),
                    Aktif = table.Column<bool>(type: "INTEGER", nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ErisimAnahtarlari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ErisimAnahtarlari_Basvurular_BasvuruId",
                        column: x => x.BasvuruId,
                        principalTable: "Basvurular",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ErisimAnahtarlari_Maclar_MacId",
                        column: x => x.MacId,
                        principalTable: "Maclar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ErisimAnahtarlari_Takimlar_TakimId",
                        column: x => x.TakimId,
                        principalTable: "Takimlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ErisimAnahtarlari_Turnuvalar_TurnuvaId",
                        column: x => x.TurnuvaId,
                        principalTable: "Turnuvalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Basvurular_MevcutTakimId",
                table: "Basvurular",
                column: "MevcutTakimId");

            migrationBuilder.CreateIndex(
                name: "IX_Basvurular_TurnuvaId",
                table: "Basvurular",
                column: "TurnuvaId");

            migrationBuilder.CreateIndex(
                name: "IX_BasvuruOyunculari_BasvuruId",
                table: "BasvuruOyunculari",
                column: "BasvuruId");

            migrationBuilder.CreateIndex(
                name: "IX_ErisimAnahtarlari_Anahtar",
                table: "ErisimAnahtarlari",
                column: "Anahtar",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ErisimAnahtarlari_BasvuruId",
                table: "ErisimAnahtarlari",
                column: "BasvuruId");

            migrationBuilder.CreateIndex(
                name: "IX_ErisimAnahtarlari_MacId",
                table: "ErisimAnahtarlari",
                column: "MacId");

            migrationBuilder.CreateIndex(
                name: "IX_ErisimAnahtarlari_TakimId",
                table: "ErisimAnahtarlari",
                column: "TakimId");

            migrationBuilder.CreateIndex(
                name: "IX_ErisimAnahtarlari_TurnuvaId",
                table: "ErisimAnahtarlari",
                column: "TurnuvaId");

            migrationBuilder.CreateIndex(
                name: "IX_TaraftarOylari_MacId_CihazKimligi_Tur",
                table: "TaraftarOylari",
                columns: new[] { "MacId", "CihazKimligi", "Tur" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaraftarOylari_OyuncuId",
                table: "TaraftarOylari",
                column: "OyuncuId");

            migrationBuilder.CreateIndex(
                name: "IX_TaraftarOylari_TakimId",
                table: "TaraftarOylari",
                column: "TakimId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BasvuruOyunculari");

            migrationBuilder.DropTable(
                name: "ErisimAnahtarlari");

            migrationBuilder.DropTable(
                name: "TaraftarOylari");

            migrationBuilder.DropTable(
                name: "TepkiSayaclari");

            migrationBuilder.DropTable(
                name: "Basvurular");
        }
    }
}
