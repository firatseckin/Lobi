using System.Globalization;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Lobi.Business.Servisler;

namespace Lobi.UI.Yardimcilar;

/// <summary>Profil listelerindeki bir satır: solda rozet, ortada biçimli metin, sağda kısa bilgi.</summary>
public record ProfilSatiri(int Anahtar, Image? Rozet, string Metin, string? Sag);

/// <summary>Takım ve oyuncu profili ekranlarının ortak parçaları.</summary>
internal static class ProfilBilesenleri
{
    public const string Gri = "128,128,128";
    public const string AltinRenk = "255,193,7";
    public const string YesilRenk = "34,197,94";
    public const string KirmiziRenk = "239,68,68";

    public static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>
    /// Satırları <see cref="ProfilSatiri"/> olan, başlıksız, biçimli metinli bir liste.
    /// Satıra çift tıklanınca <paramref name="ciftTik"/> çalışır.
    /// </summary>
    public static GridControl Liste(string bosMesaj, int satirYuksekligi, int rozetGenisligi, Action<ProfilSatiri>? ciftTik, int sagGenislik = 130)
    {
        var izgara = new GridControl { Dock = DockStyle.Fill };
        var gorunum = new GridView(izgara);
        izgara.MainView = gorunum;

        gorunum.OptionsBehavior.Editable = false;
        gorunum.OptionsView.ShowColumnHeaders = false;
        gorunum.OptionsView.ShowGroupPanel = false;
        gorunum.OptionsView.ShowIndicator = false;
        gorunum.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        gorunum.OptionsSelection.EnableAppearanceFocusedCell = false;
        gorunum.FocusRectStyle = DrawFocusRectStyle.None;
        gorunum.RowHeight = satirYuksekligi;

        var resim = new RepositoryItemPictureEdit { SizeMode = PictureSizeMode.Squeeze, ShowMenu = false };
        var metin = new RepositoryItemHypertextLabel();
        var sag = new RepositoryItemHypertextLabel();
        sag.Appearance.TextOptions.HAlignment = HorzAlignment.Far;
        izgara.RepositoryItems.AddRange(new RepositoryItem[] { resim, metin, sag });

        var rozet = gorunum.Columns.AddVisible(nameof(ProfilSatiri.Rozet));
        rozet.ColumnEdit = resim;
        rozet.Width = rozetGenisligi + 14;
        rozet.OptionsColumn.FixedWidth = true;

        gorunum.Columns.AddVisible(nameof(ProfilSatiri.Metin)).ColumnEdit = metin;

        var sagSutun = gorunum.Columns.AddVisible(nameof(ProfilSatiri.Sag));
        sagSutun.ColumnEdit = sag;
        sagSutun.Width = sagGenislik;
        sagSutun.OptionsColumn.FixedWidth = true;

        gorunum.CustomDrawEmptyForeground += (_, e) =>
        {
            e.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
            e.Appearance.TextOptions.VAlignment = VertAlignment.Center;
            e.Appearance.ForeColor = Color.Gray;
            e.Appearance.DrawString(e.Cache, bosMesaj, e.Bounds);
        };

        if (ciftTik is not null)
        {
            gorunum.DoubleClick += (_, _) =>
            {
                var vurus = gorunum.CalcHitInfo(izgara.PointToClient(Control.MousePosition));
                if (vurus.InRow && gorunum.GetRow(vurus.RowHandle) is ProfilSatiri satir)
                    ciftTik(satir);
            };
        }

        // Rozeti olmayan listede rozet sütunu yer kaplamasın.
        izgara.DataSourceChanged += (_, _) =>
            rozet.Visible = izgara.DataSource is IEnumerable<ProfilSatiri> satirlar && satirlar.Any(s => s.Rozet is not null);

        return izgara;
    }

    public static GroupControl Grup(string baslik, Control icerik)
    {
        var grup = new GroupControl { Text = baslik };
        grup.AppearanceCaption.Font = new Font("Segoe UI Semibold", 10.5f);
        grup.Controls.Add(icerik);
        return grup;
    }

    /// <summary>
    /// Metni DevExpress'in HTML biçimli etiketlerine güvenle koyar. WebUtility.HtmlEncode kullanılmaz:
    /// Ü, ç, ö gibi harfleri &amp;#220; biçimine çevirir ve etiket bunları olduğu gibi gösterir.
    /// </summary>
    public static string Html(string? metin) => (metin ?? string.Empty).Replace("<", "&lt;").Replace(">", "&gt;");

    public static string Soluk(string metin) => $"<color={Gri}>{metin}</color>";

    public static string KucukSoluk(string metin) => $"<size=-1><color={Gri}>{metin}</color></size>";

    /// <summary>"Oca 2025" gibi kısa ay-yıl.</summary>
    public static string AyYil(DateTime tarih) => tarih.ToString("MMM yyyy", Turkce);

