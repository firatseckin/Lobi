import os
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import matplotlib.dates as mdates
from matplotlib.patches import Patch
from datetime import date, timedelta
plt.rcParams["font.family"] = "DejaVu Sans"

AN, GEL, AI, GOR, TES = "Analiz ve tasarım", "Geliştirme", "Yapay zekâ", "Arayüz ve raporlama", "Teslim"
renk = {AN: "#8B7CF6", GEL: "#7C5CFF", AI: "#00B8F0", GOR: "#22C55E", TES: "#FFB020"}
d = lambda g: date(2026, 12, g)
isler = [
    ("Konu seçimi, gereksinimler ve plan", d(12), d(13), AN),
    ("Proje iskeleti, DevExpress, katmanlı yapı", d(13), d(13), AN),
    ("Varlık sınıfları, EF Core + SQLite, migration", d(14), d(14), GEL),
    ("Oyun / Takım / Oyuncu ekranları (CRUD)", d(15), d(16), GEL),
    ("Turnuva oluşturma ve fikstür", d(16), d(16), GEL),
    ("Maç sonuçları, puan tablosu, eleme turları", d(17), d(17), GEL),
    ("AI Spiker: Gemini ile maç özeti", d(18), d(18), AI),
    ("Lobi adı, logo, açılış ekranı, ana sayfa paneli", d(20), d(20), GOR),
    ("Eleme ağacı görseli ve PDF raporlar", d(21), d(22), GOR),
    ("Takım / oyuncu profilleri, MVP, transfer geçmişi", d(23), d(24), GEL),
    ("AI maç tahmini, Lobi endeksi, karşılaştırma", d(24), d(25), AI),
    ("Kurulum dosyası, UML / ER / GANT (ilk sürüm)", d(27), d(27), TES),
    ("Lobi 2.0 tasarımı ve planı", d(27), d(27), AN),
    ("Branşlar, canlı maç, sosyal veri modeli, testler", d(27), d(27), GEL),
    ("Kayıt, oylama, istatistik; AI duyuru", d(27), d(27), GEL),
    ("Lobi.Web: gömülü sunucu, API, tünel, QR", d(27), d(28), GEL),
    ("Telefon sayfası, Fluent kabuk ve yeni ekranlar", d(28), d(28), GOR),
    ("Örnek paketler, sahne modu, genel düzeltmeler", d(28), d(28), GEL),
    ("Belgeler, diyagramlar ve kurulum güncellemesi", d(28), d(28), TES),
    ("Proje raporu ve GitHub'a yüklenmesi", d(29), d(30), TES),
    ("Telefonlarla prova ve sunum hazırlığı", d(29), d(30), TES),
]
bugun = d(28)
fig, ax = plt.subplots(figsize=(14, 9.6), dpi=170)
for i, (ad, bas, bit, tur) in enumerate(isler):
    y = len(isler) - i
    bitti = bit < bugun
    ax.barh(y, (bit - bas).days + 1, left=mdates.date2num(bas), height=0.62,
            color=renk[tur], alpha=1 if bitti or bit == bugun else 0.45,
            edgecolor=renk[tur], linewidth=1.2, hatch=None if bitti or bit == bugun else "///")
    ax.text(-0.01, y, ad, transform=ax.get_yaxis_transform(), ha="right", va="center", fontsize=10.5, color="#2B2A40")
# kilometre taşı: sunum
y0 = 0
ax.scatter([mdates.date2num(d(31)) + 0.5], [y0], marker="D", s=140, color="#E63946", zorder=5)
ax.text(-0.01, y0, "Sunum (YM Lab 2)", transform=ax.get_yaxis_transform(), ha="right", va="center", fontsize=10.5, color="#E63946", fontweight="bold")
ax.axvline(mdates.date2num(bugun) + 0.5, color="#E63946", linestyle="--", linewidth=1.2)
ax.text(mdates.date2num(bugun) + 0.55, len(isler) + 0.75, "bugün (28 Ara)", color="#E63946", fontsize=9.5)

ax.set_yticks([])
ax.set_ylim(-0.8, len(isler) + 1.1)
ax.set_xlim(mdates.date2num(d(12)), mdates.date2num(d(31)) + 1)
ax.xaxis.set_major_locator(mdates.DayLocator())
ax.xaxis.set_major_formatter(matplotlib.ticker.FuncFormatter(lambda x, _: "" if mdates.num2date(x).month != 12 else f"{mdates.num2date(x).day}"))
for gun in range(12, 32):
    t = d(gun)
    if t.weekday() >= 5:
        ax.axvspan(mdates.date2num(t), mdates.date2num(t) + 1, color="#F1F0F7", zorder=0)
ax.set_xlabel("Aralık 2026 (gün)", fontsize=10.5, color="#2B2A40")
ax.grid(axis="x", color="#E4E2EE", linewidth=0.8)
ax.set_axisbelow(True)
for s in ["top", "right", "left"]:
    ax.spines[s].set_visible(False)
ax.set_title("GANT İş Akış Diyagramı – Lobi (YMH219 dönem projesi)", fontsize=14, color="#2B2A40", pad=14, loc="left")
lejant = [Patch(color=renk[k], label=k) for k in renk] + [Patch(facecolor="white", edgecolor="#888", hatch="///", label="planlanan")]
ax.legend(handles=lejant, loc="lower left", ncol=6, frameon=False, fontsize=9.5, bbox_to_anchor=(0, -0.13))
plt.tight_layout()
plt.savefig(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "09_gant.png"), bbox_inches="tight", facecolor="white")
