using System.ComponentModel;
using System.Drawing.Drawing2D;
using DevExpress.Data;
using DevExpress.Utils;
using DevExpress.Utils.Drawing;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Base;
using DevExpress.XtraGrid.Views.Grid;
using Lobi.Business.Servisler;
using Lobi.Entities;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Krallık tablosunun ekrana hazır bir satırı. Harita oranında satır takımın kendisidir: <paramref name="OyuncuId"/> null olur.
/// </summary>
/// <param name="Deger">Sıralamayı belirleyen değerin metni ("10", "1.24", "%71").</param>
/// <param name="Oran">Değerin birincininkine oranı (0-1); satırdaki çubuğun uzunluğu.</param>
/// <param name="Ozet">Birincinin kartındaki cümle ("4 maçta 10 gol, 4 asist").</param>
/// <param name="KisaOzet">İkinci ve üçüncünün kartındaki kısa bilgi ("2 asist").</param>
/// <param name="Sutunlar">Tablonun sağındaki sayılar; ilki <paramref name="Deger"/>'dir.</param>
internal sealed record KralSatiri(
    int Sira, int? OyuncuId, string Ad, Takim Takim, string Deger, double Oran, string Ozet, string KisaOzet,
    IReadOnlyList<string> Sutunlar);

/// <summary>Krallık tablolarını ekrana hazır satırlara çevirir; Krallıklar ekranı ve sahne modu kullanır.</summary>
internal static class KralSatirlari
{
    /// <summary>Satırlar ve sağdaki sayı sütunlarının başlıkları.</summary>
    public static (List<KralSatiri> Satirlar, List<string> Basliklar) Getir(Oyun oyun, KrallikTuru tur, int? turnuvaId, int enCok) =>
        tur.Kod == KrallikTuru.HaritaKodu ? Haritalar(oyun.Id, turnuvaId) : Oyuncular(oyun, tur, turnuvaId, enCok);

    private static (List<KralSatiri>, List<string>) Oyuncular(Oyun oyun, KrallikTuru tur, int? turnuvaId, int enCok)
    {
        var brans = oyun.Brans;
        var asil = brans.KrallikAlanlari.FirstOrDefault(a => a.Kod == tur.Kod); // MVP bir istatistik alanı değildir
        var digerleri = brans.IstatistikAlanlari.Where(a => a.Kod != tur.Kod).ToList();
        var tablo = new IstatistikServisi().KrallikAyrintilari(oyun.Id, tur.Kod, turnuvaId, enCok);
        decimal enIyi = tablo.Count == 0 ? 1 : tablo[0].Satir.Deger;

        var satirlar = tablo.Select(a =>
        {
            var s = a.Satir;
            string deger = Metinler.Deger(tur.Kod, s.Deger);
            string diger = Metinler.Degerler(digerleri, a.Toplamlar);
            // Küçük kartta tek bir yan bilgiye yer var; sıfırsa yazılmaz.
            string kisa = Metinler.Degerler(
                digerleri.Where(d => d.YuksekIyi && a.Toplamlar.GetValueOrDefault(d.Kod) > 0).Take(1), a.Toplamlar);
            // K/D zaten kill ve death'ten çıkar; cümlede oran değil onlar yazar.
            string baslica = asil is null ? $"{deger} MVP" : tur.Kod == "KD" ? string.Empty : $"{deger} {Metinler.KucukAd(asil)}";
            return new KralSatiri(
                s.Sira, s.OyuncuId, s.Nick, a.Takim, deger, (double)(s.Deger / enIyi),
                $"{s.MacSayisi} maçta {string.Join(", ", new[] { baslica, diger }.Where(m => m.Length > 0))}",
                kisa,
                [
                    deger,
                    .. digerleri.Select(d => a.Toplamlar.TryGetValue(d.Kod, out var v) ? Metinler.Deger(d.Kod, v) : "–"),
                    s.MacSayisi.ToString()
                ]);
        }).ToList();
        return (satirlar, [asil?.Ad ?? "MVP", .. digerleri.Select(d => d.Ad), "Maç"]);
    }

