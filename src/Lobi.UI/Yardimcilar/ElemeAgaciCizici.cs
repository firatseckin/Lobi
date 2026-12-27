using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Lobi.Business.Servisler;
using Lobi.Entities;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Eleme turnuvasının ağacını çizer: her tur bir sütun, her maç iki satırlı bir kutu, kutular çizgilerle
/// bir sonraki turdaki maça bağlanır, en sağda şampiyon kutusu. Henüz oluşmamış maçlar "Kazanan bekleniyor"
/// olarak gösterilir. Aynı kod hem ekrandaki kontrolde hem PDF rapordaki resimde kullanılır.
/// </summary>
public static class ElemeAgaciCizici
{
    private const int KutuGenisligi = 230;
    private const int KutuYuksekligi = 64;
    private const int SutunAraligi = 64;
    private const int SatirAraligi = 26;
    private const int UstBosluk = 52;
    private const int Kenar = 18;
    private const int SampiyonGenisligi = 210;
    private const int RozetBoyutu = 22;

    // Yazı boyutları piksel cinsinden: kutular da piksel olduğu için ekranın DPI'ı ya da resmin
    // çözünürlüğü ne olursa olsun yazı kutuya göre hep aynı oranda kalır.
    private static readonly Font BaslikYazisi = Yazi("Segoe UI Semibold", 14f);
    private static readonly Font TarihYazisi = Yazi("Segoe UI", 11.5f);
    private static readonly Font TakimYazisi = Yazi("Segoe UI", 12.5f);
    private static readonly Font KazananYazisi = Yazi("Segoe UI Semibold", 12.5f);
    private static readonly Font SkorYazisi = Yazi("Segoe UI Semibold", 12.5f);
    private static readonly Font BekleniyorYazisi = Yazi("Segoe UI", 12f, FontStyle.Italic);
    private static readonly Font SampiyonEtiketi = Yazi("Segoe UI Semibold", 11.5f);
    private static readonly Font SampiyonYazisi = Yazi("Segoe UI Semibold", 16f);

    private static Font Yazi(string aile, float piksel, FontStyle stil = FontStyle.Regular) =>
        new(aile, piksel, stil, GraphicsUnit.Pixel);

    /// <summary>Ağacın tamamını çizmek için gereken alan.</summary>
    public static Size Boyut(int takimSayisi)
    {
        int turSayisi = TurSayisi(takimSayisi);
        int ilkTurMaci = Math.Max(1, takimSayisi / 2);
        return new Size(
            2 * Kenar + turSayisi * (KutuGenisligi + SutunAraligi) + SampiyonGenisligi,
            2 * Kenar + UstBosluk + ilkTurMaci * (KutuYuksekligi + SatirAraligi) - SatirAraligi);
    }

    /// <summary>PDF rapor için ağacın resmi (yüksek çözünürlük, beyaz zemin).</summary>
    public static Bitmap Resim(ElemeTurnuvasi turnuva, float olcek = 2f)
    {
        var boyut = Boyut(turnuva.Katilimcilar.Count);
        var resim = new Bitmap((int)(boyut.Width * olcek), (int)(boyut.Height * olcek));
        resim.SetResolution(96 * olcek, 96 * olcek);
        using var g = Graphics.FromImage(resim);
        g.ScaleTransform(olcek, olcek);
        Ciz(g, Point.Empty, turnuva, AgacRenkleri.Baski);
        return resim;
    }

    /// <summary>Ağacı verilen noktadan başlayarak çizer; çizilen maç kutularını döndürür.</summary>
    public static IReadOnlyList<AgacKutusu> Ciz(Graphics g, Point baslangic, ElemeTurnuvasi turnuva, AgacRenkleri renk)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        var boyut = Boyut(turnuva.Katilimcilar.Count);
        using (var zemin = new SolidBrush(renk.Zemin))
            g.FillRectangle(zemin, new Rectangle(baslangic, boyut));

        // Kayıtla kurulan turnuvada takımlar onaylanana kadar fikstür yoktur; katılımcı sayısı da 0, 1 ya da 3 olabilir.
        if (turnuva.Maclar.Count == 0)
        {
            using var soluk = new SolidBrush(renk.SolukYazi);
            using var orta = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("Eleme ağacı, fikstür oluşturulunca burada görünür.", TakimYazisi, soluk, new Rectangle(baslangic, boyut), orta);
            return Array.Empty<AgacKutusu>();
        }

        int takimSayisi = turnuva.Katilimcilar.Count;
        int turSayisi = TurSayisi(takimSayisi);
        var maclar = turnuva.Maclar.ToDictionary(m => (m.Tur, m.EslesmeNo));
        var kutular = new List<AgacKutusu>();

