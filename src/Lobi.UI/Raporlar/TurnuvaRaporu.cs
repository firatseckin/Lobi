using System.Globalization;
using DevExpress.XtraPrinting;
using DevExpress.XtraPrinting.Drawing;
using DevExpress.XtraReports.UI;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using static Lobi.UI.Raporlar.RaporOgeleri;

namespace Lobi.UI.Raporlar;

/// <summary>
/// Bir turnuvanın PDF raporu: turnuva bilgileri ve şampiyon, katılımcılar, puan tablosu (lig) ya da eleme ağacı,
/// tura göre gruplanmış fikstür ve sonuçlar, isteğe bağlı olarak AI Spiker maç özetleri.
/// </summary>
public class TurnuvaRaporu : XtraReport
{
    private static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");

    /// <param name="turnuva">Oyunu, katılımcıları (takımlarıyla) ve maçları (iki takımıyla) yüklü turnuva.</param>
    /// <param name="kadrolar">Takım Id'sine göre oyuncular; katılımcı tablosundaki kadro sütunu için.</param>
    public TurnuvaRaporu(Turnuva turnuva, IReadOnlyDictionary<int, IReadOnlyList<Oyuncu>> kadrolar, bool aiOzetleri)
    {
        var baslikBandi = SayfayiHazirla(this, $"{turnuva.Ad} - Turnuva Raporu");

        var puanDurumu = turnuva is LigTurnuvasi lig
            ? lig.PuanDurumuHesapla(lig.Katilimcilar.Select(k => k.Takim), lig.Maclar)
            : null;
        var sampiyon = MacServisi.Sampiyon(turnuva, puanDurumu);

        BilgiBolumu(baslikBandi, turnuva, sampiyon);
        Bolum(baslikBandi, b => KatilimciBolumu(b, turnuva, kadrolar));

        if (puanDurumu is not null)
            Bolum(baslikBandi, b => PuanBolumu(b, puanDurumu));
        else if (turnuva is ElemeTurnuvasi eleme)
            Bolum(baslikBandi, b => AgacBolumu(b, eleme));

        FiksturBolumleri(baslikBandi, turnuva);

        if (aiOzetleri && turnuva.Maclar.Any(m => m.AiOzet is not null))
            Bolum(baslikBandi, b => OzetBolumu(b, turnuva));
    }

    /// <summary>Başlık bandına yeni bir alt bant ekler; içeriği dolduran işlev bandın yüksekliğini döndürür.</summary>
    private static void Bolum(ReportHeaderBand baslik, Func<SubBand, float> doldur)
    {
        var bant = new SubBand();
        bant.HeightF = doldur(bant);
        baslik.SubBands.Add(bant);
    }

    private static void BilgiBolumu(ReportHeaderBand bant, Turnuva t, Takim? sampiyon)
    {
        float y = BaslikEkle(bant, "Turnuva raporu", t.Ad, $"{t.Oyun.Ad}  •  {t.FormatAdi}  •  {Metinler.Durum(t.Durum)}");

        int oynanan = t.Maclar.Count(m => m.Durum == MacDurumu.Oynandi);
        var bilgiler = new[]
        {
            new[] { "Oyun", t.Oyun.Ad, "Başlangıç", t.BaslangicTarihi.ToString("dd MMMM yyyy", Turkce) },
            new[] { "Format", t.FormatAdi, "Ödül havuzu", t.OdulHavuzu > 0 ? t.OdulHavuzu.ToString("#,##0", Turkce) + " TL" : "-" },
            new[] { "Takım sayısı", t.Katilimcilar.Count.ToString(), "Oynanan maç", $"{oynanan} / {t.Maclar.Count}" }
        };
        float[] g = { 110, 263, 110, 264 };
        var tablo = Tablo(y, g, Array.Empty<string>(), bilgiler, baslikSatiri: false);
        foreach (XRTableRow satir in tablo.Rows)
        {
            satir.Cells[0].Font = Yazi(9, true);
            satir.Cells[2].Font = Yazi(9, true);
            satir.Cells[0].ForeColor = satir.Cells[2].ForeColor = Gri;
        }
        bant.Controls.Add(tablo);
        y += tablo.HeightF + 14;

        if (sampiyon is not null)
        {
            var kutu = new XRPanel
            {
                BoundsF = new RectangleF(0, y, Genislik, 54),
                BackColor = Color.FromArgb(255, 247, 225),
                BorderColor = Altin,
                Borders = BorderSide.All,
                BorderWidth = 1.5f
            };
            kutu.Controls.Add(new XRPictureBox
            {
                ImageSource = new ImageSource(RozetCizici.TakimLogosu(sampiyon, 152)), // baskıda keskin kalsın diye 4 kat
                Sizing = ImageSizeMode.ZoomImage,
                BoundsF = new RectangleF(12, 8, 58, 38),
                Borders = BorderSide.None
            });
            kutu.Controls.Add(Etiket("ŞAMPİYON", 82, 8, 300, 14, Yazi(8, true), Altin));
            kutu.Controls.Add(Etiket(sampiyon.Ad, 82, 22, Genislik - 100, 26, Yazi(15, true), Koyu));
            bant.Controls.Add(kutu);
            y += 54 + 14;
        }

        bant.HeightF = y;
    }