    private static (List<KralSatiri>, List<string>) Haritalar(int oyunId, int? turnuvaId)
    {
        var tablo = new IstatistikServisi().HaritaSiralamasi(oyunId, turnuvaId);
        double enIyi = tablo.Count == 0 ? 1 : Math.Max(1, tablo[0].Satir.Yuzde);
        var satirlar = tablo.Select(t => new KralSatiri(
            t.Satir.Sira, null, t.Takim.Ad, t.Takim, $"%{t.Satir.Yuzde}", t.Satir.Yuzde / enIyi,
            $"{t.Satir.Oynanan} haritada {t.Satir.Kazanilan} galibiyet",
            $"{t.Satir.Oynanan} haritada {t.Satir.Kazanilan} galibiyet",
            [$"%{t.Satir.Yuzde}", t.Satir.Kazanilan.ToString(), t.Satir.Oynanan.ToString()])).ToList();
        return (satirlar, ["Oran", "Kazanılan", "Oynanan"]);
    }
}

/// <summary>Fareyle ve klavyeyle basılabilen, kendi çizen kontrollerin ortak davranışı.</summary>
internal abstract class BasilabilirCizim : CizimKontrolu
{
    protected BasilabilirCizim()
    {
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
    }

    protected bool Uzerinde { get; private set; }

    protected override void OnMouseEnter(EventArgs e)
    {
        Uzerinde = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        Uzerinde = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        Invalidate();
        base.OnGotFocus(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        Invalidate();
        base.OnLostFocus(e);
    }
}

internal sealed record Sekme(string Kod, string Baslik);

/// <summary>Yan yana sekmeler; seçili olan mor zeminlidir. Sol ve sağ ok tuşlarıyla da gezilir.</summary>
internal sealed class SekmeSeridi : BasilabilirCizim
{
    private IReadOnlyList<Sekme> _sekmeler = [];
    private string? _secili;

    public SekmeSeridi() => AccessibleRole = AccessibleRole.PageTabList;

    /// <summary>Kullanıcı başka bir sekmeye geçti.</summary>
    public event Action<string>? Secildi;

    public int IstenenGenislik => Alanlar().LastOrDefault().Right + O(4);

    /// <param name="ad">Ekran okuyucunun söyleyeceği ad ("Krallık türü").</param>
    public void Goster(IReadOnlyList<Sekme> sekmeler, string secili, string ad)
    {
        (_sekmeler, _secili) = (sekmeler, secili);
        AccessibleName = $"{ad}: {sekmeler.FirstOrDefault(s => s.Kod == secili)?.Baslik}";
        Invalidate();
    }

    private Font Yazi() => new(Font.FontFamily, O(14), FontStyle.Bold, GraphicsUnit.Pixel);

    private List<Rectangle> Alanlar()
    {
        using var yazi = Yazi();
        var alanlar = new List<Rectangle>();
        int x = O(4);
        foreach (var sekme in _sekmeler)
        {
            int w = TextRenderer.MeasureText(sekme.Baslik, yazi, Sinirsiz, TextFormatFlags.NoPadding).Width + O(26);
            alanlar.Add(new Rectangle(x, O(4), w, Height - O(8)));
            x += w + O(4);
        }

        return alanlar;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var renk = TasarimRenkleri.Secili;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var zemin = Yuvarlak(new RectangleF(0, 0, Width - 0.5f, Height - 0.5f), O(8)))
        using (var firca = new SolidBrush(renk.Yuzey))
            g.FillPath(firca, zemin);

        using var yazi = Yazi();
        var alanlar = Alanlar();
        for (int i = 0; i < _sekmeler.Count; i++)
        {
            bool secili = _sekmeler[i].Kod == _secili;
            if (secili)
            {
                using var yol = Yuvarlak(alanlar[i], O(6));
                using var firca = new SolidBrush(renk.MorZemin);
                g.FillPath(firca, yol);
                if (Focused)
                {
                    using var kalem = new Pen(renk.MorUstu, O(2));
                    g.DrawPath(kalem, yol);
                }
            }

            TextRenderer.DrawText(g, _sekmeler[i].Baslik, yazi, alanlar[i], secili ? renk.MorMetin : renk.Metin2,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
            return;
        Focus();
        int sira = Alanlar().FindIndex(a => a.Contains(e.Location));
        if (sira >= 0)
            Sec(sira);
    }

    protected override bool IsInputKey(Keys tus) => tus is Keys.Left or Keys.Right || base.IsInputKey(tus);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        int sira = _sekmeler.ToList().FindIndex(s => s.Kod == _secili);
        if (e.KeyCode == Keys.Left && sira > 0)
            Sec(sira - 1);
        else if (e.KeyCode == Keys.Right && sira < _sekmeler.Count - 1)
            Sec(sira + 1);
        base.OnKeyDown(e);
    }

