using System.Drawing.Drawing2D;
using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using Lobi.Web;
using static Lobi.UI.Yardimcilar.EkranOgeleri;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Bağlantının karekodu. Telefonlar şu an bağlanamıyorsa karekod yerine ne yapılacağı yazar: açılmayacak bir
/// adresin kodu okutulmasın. Tıklanınca kod ekranı kaplar (sınıfta uzaktan okutmak için).
/// </summary>
internal sealed class QrGorunumu : CizimKontrolu
{
    private string? _baglanti;
    private string _baslik = string.Empty;
    private Bitmap? _kod;
    private bool _hazirlaniyor;

    public QrGorunumu()
    {
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        AccessibleRole = AccessibleRole.PushButton;
    }

    /// <param name="baglanti">null ise karekod yerine açıklama görünür.</param>
    /// <param name="baslik">Büyük gösterimde kodun üstünde yazan ad.</param>
    public void Goster(string? baglanti, string baslik)
    {
        _baslik = baslik;
        AccessibleName = baglanti is null ? $"{baslik}: karekod hazır değil" : $"{baslik} karekodu, büyütmek için basın";
        Cursor = baglanti is null ? Cursors.Default : Cursors.Hand;
        bool hazirlaniyor = baglanti is null && WebYayini.Ortak.Aciliyor;
        if (_baglanti == baglanti && _hazirlaniyor == hazirlaniyor)
            return;
        (_baglanti, _hazirlaniyor) = (baglanti, hazirlaniyor);
        KoduSil();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var renk = TasarimRenkleri.Secili;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var yol = Yuvarlak(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), O(8));
        using (var zemin = new SolidBrush(_baglanti is null ? renk.Yuzey2 : Color.White))
            g.FillPath(zemin, yol);

        if (_baglanti is null)
        {
            string aciklama = _hazirlaniyor ? "Adres hazırlanıyor,\nbiraz bekle" : "Telefonlar için önce\nİnternete aç";
            TextRenderer.DrawText(g, aciklama, Font, ClientRectangle, renk.Metin2,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
        else
        {
            int kenar = Math.Min(Width, Height) - O(4);
            if (kenar >= 60)
            {
                _kod ??= QrUretici.Uret(_baglanti, kenar);
                g.DrawImageUnscaled(_kod, (Width - _kod.Width) / 2, (Height - _kod.Height) / 2);
            }
        }

        if (Focused && ShowFocusCues)
        {
            using var kalem = new Pen(renk.MorUstu, O(2));
            g.DrawPath(kalem, yol);
        }
    }

    protected override void OnResize(EventArgs e)
    {
        KoduSil();
        base.OnResize(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        base.OnMouseDown(e);
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (_baglanti is not null)
            BuyukQrFormu.Goster(FindForm(), _baglanti, _baslik);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space)
            OnClick(EventArgs.Empty);
        base.OnKeyDown(e);
    }

    protected override bool IsInputKey(Keys tus) => tus == Keys.Enter || base.IsInputKey(tus);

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

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            KoduSil();
        base.Dispose(disposing);
    }

    private void KoduSil()
    {
        _kod?.Dispose();
        _kod = null;
    }

    /// <summary>Ekranı kaplayan karekod; tıklayınca ya da Esc ile kapanır.</summary>
    private sealed class BuyukQrFormu : Form
    {
        private readonly string _baglanti;
        private readonly string _baslik;

        private BuyukQrFormu(string baglanti, string baslik)
        {
            (_baglanti, _baslik) = (baglanti, baslik);
            Text = baslik;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = Color.White;
            KeyDown += (_, _) => Close();
            Click += (_, _) => Close();
        }