        // Her turdaki maçların dikey merkezleri: ilk tur eşit aralıklı, sonrakiler iki besleyen maçın ortası.
        var merkezler = new float[turSayisi + 1][];
        int ust = baslangic.Y + Kenar + UstBosluk;
        merkezler[1] = Enumerable.Range(0, takimSayisi / 2)
            .Select(i => ust + i * (KutuYuksekligi + SatirAraligi) + KutuYuksekligi / 2f)
            .ToArray();
        for (int tur = 2; tur <= turSayisi; tur++)
        {
            var onceki = merkezler[tur - 1];
            merkezler[tur] = Enumerable.Range(0, onceki.Length / 2).Select(i => (onceki[2 * i] + onceki[2 * i + 1]) / 2f).ToArray();
        }

        for (int tur = 1; tur <= turSayisi; tur++)
        {
            int x = baslangic.X + Kenar + (tur - 1) * (KutuGenisligi + SutunAraligi);
            TurBasligiCiz(g, turnuva, tur, x, baslangic.Y + Kenar, renk);

            for (int i = 0; i < merkezler[tur].Length; i++)
            {
                float cy = merkezler[tur][i];
                var alan = new Rectangle(x, (int)(cy - KutuYuksekligi / 2f), KutuGenisligi, KutuYuksekligi);
                maclar.TryGetValue((tur, i + 1), out var mac);

                // Bir sonraki tura (ya da şampiyon kutusuna) bağlantı çizgisi.
                float hedefY = tur < turSayisi ? merkezler[tur + 1][i / 2] : cy;
                BaglantiCiz(g, alan.Right, cy, alan.Right + SutunAraligi, hedefY, mac?.Durum == MacDurumu.Oynandi, renk);

                KutuCiz(g, alan, mac, renk);
                kutular.Add(new AgacKutusu(alan, mac?.Id));
            }
        }

        // Şampiyon kutusu.
        int sx = baslangic.X + Kenar + turSayisi * (KutuGenisligi + SutunAraligi);
        float fy = merkezler[turSayisi][0];
        var final = maclar.GetValueOrDefault((turSayisi, 1));
        var sampiyon = final?.Durum == MacDurumu.Oynandi ? final.Kazanan : null;
        SampiyonCiz(g, new Rectangle(sx, (int)(fy - 42), SampiyonGenisligi, 84), sampiyon, renk);

