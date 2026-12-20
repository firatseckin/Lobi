using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lobi.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class IlkSema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Oyunlar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Ad = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Kisaltma = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    TakimBasinaOyuncu = table.Column<int>(type: "INTEGER", nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Oyunlar", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Takimlar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Ad = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Kisaltma = table.Column<string>(type: "TEXT", maxLength: 5, nullable: false),
                    RozetRengi = table.Column<string>(type: "TEXT", maxLength: 7, nullable: false),
                    Logo = table.Column<byte[]>(type: "BLOB", nullable: true),
                    OyunId = table.Column<int>(type: "INTEGER", nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Takimlar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Takimlar_Oyunlar_OyunId",
                        column: x => x.OyunId,
                        principalTable: "Oyunlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Turnuvalar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Ad = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    BaslangicTarihi = table.Column<DateTime>(type: "TEXT", nullable: false),
                    OdulHavuzu = table.Column<decimal>(type: "TEXT", nullable: false),
                    Durum = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    OyunId = table.Column<int>(type: "INTEGER", nullable: false),
                    Format = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    CiftDevreli = table.Column<bool>(type: "INTEGER", nullable: true),
                    GalibiyetPuani = table.Column<int>(type: "INTEGER", nullable: true),
                    BeraberlikPuani = table.Column<int>(type: "INTEGER", nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Turnuvalar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Turnuvalar_Oyunlar_OyunId",
                        column: x => x.OyunId,
                        principalTable: "Oyunlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Oyuncular",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Nick = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Rol = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    TakimId = table.Column<int>(type: "INTEGER", nullable: false),
                    OlusturmaTarihi = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Oyuncular", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Oyuncular_Takimlar_TakimId",
                        column: x => x.TakimId,
                        principalTable: "Takimlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Maclar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    TurnuvaId = table.Column<int>(type: "INTEGER", nullable: false),
                    Takim1Id = table.Column<int>(type: "INTEGER", nullable: false),
                    Takim2Id = table.Column<int>(type: "INTEGER", nullable: false),
                    Tur = table.Column<int>(type: "INTEGER", nullable: false),
                    EslesmeNo = table.Column<int>(type: "INTEGER", nullable: false),
                    Tarih = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Skor1 = table.Column<int>(type: "INTEGER", nullable: true),
                    Skor2 = table.Column<int>(type: "INTEGER", nullable: true),
                    Durum = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    AiOzet = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    OlusturmaTarihi = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Maclar", x => x.Id);
                    table.CheckConstraint("CK_Maclar_FarkliTakimlar", "Takim1Id <> Takim2Id");
                    table.CheckConstraint("CK_Maclar_SkorNegatifOlamaz", "(Skor1 IS NULL OR Skor1 >= 0) AND (Skor2 IS NULL OR Skor2 >= 0)");
                    table.ForeignKey(
                        name: "FK_Maclar_Takimlar_Takim1Id",
                        column: x => x.Takim1Id,
                        principalTable: "Takimlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Maclar_Takimlar_Takim2Id",
                        column: x => x.Takim2Id,
                        principalTable: "Takimlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Maclar_Turnuvalar_TurnuvaId",
                        column: x => x.TurnuvaId,
                        principalTable: "Turnuvalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TurnuvaTakimlari",
                columns: table => new
                {
                    TurnuvaId = table.Column<int>(type: "INTEGER", nullable: false),
                    TakimId = table.Column<int>(type: "INTEGER", nullable: false),
                    Sira = table.Column<int>(type: "INTEGER", nullable: false),
                    KatilimTarihi = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TurnuvaTakimlari", x => new { x.TurnuvaId, x.TakimId });
                    table.ForeignKey(
                        name: "FK_TurnuvaTakimlari_Takimlar_TakimId",
                        column: x => x.TakimId,
                        principalTable: "Takimlar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TurnuvaTakimlari_Turnuvalar_TurnuvaId",
                        column: x => x.TurnuvaId,
                        principalTable: "Turnuvalar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Maclar_Takim1Id",
                table: "Maclar",
                column: "Takim1Id");

            migrationBuilder.CreateIndex(
                name: "IX_Maclar_Takim2Id",
                table: "Maclar",
                column: "Takim2Id");

            migrationBuilder.CreateIndex(
                name: "IX_Maclar_TurnuvaId_Tur",
                table: "Maclar",
                columns: new[] { "TurnuvaId", "Tur" });

            migrationBuilder.CreateIndex(
                name: "IX_Oyuncular_TakimId",
                table: "Oyuncular",
                column: "TakimId");

            migrationBuilder.CreateIndex(
                name: "IX_Oyunlar_Ad",
                table: "Oyunlar",
                column: "Ad",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Takimlar_OyunId_Ad",
                table: "Takimlar",
                columns: new[] { "OyunId", "Ad" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Turnuvalar_OyunId",
                table: "Turnuvalar",
                column: "OyunId");

            migrationBuilder.CreateIndex(
                name: "IX_TurnuvaTakimlari_TakimId",
                table: "TurnuvaTakimlari",
                column: "TakimId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Maclar");

            migrationBuilder.DropTable(
                name: "Oyuncular");

            migrationBuilder.DropTable(
                name: "TurnuvaTakimlari");

            migrationBuilder.DropTable(
                name: "Takimlar");

            migrationBuilder.DropTable(
                name: "Turnuvalar");

            migrationBuilder.DropTable(
                name: "Oyunlar");
        }
    }
}