        public static void Goster(Form? sahip, string baglanti, string baslik)
        {
            using var form = new BuyukQrFormu(baglanti, baslik);
            form.Bounds = Screen.FromControl(sahip ?? form).Bounds;
            form.ShowDialog(sahip?.TopLevelControl ?? sahip);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int ust = LogicalToDeviceUnits(84), alt = LogicalToDeviceUnits(44);
            int kenar = Math.Min(ClientSize.Width, ClientSize.Height - ust - alt);
            if (kenar < 60)
                return;

            var g = e.Graphics;
            const TextFormatFlags orta = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            using var baslik = Tema.BaslikYazisi(26f);
            TextRenderer.DrawText(g, _baslik, baslik, new Rectangle(0, 0, ClientSize.Width, ust), TasarimRenkleri.Acik.Metin, orta);
            using (var kod = QrUretici.Uret(_baglanti, kenar))
                g.DrawImageUnscaled(kod, (ClientSize.Width - kenar) / 2, ust);
            TextRenderer.DrawText(g, "Kapatmak için tıkla ya da Esc'ye bas", Font,
                new Rectangle(0, ClientSize.Height - alt, ClientSize.Width, alt), TasarimRenkleri.Acik.Metin2, orta);
        }
    }
}

/// <summary>
/// Telefonların bağlanıp bağlanamadığını gösteren ve internete ya da yerel ağa açtıran panel. Durumu
/// <see cref="WebYayini"/>'nden okur; aynı anda açık olan bütün paneller aynı durumu gösterir.
/// </summary>
internal sealed class YayinPaneli : Control
{
    /// <summary>%100 ölçekte gereken yükseklik; açıklama dar panelde dört satır tutar.</summary>
    public const int Yukseklik = 148;

    private readonly WebYayini _yayin;
    private readonly LabelControl _lblDurum = Etiket();
    private readonly LabelControl _lblAciklama = Paragraf();
    private readonly SimpleButton _btnInternet;
    private readonly SimpleButton _btnYerel;
    private readonly MarqueeProgressBarControl _ilerleme = new() { Visible = false };
    private readonly EventHandler _temaDegisti;
    private bool _dinliyor;
    private bool _yerelSuruyor;

    public YayinPaneli(WebYayini yayin)
    {
        _yayin = yayin;
        SetStyle(ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        _lblDurum.Appearance.FontStyleDelta = FontStyle.Bold;
        _btnInternet = Dugme(this, "İnternete aç", InternetTiklandi);
        _btnYerel = Dugme(this, "Yerel ağdan aç", YerelTiklandi);
        _btnYerel.ToolTip = "İnternet açılamazsa: bu bilgisayarla aynı Wi-Fi'daki telefonlar bağlanır. Windows güvenlik duvarı izin isteyebilir.";
        Controls.AddRange(new Control[] { _lblDurum, _lblAciklama, _btnInternet, _btnYerel, _ilerleme });
        _temaDegisti = (_, _) => DurumuGoster();
        UserLookAndFeel.Default.StyleChanged += _temaDegisti;
        DurumuGoster();
    }

    /// <summary>Adres değişmiş olabilir; arayüz iş parçacığında tetiklenir. Ekran karekodunu ve bağlantısını yeniler.</summary>
    public event Action? DurumDegisti;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (_dinliyor)
            return;
        _dinliyor = true;
        _yayin.Degisti += YayinDegisti;
        DurumuGoster();
        _ = _yayin.HazirlaAsync(); // hata fırlatmaz; sonuç YayinDegisti ile gelir
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _yayin.Degisti -= YayinDegisti;
            UserLookAndFeel.Default.StyleChanged -= _temaDegisti;
        }