    private void Sec(int sira)
    {
        if (_sekmeler[sira].Kod != _secili)
            Secildi?.Invoke(_sekmeler[sira].Kod);
    }
}

/// <summary>
/// İlk üçün kartı. Birincininki altın zeminli ve büyüktür; ikinci ve üçüncünün değeri takım renginde bir
/// blokta durur. Basılınca <see cref="Control.Click"/> gelir.
/// </summary>
internal sealed class KralKarti(bool birinci) : BasilabilirCizim
{
    private KralSatiri? _satir;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public KralSatiri? Satir
    {
        get => _satir;
        set
        {
            _satir = value;
            Visible = value is not null;
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = value is null ? null : $"{value.Sira}. {value.Ad}, {value.Takim.Ad}, {value.Ozet}";
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_satir is null || Width < O(120) || Height < O(40))
            return;

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var renk = TasarimRenkleri.Secili;
        using var yol = Yuvarlak(new RectangleF(0, 0, Width - 0.5f, Height - 0.5f), O(12));
        using (var firca = new SolidBrush(birinci ? renk.Altin : renk.Yuzey))
            g.FillPath(firca, yol);
        if (birinci)
            BirinciyiCiz(e, _satir, renk);
        else
            DigeriniCiz(g, _satir, renk, yol);

        if (!Uzerinde && !Focused)
            return;
        using var ic = Yuvarlak(new RectangleF(O(1), O(1), Width - O(2) - 1, Height - O(2) - 1), O(11));
        using var kalem = new Pen(Focused ? renk.MorUstu : birinci ? renk.AltinUzeri : renk.Cizgi, O(2));
        g.DrawPath(kalem, ic);
    }

    private const TextFormatFlags Bicim = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
        | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.PreserveGraphicsClipping;

    private void BirinciyiCiz(PaintEventArgs e, KralSatiri satir, TasarimRenkleri renk)
    {
        var g = e.Graphics;
        int pay = O(28);
        // Tasarımdaki 252 piksellik kartta rakam 268 pikseldir; "1.24" gibi uzun değer kartın yarısına sığdırılır.
        float boy = Height * 1.06f;
        int degerGenisligi = (int)Math.Min(SkorYazisi.Genislik(satir.Deger, boy), (Width - 2 * pay) * 0.48f);
        SkorYazisi.Ciz(g, satir.Deger, new RectangleF(pay, 0, degerGenisligi, Height), boy, renk.AltinUzeri, StringAlignment.Near);

        int x = pay + degerGenisligi + O(24), sag = Width - pay;
        int tac = O(56);
        bool tacVar = sag - x > O(220);
        if (tacVar)
        {
            using var onbellek = new GraphicsCache(e);
            onbellek.DrawSvgImage(Simgeler.Cizgi("crown", renk.AltinUzeri), new Rectangle(sag - tac, O(24), tac, tac), null);
        }

        int adBoyu = O(Height >= O(220) ? 40 : 30), adYuksekligi = (int)(adBoyu * 1.2f), plaka = O(30);
        int y = (Height - adYuksekligi - O(8) - plaka - O(14) - O(24)) / 2;
        using var ad = new Font(Tema.BaslikYazisi(10f).FontFamily, adBoyu, GraphicsUnit.Pixel);
        using var yazi = new Font(Font.FontFamily, O(16), GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, satir.Ad, ad,
            new Rectangle(x, y, sag - x - (tacVar ? tac + O(12) : 0), adYuksekligi), renk.AltinUzeri, Bicim);
        y += adYuksekligi + O(8);
        int plakaGenisligi = RozetCizici.Genislik(plaka);
        RozetCizici.TakimCiz(g, satir.Takim, new RectangleF(x, y, plakaGenisligi, plaka));
        if (satir.OyuncuId is not null)
        {
            TextRenderer.DrawText(g, satir.Takim.Ad, yazi,
                new Rectangle(x + plakaGenisligi + O(10), y, Math.Max(0, sag - x - plakaGenisligi - O(10)), plaka), renk.AltinUzeri, Bicim);
        }

        y += plaka + O(14);
        TextRenderer.DrawText(g, satir.Ozet, yazi, new Rectangle(x, y, sag - x, O(24)), renk.AltinUzeri, Bicim);
    }