        return kutular;
    }

    private static int TurSayisi(int takimSayisi) => Math.Max(1, (int)Math.Round(Math.Log2(Math.Max(2, takimSayisi))));

    private static void TurBasligiCiz(Graphics g, ElemeTurnuvasi turnuva, int tur, int x, int y, AgacRenkleri renk)
    {
        DateTime? tarih = turnuva.Maclar.Where(m => m.Tur == tur).Select(m => m.Tarih).FirstOrDefault()
                          ?? TurnuvaServisi.MacTarihi(turnuva, tur);
        using var yazi = new SolidBrush(renk.Yazi);
        using var soluk = new SolidBrush(renk.SolukYazi);
        g.DrawString(turnuva.TurAdi(tur), BaslikYazisi, yazi, x, y);
        g.DrawString($"{tarih:dd MMMM dddd, HH:mm}", TarihYazisi, soluk, x, y + 20);
    }

    private static void BaglantiCiz(Graphics g, float x1, float y1, float x2, float y2, bool oynandi, AgacRenkleri renk)
    {
        using var kalem = new Pen(oynandi ? renk.Vurgu : renk.Cizgi, oynandi ? 2.2f : 1.5f);
        float orta = (x1 + x2) / 2f;
        g.DrawLines(kalem, new[] { new PointF(x1, y1), new PointF(orta, y1), new PointF(orta, y2), new PointF(x2, y2) });
    }

    private static void KutuCiz(Graphics g, Rectangle alan, Mac? mac, AgacRenkleri renk)
    {
        bool oynandi = mac?.Durum == MacDurumu.Oynandi;
        bool canli = mac?.Durum == MacDurumu.Canli;
        using (var yol = YuvarlakKose(alan, 8))
        {
            using (var firca = new SolidBrush(renk.Kutu))
                g.FillPath(firca, yol);
            using var kalem = new Pen(
                canli ? TasarimRenkleri.Acik.Canli : oynandi ? AgacRenkleri.Karistir(renk.Cerceve, renk.Vurgu, 0.6f) : renk.Cerceve,
                canli ? 2f : oynandi ? 1.5f : 1f);
            g.DrawPath(kalem, yol);
        }

        int ortaY = alan.Y + alan.Height / 2;
        using (var kalem = new Pen(renk.Cerceve))
            g.DrawLine(kalem, alan.X + 8, ortaY, alan.Right - 8, ortaY);

        var ust = new Rectangle(alan.X, alan.Y, alan.Width, alan.Height / 2);
        var alt = new Rectangle(alan.X, ortaY, alan.Width, alan.Height - alan.Height / 2);
        if (mac is null)
        {
            BekleniyorCiz(g, ust, renk);
            BekleniyorCiz(g, alt, renk);
            return;
        }

        int? kazanan = !oynandi ? null : mac.Skor1 > mac.Skor2 ? 1 : 2;
        // Canlı maçta iki satırda da o anki skor durur, henüz kazanan yoktur.
        TakimSatiriCiz(g, ust, mac.Takim1, canli ? mac.CanliSkor.Skor1 : mac.Skor1, oynandi, kazanan == 1, renk);
        TakimSatiriCiz(g, alt, mac.Takim2, canli ? mac.CanliSkor.Skor2 : mac.Skor2, oynandi, kazanan == 2, renk);
    }

    private static void TakimSatiriCiz(Graphics g, Rectangle satir, Takim takim, int? skor, bool oynandi, bool kazandi, AgacRenkleri renk)
    {
        int rozetGenisligi = RozetCizici.Genislik(RozetBoyutu);
        RozetCizici.TakimCiz(g, takim, new RectangleF(satir.X + 8, satir.Y + (satir.Height - RozetBoyutu) / 2f, rozetGenisligi, RozetBoyutu));
        int yaziX = satir.X + 8 + rozetGenisligi + 6;

        bool kaybetti = oynandi && !kazandi;
        using var firca = new SolidBrush(kaybetti ? renk.SolukYazi : renk.Yazi);
        var yaziAlani = new RectangleF(yaziX, satir.Y, satir.Right - 44 - yaziX, satir.Height);
        using var bicim = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(takim.Ad, kazandi ? KazananYazisi : TakimYazisi, firca, yaziAlani, bicim);

        if (skor is null)
            return;

        var skorAlani = new Rectangle(satir.Right - 40, satir.Y + (satir.Height - 22) / 2, 32, 22);
        using (var yol = YuvarlakKose(skorAlani, 5))
        using (var zemin = new SolidBrush(kazandi ? renk.Vurgu : AgacRenkleri.Karistir(renk.Kutu, renk.Yazi, 0.10f)))
            g.FillPath(zemin, yol);
        using var skorYazisi = new SolidBrush(kazandi ? Color.White : oynandi ? renk.SolukYazi : renk.Yazi);
        using var orta = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(skor.ToString(), SkorYazisi, skorYazisi, skorAlani, orta);
    }

    private static void BekleniyorCiz(Graphics g, Rectangle satir, AgacRenkleri renk)
    {
        using var firca = new SolidBrush(renk.SolukYazi);
        using var bicim = new StringFormat { LineAlignment = StringAlignment.Center };
        g.DrawString("Kazanan bekleniyor", BekleniyorYazisi, firca, new RectangleF(satir.X + 12, satir.Y, satir.Width - 16, satir.Height), bicim);
    }

    private static void SampiyonCiz(Graphics g, Rectangle alan, Takim? sampiyon, AgacRenkleri renk)
    {
        using var yol = YuvarlakKose(alan, 12);
        if (sampiyon is null)
        {
            using var kalem = new Pen(renk.Cizgi, 1.5f) { DashStyle = DashStyle.Dash };
            g.DrawPath(kalem, yol);
            using var soluk = new SolidBrush(renk.SolukYazi);
            using var orta = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("Şampiyon\nbelli olacak", BekleniyorYazisi, soluk, alan, orta);
            return;
        }

        using (var firca = new LinearGradientBrush(alan, AgacRenkleri.Karistir(renk.Kutu, renk.Altin, 0.28f), renk.Kutu, LinearGradientMode.Vertical))
            g.FillPath(firca, yol);
        using (var kalem = new Pen(renk.Altin, 2f))
            g.DrawPath(kalem, yol);

        using var altin = new SolidBrush(renk.Altin);
        using var yazi = new SolidBrush(renk.Yazi);
        g.DrawString("ŞAMPİYON", SampiyonEtiketi, altin, alan.X + 14, alan.Y + 10);
        int rozetGenisligi = RozetCizici.Genislik(34);
        RozetCizici.TakimCiz(g, sampiyon, new RectangleF(alan.X + 14, alan.Y + 34, rozetGenisligi, 34));
        int yaziX = alan.X + 14 + rozetGenisligi + 8;
        using var bicim = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisWord };
        g.DrawString(sampiyon.Ad, SampiyonYazisi, yazi, new RectangleF(yaziX, alan.Y + 30, alan.Right - 8 - yaziX, 42), bicim);
    }

    private static GraphicsPath YuvarlakKose(Rectangle r, int yaricap)
    {
        int d = yaricap * 2;
        var yol = new GraphicsPath();
        yol.AddArc(r.X, r.Y, d, d, 180, 90);
        yol.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        yol.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        yol.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        yol.CloseFigure();
        return yol;
    }
}
