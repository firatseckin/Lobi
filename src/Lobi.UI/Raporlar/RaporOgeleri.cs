using DevExpress.Drawing;
using DevExpress.Drawing.Printing;
using DevExpress.XtraPrinting;
using DevExpress.XtraPrinting.Drawing;
using DevExpress.XtraReports.UI;
using Lobi.UI.Yardimcilar;

namespace Lobi.UI.Raporlar;

/// <summary>
/// Raporlarda ortak kullanılan parçalar: sayfa ayarı, logolu başlık, bölüm başlığı, tablo ve sayfa altı.
/// Ölçüler yüzde bir inç cinsindendir (A4, 40 birim kenar boşluğu → 747 birim kullanılabilir genişlik).
/// </summary>
internal static class RaporOgeleri
{
    public const float Genislik = 747f;

    public static readonly Color Mor = MarkaRenkleri.Mor;
    public static readonly Color Koyu = Color.FromArgb(30, 30, 40);
    public static readonly Color Gri = Color.FromArgb(120, 120, 135);
    public static readonly Color AcikZemin = Color.FromArgb(246, 245, 252);
    public static readonly Color Cizgi = Color.FromArgb(222, 220, 235);
    public static readonly Color Altin = Color.FromArgb(214, 150, 0);

    public static DXFont Yazi(float boyut, bool kalin = false) =>
        new("Segoe UI", boyut, kalin ? DXFontStyle.Bold : DXFontStyle.Regular);

    /// <summary>A4, dar kenar boşlukları, başlık ve sayfa altı bantları. Bölümler başlık bandının alt bantlarına eklenir.</summary>
    public static ReportHeaderBand SayfayiHazirla(XtraReport rapor, string belgeAdi)
    {
        rapor.PaperKind = DXPaperKind.A4;
        rapor.Margins = new DXMargins(40, 40, 40, 70);
        rapor.DisplayName = belgeAdi;
        rapor.Font = Yazi(9);

        var baslik = new ReportHeaderBand { HeightF = 0 };
        rapor.Bands.AddRange(new Band[]
        {
            new TopMarginBand { HeightF = 40 },
            baslik,
            new DetailBand { HeightF = 0 },
            SayfaAlti(),
            // Alt boşluk biraz geniş: deneme sürümünün sayfa altına bastığı uyarı, sayfa altı yazısının üstüne binmesin
            new BottomMarginBand { HeightF = 70 }
        });
        return baslik;
    }

    /// <summary>Logo, küçük üst başlık, büyük başlık ve gri alt satır.</summary>
    public static float BaslikEkle(Band bant, string ustBaslik, string baslik, string altBaslik)
    {
        bant.Controls.Add(new XRPictureBox
        {
            ImageSource = new ImageSource(Gorseller.Logo),
            Sizing = ImageSizeMode.ZoomImage,
            BoundsF = new RectangleF(0, 0, 54, 54)
        });
        bant.Controls.Add(Etiket(ustBaslik.ToUpper(new System.Globalization.CultureInfo("tr-TR")), 66, 0, Genislik - 66, 16, Yazi(8, true), Mor));
        bant.Controls.Add(Etiket(baslik, 66, 14, Genislik - 66, 30, Yazi(17, true), Koyu));
        bant.Controls.Add(Etiket(altBaslik, 66, 42, Genislik - 66, 16, Yazi(9), Gri));
        bant.Controls.Add(new XRLine { BoundsF = new RectangleF(0, 66, Genislik, 4), ForeColor = Mor, LineWidth = 2 });
        return 80;
    }

    /// <summary>Mor kenar çubuklu bölüm başlığı; bir sonraki boş y konumunu döndürür.</summary>
    public static float BolumBasligi(Band bant, string metin, float y)
    {
        bant.Controls.Add(new XRPanel { BoundsF = new RectangleF(0, y + 3, 4, 18), BackColor = Mor, Borders = BorderSide.None });
        bant.Controls.Add(Etiket(metin, 12, y, Genislik - 12, 24, Yazi(12.5f, true), Koyu));
        return y + 30;
    }