    private void DigeriniCiz(Graphics g, KralSatiri satir, TasarimRenkleri renk, GraphicsPath sinir)
    {
        int blok = O(116);
        var takimRengi = Renk(satir.Takim.RozetRengi, TasarimRenkleri.Koyu.Yuzey2);
        var durum = g.Save();
        g.SetClip(sinir);
        using (var firca = new SolidBrush(takimRengi))
            g.FillRectangle(firca, 0, 0, blok, Height);
        g.Restore(durum);
        SkorYazisi.Ciz(g, satir.Deger, new RectangleF(O(10), 0, blok - O(20), Height), Math.Min(O(92), Height * 0.78f),
            TakimRengi.UstundekiYazi(takimRengi));

        using var ad = new Font(Tema.BaslikYazisi(10f).FontFamily, O(20), GraphicsUnit.Pixel);
        using var yazi = new Font(Font.FontFamily, O(14), GraphicsUnit.Pixel);
        using var sira = new Font(Font.FontFamily, O(16), GraphicsUnit.Pixel);
        // Birinciyle aynı değerde olan da birincidir.
        TextRenderer.DrawText(g, $"{satir.Sira}.", sira, new Rectangle(0, 0, Width - O(20), Height),
            satir.Sira == 1 ? renk.AltinMetin : renk.Metin2, Bicim | TextFormatFlags.Right);

        int x = blok + O(18), genislik = Width - x - O(56);
        int y = (Height - O(26) - O(20)) / 2;
        TextRenderer.DrawText(g, satir.Ad, ad, new Rectangle(x, y, genislik, O(26)), renk.Metin, Bicim);
        string alt = satir.OyuncuId is null ? satir.KisaOzet
            : satir.KisaOzet.Length == 0 ? satir.Takim.Ad : $"{satir.Takim.Ad}, {satir.KisaOzet}";
        TextRenderer.DrawText(g, alt, yazi, new Rectangle(x, y + O(26), genislik, O(20)), renk.Metin2, Bicim);
    }

    protected override bool IsInputKey(Keys tus) => tus == Keys.Enter || base.IsInputKey(tus);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_satir is not null && e.KeyCode is Keys.Enter or Keys.Space)
            OnClick(EventArgs.Empty);
        base.OnKeyDown(e);
    }
}

/// <summary>Dördüncüden sonrasının tablosu: takım plakası, değerle orantılı çubuk ve sayılar.</summary>
internal sealed class KrallikIzgarasi : GridControl
{
    private const int CubukGenisligi = 180;

    private readonly GridView _gorunum;
    private bool _takimTablosu;