        base.Dispose(disposing);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        int O(int piksel) => LogicalToDeviceUnits(piksel);
        int dugmeY = Height - O(36) - O(8);
        _lblDurum.Bounds = new Rectangle(0, 0, Width, O(22));
        _lblAciklama.Bounds = new Rectangle(0, O(24), Width, Math.Max(0, dugmeY - O(24) - O(4)));
        int dugme = Math.Min(O(170), (Width - O(8)) / 2);
        _btnInternet.Bounds = new Rectangle(0, dugmeY, dugme, O(36));
        _btnYerel.Bounds = new Rectangle(dugme + O(8), dugmeY, dugme, O(36));
        _ilerleme.Bounds = new Rectangle(0, Height - O(5), Width, O(4));
    }

    /// <summary>Arka plandan gelir; panel bu arada kapanmış olabilir.</summary>
    private void YayinDegisti()
    {
        try
        {
            BeginInvoke(() =>
            {
                if (IsDisposed)
                    return;
                DurumuGoster();
                DurumDegisti?.Invoke();
            });
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void DurumuGoster()
    {
        var renk = TasarimRenkleri.Secili;
        bool internette = _yayin.InternetAdresi is not null; // tünel açık; bağlantısı kopuk olabilir
        bool bagli = _yayin.InternetBagli;
        bool yerel = _yayin.YerelAgAcik;
        bool aciliyor = _yayin.Aciliyor;
        string? uyari = aciliyor ? null : _yayin.Uyari;
        string? hata = aciliyor ? null : _yayin.Hata ?? uyari;

        _lblDurum.Text = aciliyor ? "İnternete açılıyor"
            : uyari is not null ? "Telefonlar bağlanamıyor olabilir"
            : bagli ? "İnternete açık"
            : yerel ? "Yerel ağa açık"
            : "Telefonlara kapalı";
        _lblDurum.Appearance.ForeColor = aciliyor ? renk.Metin
            : uyari is not null ? renk.CanliMetin
            : bagli || yerel ? renk.Olumlu : renk.Metin;
        _lblAciklama.Text = hata ?? (aciliyor ? _yayin.Asama ?? string.Empty
            : bagli ? "Kodu okutan her yerden açabilir. Lobi kapanınca bağlantı da kapanır."
            : yerel ? "Bu bilgisayarla aynı Wi-Fi'daki telefonlar açabilir. Lobi kapanınca bağlantı da kapanır."
            : _yayin.SunucuCalisiyor ? "Bağlantılar şu an yalnızca bu bilgisayarda açılır. İnternet açılmazsa Yerel ağdan aç; Windows güvenlik duvarı izin isteyebilir."
            : "Hazırlanıyor...");
        _lblAciklama.Appearance.ForeColor = hata is null ? renk.Metin2 : renk.CanliMetin;

        // Sunucu başlayamadıysa da düğme açık kalır: yeniden denemenin tek yolu odur.
        _btnInternet.Enabled = aciliyor || _yayin.SunucuCalisiyor || hata is not null;
        _btnInternet.Text = aciliyor ? "Vazgeç" : internette ? "İnterneti kapat" : hata is not null ? "Yeniden dene" : "İnternete aç";
        Boya(_btnInternet, null, ana: !aciliyor && !internette);
        _btnYerel.Text = yerel ? "Yerel ağı kapat" : "Yerel ağdan aç";
        // İnternet beklenirken de açılabilir: adresin yayınlanması dakikalar sürebiliyor.
        _btnYerel.Enabled = !_yerelSuruyor && _yayin.SunucuCalisiyor;
        _btnYerel.Visible = yerel || !bagli; // internet çalışırken yerel ağa gerek yoktur
        Boya(_btnYerel, "wifi");
        _ilerleme.Visible = aciliyor;
    }

    private void InternetTiklandi()
    {
        if (_yayin.Aciliyor)
            _yayin.Vazgec();
        else if (_yayin.InternetAdresi is not null)
            _ = _yayin.InternettenKapatAsync();
        else if (!_yayin.SunucuCalisiyor)
            _ = _yayin.HazirlaAsync();
        else
            _ = _yayin.InterneteAcAsync();
    }

    private async void YerelTiklandi()
    {
        _yerelSuruyor = true;
        _btnYerel.Enabled = false;
        await _yayin.YerelAgAsync(!_yayin.YerelAgAcik); // hata fırlatmaz
        _yerelSuruyor = false;
        if (!IsDisposed)
            DurumuGoster();
    }
}