    private static float KatilimciBolumu(SubBand bant, Turnuva t, IReadOnlyDictionary<int, IReadOnlyList<Oyuncu>> kadrolar)
    {
        float y = BolumBasligi(bant, "Katılımcılar", 6);
        var satirlar = t.Katilimcilar.OrderBy(k => k.Sira).Select(k => new[]
        {
            k.Sira.ToString(),
            k.Takim.Ad,
            k.Takim.Kisaltma,
            kadrolar.TryGetValue(k.TakimId, out var oyuncular) && oyuncular.Count > 0
                ? string.Join(", ", oyuncular.Select(o => o.Rol is null ? o.Nick : $"{o.Nick} ({o.Rol})"))
                : "-"
        }).ToList();

        var tablo = Tablo(y, new float[] { 34, 180, 60, 473 }, new[] { "#", "Takım", "Kısa", "Kadro" }, satirlar,
            new[] { TextAlignment.MiddleCenter, TextAlignment.MiddleLeft, TextAlignment.MiddleCenter, TextAlignment.MiddleLeft });
        bant.Controls.Add(tablo);
        return y + tablo.HeightF + 10;
    }

    private static float PuanBolumu(SubBand bant, IReadOnlyList<PuanSatiri> tablo)
    {
        float y = BolumBasligi(bant, "Puan tablosu", 6);
        var satirlar = tablo.Select(s => new[]
        {
            s.Sira.ToString(), s.TakimAdi, s.Oynanan.ToString(), s.Galibiyet.ToString(), s.Beraberlik.ToString(),
            s.Maglubiyet.ToString(), s.Atilan.ToString(), s.Yenilen.ToString(), s.Averaj.ToString("+0;-0;0"), s.Puan.ToString()
        }).ToList();
        var orta = TextAlignment.MiddleCenter;
        var xr = Tablo(y, new float[] { 34, 273, 55, 55, 55, 55, 55, 55, 55, 55 },
            new[] { "#", "Takım", "O", "G", "B", "M", "A", "Y", "Av", "P" }, satirlar,
            new[] { orta, TextAlignment.MiddleLeft, orta, orta, orta, orta, orta, orta, orta, orta },
            kalinSatirlar: tablo.Count > 0 && tablo[0].Oynanan > 0 ? new HashSet<int> { 0 } : null);
        bant.Controls.Add(xr);
        y += xr.HeightF + 6;
        bant.Controls.Add(Etiket("O: oynanan, G/B/M: galibiyet/beraberlik/mağlubiyet, A/Y: alınan/verilen harita ya da raunt, Av: averaj, P: puan",
            0, y, Genislik, 14, Yazi(7.5f), Gri));
        return y + 24;
    }

    private static float AgacBolumu(SubBand bant, ElemeTurnuvasi eleme)
    {
        float y = BolumBasligi(bant, "Eleme ağacı", 6);
        var boyut = ElemeAgaciCizici.Boyut(eleme.Katilimcilar.Count);
        float oran = Math.Min(1f, Genislik / boyut.Width);
        float yukseklik = boyut.Height * oran;
        bant.Controls.Add(new XRPictureBox
        {
            ImageSource = new ImageSource(ElemeAgaciCizici.Resim(eleme)),
            Sizing = ImageSizeMode.ZoomImage,
            BoundsF = new RectangleF(0, y, Genislik, yukseklik)
        });
        return y + yukseklik + 10;
    }