    public KrallikIzgarasi()
    {
        _gorunum = new GridView(this);
        MainView = _gorunum;
        _gorunum.OptionsBehavior.Editable = false;
        _gorunum.OptionsView.ShowGroupPanel = false;
        _gorunum.OptionsView.ShowIndicator = false;
        _gorunum.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        _gorunum.OptionsCustomization.AllowSort = false;
        _gorunum.OptionsCustomization.AllowGroup = false;
        _gorunum.OptionsCustomization.AllowFilter = false;
        _gorunum.OptionsCustomization.AllowColumnMoving = false;
        _gorunum.OptionsMenu.EnableColumnMenu = false;
        _gorunum.OptionsSelection.EnableAppearanceFocusedCell = false;
        _gorunum.OptionsSelection.EnableAppearanceFocusedRow = false; // ekran açılınca dördüncü seçilmiş gibi görünmesin
        _gorunum.OptionsSelection.EnableAppearanceHideSelection = false;
        _gorunum.FocusRectStyle = DrawFocusRectStyle.RowFocus;
        _gorunum.RowHeight = LogicalToDeviceUnits(40);
        _gorunum.Appearance.Row.Font = _gorunum.Appearance.HeaderPanel.Font =
            new Font(DevExpress.XtraEditors.WindowsFormsSettings.DefaultFont.FontFamily, 10f);
        _gorunum.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;

        _gorunum.CustomUnboundColumnData += (_, e) =>
        {
            if (e.IsGetData && e.Row is KralSatiri satir)
                e.Value = Metin(satir, e.Column);
        };
        _gorunum.CustomDrawCell += HucreyiCiz;
        _gorunum.DoubleClick += (_, _) =>
        {
            if (_gorunum.CalcHitInfo(PointToClient(MousePosition)) is { InRow: true } vurus)
                Sec(vurus.RowHandle);
        };
        _gorunum.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
                Sec(_gorunum.FocusedRowHandle);
        };
    }

    /// <summary>Satıra çift tıklandı ya da Enter'a basıldı.</summary>
    public event Action<KralSatiri>? Secildi;

    /// <param name="sayiBasliklari">Sağdaki sayı sütunlarının başlıkları; satırların <see cref="KralSatiri.Sutunlar"/> sırasıyla.</param>
    /// <param name="takimTablosu">Satırlar takımsa ayrı bir oyuncu sütunu olmaz.</param>
    public void Goster(IReadOnlyList<KralSatiri> satirlar, IReadOnlyList<string> sayiBasliklari, bool takimTablosu)
    {
        int odak = _gorunum.FocusedRowHandle, ust = _gorunum.TopRowIndex;
        _gorunum.BeginUpdate();
        try
        {
            if (_takimTablosu != takimTablosu || !_gorunum.Columns.Where(c => c.Tag is int).Select(c => c.Caption).SequenceEqual(sayiBasliklari))
            {
                _takimTablosu = takimTablosu;
                SutunlariKur(sayiBasliklari);
                (odak, ust) = (0, 0);
            }

            DataSource = satirlar;
        }
        finally
        {
            _gorunum.EndUpdate();
        }

        // Telefondan gelen bir yenileme kullanıcının baktığı satırı kaydırmasın.
        if (odak >= 0 && odak < satirlar.Count)
            _gorunum.FocusedRowHandle = odak;
        _gorunum.TopRowIndex = ust;
    }

    private void SutunlariKur(IReadOnlyList<string> sayiBasliklari)
    {
        _gorunum.Columns.Clear();
        Ekle("Sira", "Sıra", LogicalToDeviceUnits(60), sagda: true);
        // Oyuncu ve takım sütunu kalan yeri 2'ye 3 paylaşır: takım adında plaka da vardır.
        if (!_takimTablosu)
            Ekle("Ad", "Oyuncu", null).Width = 200;
        Ekle("Takim", "Takım", null).Width = 300;
        Ekle("Cubuk", " ", LogicalToDeviceUnits(CubukGenisligi + 24));
        for (int i = 0; i < sayiBasliklari.Count; i++)
            Ekle($"Sayi{i}", sayiBasliklari[i], LogicalToDeviceUnits(sayiBasliklari[i].Length > 7 ? 100 : 78), sagda: true).Tag = i;
    }

    private GridColumn Ekle(string alan, string baslik, int? genislik, bool sagda = false)
    {
        var sutun = _gorunum.Columns.AddVisible(alan, baslik);
        sutun.UnboundDataType = typeof(string);
        sutun.OptionsColumn.AllowFocus = false;
        if (genislik is int g)
        {
            sutun.Width = g;
            sutun.OptionsColumn.FixedWidth = true;
        }

        if (sagda)
            sutun.AppearanceCell.TextOptions.HAlignment = sutun.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Far;
        return sutun;
    }

    private static string Metin(KralSatiri satir, GridColumn sutun) => sutun.FieldName switch
    {
        "Sira" => satir.Sira.ToString(),
        "Ad" => satir.Ad,
        "Takim" => satir.Takim.Ad,
        "Cubuk" => string.Empty,
        _ => sutun.Tag is int i && i < satir.Sutunlar.Count ? satir.Sutunlar[i] : string.Empty
    };

    private void HucreyiCiz(object? sender, RowCellCustomDrawEventArgs e)
    {
        if (_gorunum.GetRow(e.RowHandle) is not KralSatiri satir)
            return;

        var renk = TasarimRenkleri.Secili;
        int O(int piksel) => LogicalToDeviceUnits(piksel);
        var alan = e.Bounds;
        switch (e.Column.FieldName)
        {
            case "Ad":
                e.Appearance.FontStyleDelta = FontStyle.Bold;
                return;

            case "Takim":
                e.Appearance.DrawBackground(e.Cache, alan);
                int plaka = O(24), plakaGenisligi = RozetCizici.Genislik(plaka);
                e.Cache.DrawImage(RozetCizici.TakimLogosu(satir.Takim, plaka),
                    new Rectangle(alan.X + O(8), alan.Y + (alan.Height - plaka) / 2, plakaGenisligi, plaka));
                int x = alan.X + O(18) + plakaGenisligi;
                if (_takimTablosu)
                    e.Appearance.FontStyleDelta = FontStyle.Bold;
                e.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
                e.Appearance.DrawString(e.Cache, satir.Takim.Ad, new Rectangle(x, alan.Y, Math.Max(0, alan.Right - x - O(4)), alan.Height));
                break;

            case "Cubuk":
                e.Appearance.DrawBackground(e.Cache, alan);
                var cubuk = new RectangleF(alan.X + O(8), alan.Y + (alan.Height - O(10)) / 2f,
                    (float)Math.Max(O(4), O(CubukGenisligi) * satir.Oran), O(10));
                using (var yol = CizimKontrolu.Yuvarlak(cubuk, O(3)))
                    e.Cache.FillPath(e.Cache.GetSolidBrush(renk.MorUstu), yol);
                break;

            case "Sayi0":
                e.Appearance.DrawBackground(e.Cache, alan);
                SkorYazisi.Ciz(e.Graphics, satir.Deger, new RectangleF(alan.X, alan.Y, alan.Width - O(8), alan.Height), O(23),
                    renk.Metin, StringAlignment.Far);
                break;

            default:
                return;
        }

        e.Handled = true;
    }

    private void Sec(int satirNo)
    {
        if (_gorunum.GetRow(satirNo) is KralSatiri satir)
            Secildi?.Invoke(satir);
    }
}