    public static XRLabel Etiket(string metin, float x, float y, float w, float h, DXFont yazi, Color? renk = null, bool cokSatir = false)
    {
        var etiket = new XRLabel
        {
            Text = metin,
            BoundsF = new RectangleF(x, y, w, h),
            Font = yazi,
            ForeColor = renk ?? Koyu,
            Padding = new PaddingInfo(0, 0, 0, 0),
            Borders = BorderSide.None, // panelin çerçevesini devralmasın
            TextAlignment = TextAlignment.TopLeft,
            CanGrow = cokSatir,
            Multiline = cokSatir,
            WordWrap = cokSatir
        };
        return etiket;
    }

    /// <summary>
    /// Başlık satırı mor, satırları açık-koyu sırayla boyanan tablo. <paramref name="hizalar"/> verilmezse tüm sütunlar sola yaslıdır.
    /// <paramref name="araBasliklar"/> içindeki satır sıraları tam genişlikte ara başlık olarak çizilir (örn. "3. Hafta").
    /// </summary>
    public static XRTable Tablo(float y, float[] genislikler, string[] basliklar, IReadOnlyList<string[]> satirlar,
        TextAlignment[]? hizalar = null, ISet<int>? araBasliklar = null, ISet<int>? kalinSatirlar = null, bool baslikSatiri = true)
    {
        var tablo = new XRTable
        {
            LocationF = new PointF(0, y),
            WidthF = genislikler.Sum(),
            Borders = BorderSide.Bottom,
            BorderColor = Cizgi,
            Font = Yazi(9)
        };
        tablo.BeginInit();

        if (baslikSatiri)
            tablo.Rows.Add(Satir(basliklar, genislikler, hizalar, 22, Mor, Color.White, Yazi(9, true)));
        for (int i = 0; i < satirlar.Count; i++)
        {
            if (araBasliklar?.Contains(i) == true)
            {
                var ara = new XRTableRow { HeightF = 22 };
                ara.Cells.Add(new XRTableCell
                {
                    Text = satirlar[i][0],
                    WidthF = genislikler.Sum(),
                    BackColor = Color.FromArgb(234, 230, 252),
                    ForeColor = Mor,
                    Font = Yazi(9, true),
                    Padding = new PaddingInfo(6, 6, 2, 2),
                    TextAlignment = TextAlignment.MiddleLeft
                });
                tablo.Rows.Add(ara);
                continue;
            }

            var zemin = i % 2 == 0 ? Color.White : AcikZemin;
            var yazi = kalinSatirlar?.Contains(i) == true ? Yazi(9, true) : Yazi(9);
            tablo.Rows.Add(Satir(satirlar[i], genislikler, hizalar, 20, zemin, Koyu, yazi));
        }

        tablo.EndInit();
        return tablo;
    }

    private static XRTableRow Satir(string[] hucreler, float[] genislikler, TextAlignment[]? hizalar, float yukseklik,
        Color zemin, Color yaziRengi, DXFont yazi)
    {
        var satir = new XRTableRow { HeightF = yukseklik };
        for (int i = 0; i < genislikler.Length; i++)
        {
            satir.Cells.Add(new XRTableCell
            {
                Text = i < hucreler.Length ? hucreler[i] : string.Empty,
                WidthF = genislikler[i],
                BackColor = zemin,
                ForeColor = yaziRengi,
                Font = yazi,
                Padding = new PaddingInfo(6, 6, 2, 2),
                TextAlignment = hizalar?[i] ?? TextAlignment.MiddleLeft,
                CanGrow = true,
                WordWrap = true
            });
        }

        return satir;
    }

    private static PageFooterBand SayfaAlti()
    {
        var alt = new PageFooterBand { HeightF = 26 };
        alt.Controls.Add(new XRLine { BoundsF = new RectangleF(0, 0, Genislik, 2), ForeColor = Cizgi });
        alt.Controls.Add(Etiket($"Lobi • E-Spor Turnuva Yönetim Sistemi • {DateTime.Now:dd.MM.yyyy HH:mm}", 0, 6, 500, 16, Yazi(8), Gri));
        alt.Controls.Add(new XRPageInfo
        {
            BoundsF = new RectangleF(Genislik - 150, 6, 150, 16),
            PageInfo = PageInfo.NumberOfTotal,
            TextFormatString = "Sayfa {0} / {1}",
            TextAlignment = TextAlignment.TopRight,
            Font = Yazi(8),
            ForeColor = Gri
        });
        return alt;
    }
}