    /// <summary>
    /// Fikstürü tur tur ayrı alt bantlara koyar. Her bant bir arada tutulur; böylece bir turun maçları
    /// iki sayfaya bölünmez, sığmayan tur başlığıyla birlikte sonraki sayfaya geçer.
    /// </summary>
    private static void FiksturBolumleri(ReportHeaderBand baslik, Turnuva t)
    {
        var genislikler = new float[] { 60, 230, 70, 230, 157 };
        var basliklar = new[] { "Saat", "Takım 1", "Skor", "Takım 2", "Durum" };
        var orta = TextAlignment.MiddleCenter;
        var hizalar = new[] { orta, TextAlignment.MiddleRight, orta, TextAlignment.MiddleLeft, TextAlignment.MiddleLeft };
        bool ilkTur = true;

        foreach (var tur in t.Maclar.GroupBy(m => m.Tur).OrderBy(g => g.Key))
        {
            var satirlar = new List<string[]>
            {
                new[] { $"{t.TurAdi(tur.Key)}  •  {tur.First().Tarih?.ToString("dd MMMM dddd", Turkce)}" }
            };
            foreach (var mac in tur.OrderBy(m => m.EslesmeNo))
            {
                bool oynandi = mac.Durum == MacDurumu.Oynandi;
                satirlar.Add(new[]
                {
                    mac.Tarih?.ToString("HH:mm") ?? "-",
                    mac.Takim1.Ad,
                    oynandi ? $"{mac.Skor1} - {mac.Skor2}" : "vs",
                    mac.Takim2.Ad,
                    !oynandi ? Metinler.Durum(mac.Durum) : mac.Skor1 == mac.Skor2 ? "Berabere" : $"Kazanan: {(mac.Skor1 > mac.Skor2 ? mac.Takim1.Kisaltma : mac.Takim2.Kisaltma)}"
                });
            }

            bool baslikli = ilkTur;
            var bant = new SubBand { KeepTogether = true };
            float y = baslikli ? BolumBasligi(bant, "Fikstür ve sonuçlar", 6) : 0;
            var tablo = Tablo(y, genislikler, basliklar, satirlar, hizalar, new HashSet<int> { 0 }, baslikSatiri: baslikli);
            bant.Controls.Add(tablo);
            bant.HeightF = y + tablo.HeightF;
            baslik.SubBands.Add(bant);
            ilkTur = false;
        }

        // Bölümün altındaki boşluk
        baslik.SubBands.Add(new SubBand { HeightF = 10 });
    }

    private static float OzetBolumu(SubBand bant, Turnuva t)
    {
        float y = BolumBasligi(bant, "AI Spiker maç özetleri", 6);
        foreach (var mac in t.Maclar.Where(m => m.AiOzet is not null).OrderBy(m => m.Tur).ThenBy(m => m.EslesmeNo))
        {
            bant.Controls.Add(Etiket($"{t.TurAdi(mac.Tur)}  •  {mac.Takim1.Ad} {mac.Skor1} - {mac.Skor2} {mac.Takim2.Ad}",
                0, y, Genislik, 18, Yazi(9.5f, true), Mor));
            var metin = Etiket(mac.AiOzet!, 0, y + 18, Genislik, 30, Yazi(9), Koyu, cokSatir: true);
            bant.Controls.Add(metin);
            // Metin uzunluğuna göre kabaca yükseklik ayrılır; CanGrow taşan satırları zaten büyütür.
            float tahmini = Math.Max(30, (float)Math.Ceiling(mac.AiOzet!.Length / 120.0) * 14 + 4);
            metin.HeightF = tahmini;
            y += 18 + tahmini + 10;
        }

        bant.Controls.Add(Etiket("Özetler Google Gemini ile üretilmiştir.", 0, y, Genislik, 14, Yazi(7.5f), Gri));
        return y + 22;
    }
}