/// <summary>Profildeki bir istatistik: büyük sayı, adı ve açıklaması.</summary>
internal sealed record IstatistikKarosu(string Deger, string Ad, string Alt);

/// <summary>Profillerdeki istatistik satırı: yan yana büyük sayılar; veri yoksa verinin nereden geleceğini anlatır.</summary>
internal sealed class IstatistikSeridi : CizimKontrolu
{
    /// <summary>Grup başlığıyla birlikte gereken yükseklik (ölçeklenmemiş).</summary>
    public const int GrupYuksekligi = 142;

    private IReadOnlyList<IstatistikKarosu> _karolar = [];
    private string _bosMesaj = string.Empty;

    public IstatistikSeridi() => Dock = DockStyle.Fill;

    public void Goster(IReadOnlyList<IstatistikKarosu> karolar, string bosMesaj)
    {
        (_karolar, _bosMesaj) = (karolar, bosMesaj);
        AccessibleRole = AccessibleRole.StaticText;
        AccessibleName = karolar.Count == 0 ? bosMesaj : string.Join("; ", karolar.Select(k => $"{k.Ad} {k.Deger}, {k.Alt}"));
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var renk = TasarimRenkleri.Secili;
        const TextFormatFlags bicim = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
            | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        using var yazi = new Font(Font.FontFamily, O(14), GraphicsUnit.Pixel);
        if (_karolar.Count == 0)
        {
            TextRenderer.DrawText(g, _bosMesaj, yazi, Rectangle.Inflate(ClientRectangle, -O(16), -O(8)), renk.Metin2,
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            return;
        }

        using var kalin = new Font(Font.FontFamily, O(14), FontStyle.Bold, GraphicsUnit.Pixel);
        using var kucuk = new Font(Font.FontFamily, O(12), GraphicsUnit.Pixel);
        using var cizgi = new Pen(renk.Cizgi);
        float w = Width / (float)_karolar.Count;
        int y = (Height - O(36) - O(4) - O(20) - O(17)) / 2;
        for (int i = 0; i < _karolar.Count; i++)
        {
            int x = (int)(i * w) + O(16), genislik = (int)w - O(24);
            if (i > 0)
                g.DrawLine(cizgi, (int)(i * w), y, (int)(i * w), Height - y);
            SkorYazisi.Ciz(g, _karolar[i].Deger, new RectangleF(x, y, genislik, O(36)), O(46), renk.Metin, StringAlignment.Near);
            TextRenderer.DrawText(g, _karolar[i].Ad, kalin, new Rectangle(x, y + O(40), genislik, O(20)), renk.Metin, bicim);
            TextRenderer.DrawText(g, _karolar[i].Alt, kucuk, new Rectangle(x, y + O(60), genislik, O(17)), renk.Metin2, bicim);
        }
    }
}