    /// <summary>İki tarih arasındaki süre: "2 yıl 3 ay", "5 ay", "12 gün".</summary>
    public static string Sure(DateTime baslangic, DateTime bitis)
    {
        if (bitis < baslangic)
            return string.Empty;

        int ay = (bitis.Year - baslangic.Year) * 12 + bitis.Month - baslangic.Month - (bitis.Day < baslangic.Day ? 1 : 0);
        if (ay < 1)
        {
            int gun = (int)(bitis.Date - baslangic.Date).TotalDays;
            return gun <= 0 ? "bugün" : $"{gun} gün";
        }

        int yil = ay / 12;
        ay %= 12;
        return (yil, ay) switch
        {
            (0, _) => $"{ay} ay",
            (_, 0) => $"{yil} yıl",
            _ => $"{yil} yıl {ay} ay"
        };
    }

    /// <summary>Maç sonucunu renkli tek harf olarak verir (G yeşil, M kırmızı, B gri).</summary>
    public static string SonucHarfi(MacSonucu sonuc) => sonuc switch
    {
        MacSonucu.Galibiyet => $"<color={YesilRenk}><b>G</b></color>",
        MacSonucu.Maglubiyet => $"<color={KirmiziRenk}><b>M</b></color>",
        MacSonucu.Beraberlik => $"<color={Gri}><b>B</b></color>",
        _ => Soluk("-")
    };

    /// <summary>Tek satırlık maç metni: "vs Rakip  2 - 1" ve altında turnuva, tur, tarih.</summary>
    public static string MacMetni(TakimMaci mac, bool takimiGoster)
    {
        string skor = mac.Canli
            ? $"<color={KirmiziRenk}><b>canlı</b></color>"
            : mac.Sonuc == MacSonucu.Oynanmadi
            ? Soluk("oynanmadı")
            : $"<color={AltinRenk}><b>{mac.Skor} - {mac.RakipSkor}</b></color>";
        string kim = takimiGoster ? $"{Html(mac.Takim.Ad)} " : string.Empty;
        string tarih = mac.Tarih is DateTime t ? $"  •  {t.ToString("dd MMM yyyy", Turkce)}" : string.Empty;
        return $"{kim}{Soluk("vs")} <b>{Html(mac.Rakip.Ad)}</b>  {skor}<br>" +
               KucukSoluk($"{Html(mac.TurnuvaAdi)}  •  {mac.TurAdi}{tarih}");
    }

    /// <summary>Oyuncu takma adından avatar için iki harflik kısaltma.</summary>
    public static string BasHarfler(string nick)
    {
        var harfler = nick.Where(char.IsLetterOrDigit).Take(2).ToArray();
        return harfler.Length == 0 ? "?" : new string(harfler).ToUpperInvariant(); // "Ni" -> "NI", "Nİ" değil
    }
}

/// <summary>
/// Son maçların sonuçlarını renkli yuvarlak rozetler olarak çizen küçük şerit (soldan sağa eskiden yeniye).
/// Ölçüler ekran ölçeğine göre büyür; yazı da ölçülerek yerleştirilir.
/// </summary>
internal sealed class FormSeridi : Control
{
    private static readonly Font Yazi = new("Segoe UI Semibold", 9f);
    private IReadOnlyList<MacSonucu> _sonuclar = Array.Empty<MacSonucu>();

    public FormSeridi()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        BoyutuAyarla();
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public IReadOnlyList<MacSonucu> Sonuclar
    {
        get => _sonuclar;
        set
        {
            _sonuclar = value;
            BoyutuAyarla();
            Invalidate();
        }
    }

    private float Olcek => DeviceDpi / 96f;

    private int Cap => (int)Math.Round(24 * Olcek);

    private int Bosluk => (int)Math.Round(6 * Olcek);

    private string Etiket => _sonuclar.Count == 0 ? "Henüz maç yok" : "Son maçlar";

    private int EtiketGenisligi => TextRenderer.MeasureText(Etiket, Yazi).Width + (int)(10 * Olcek);

    private void BoyutuAyarla() =>
        Size = new Size(EtiketGenisligi + _sonuclar.Count * (Cap + Bosluk), Cap + 2);

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        BoyutuAyarla();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        TextRenderer.DrawText(g, Etiket, Yazi, new Rectangle(0, 0, EtiketGenisligi, Cap + 2), Color.Gray,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

        int x = EtiketGenisligi;
        foreach (var sonuc in _sonuclar)
        {
            var (renk, harf) = sonuc switch
            {
                MacSonucu.Galibiyet => (MarkaRenkleri.Yesil, "G"),
                MacSonucu.Maglubiyet => (Color.FromArgb(239, 68, 68), "M"),
                _ => (Color.FromArgb(120, 128, 136), "B")
            };
            var alan = new Rectangle(x, 1, Cap, Cap);
            using (var firca = new SolidBrush(renk))
                g.FillEllipse(firca, alan);
            TextRenderer.DrawText(g, harf, Yazi, alan, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            x += Cap + Bosluk;
        }
    }
}
