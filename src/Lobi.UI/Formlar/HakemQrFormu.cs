using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;

namespace Lobi.UI.Formlar;

/// <summary>
/// Maça özel hakem bağlantısı: karekod ve kopyalanabilir adres. İnternet kapalıyken adres yalnızca bu
/// bilgisayarda açılır; pencere bunu söyler ve tüneli buradan açtırır.
/// </summary>
public class HakemQrFormu : XtraForm
{
    private const int Kenar = 24;
    private const int QrBoyutu = 264;

    private readonly WebYayini _yayin;
    private readonly string _anahtar;
    private readonly PictureBox _qr = new() { SizeMode = PictureBoxSizeMode.CenterImage, BackColor = Color.White };
    private readonly TextEdit _txtAdres = new();
    private readonly SimpleButton _btnKopyala = new() { Text = "Kopyala" };
    private readonly LabelControl _lblDurum = new() { AutoSizeMode = LabelAutoSizeMode.None };
    private readonly SimpleButton _btnInternet = new() { Text = "İnternete aç" };
    private readonly SimpleButton _btnKapat = new() { Text = "Kapat", DialogResult = DialogResult.Cancel };
    private readonly MarqueeProgressBarControl _ilerleme = new() { Visible = false };
    private CancellationTokenSource? _iptal;
    private string? _gosterilenAdres;
    private string? _hata;

    internal HakemQrFormu(Mac mac, WebYayini yayin)
    {
        _yayin = yayin;
        _anahtar = new ErisimServisi().HakemAnahtari(mac.Id);

        Text = "Hakem QR'ı";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        ClientSize = LogicalToDeviceUnits(new Size(460, 560));
        CancelButton = _btnKapat;

        var baslik = new LabelControl
        {
            Text = $"{mac.Takim1.Ad} - {mac.Takim2.Ad}",
            AutoSizeMode = LabelAutoSizeMode.None,
            AutoEllipsis = true,
            UseMnemonic = false
        };
        baslik.Appearance.Font = Tema.BaslikYazisi(13.5f);
        baslik.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        var aciklama = new LabelControl
        {
            Text = "Hakem bu kodu okutunca maçın skorunu telefonundan girer. Bağlantı yalnızca bu maç içindir.",
            AutoSizeMode = LabelAutoSizeMode.None
        };
        aciklama.Appearance.ForeColor = TasarimRenkleri.Secili.Metin2;
        aciklama.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        aciklama.Appearance.TextOptions.WordWrap = _lblDurum.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        _lblDurum.Appearance.TextOptions.VAlignment = VertAlignment.Top;
        _txtAdres.Properties.ReadOnly = true;
        _txtAdres.Properties.AutoHeight = false;
        _txtAdres.AccessibleName = "Hakem bağlantısı";

        const int genislik = 460 - 2 * Kenar;
        Yerlestir(baslik, Kenar, 18, genislik, 26);
        Yerlestir(aciklama, Kenar, 48, genislik, 40);
        Yerlestir(_qr, (460 - QrBoyutu) / 2, 96, QrBoyutu, QrBoyutu);
        Yerlestir(_txtAdres, Kenar, 376, genislik - 100, 34);
        Yerlestir(_btnKopyala, Kenar + genislik - 92, 376, 92, 34);
        Yerlestir(_lblDurum, Kenar, 420, genislik, 60);
        Yerlestir(_ilerleme, Kenar, 484, genislik, 8);
        Yerlestir(_btnInternet, Kenar, 506, 170, 36);
        Yerlestir(_btnKapat, Kenar + genislik - 100, 506, 100, 36);

        _btnKopyala.Click += (_, _) => Islem.Guvenli(this, Kopyala);
        _btnInternet.Click += async (_, _) => await InternetDugmesiAsync();
        Action degisti = () =>
        {
            // Arka plandan gelir; pencere bu arada kapanmış olabilir.
            try
            {
                BeginInvoke(DurumuGoster);
            }
            catch (InvalidOperationException)
            {
            }
        };
        Load += async (_, _) =>
        {
            _yayin.Degisti += degisti;
            await SunucuyuHazirlaAsync();
        };
        FormClosed += (_, _) =>
        {
            _yayin.Degisti -= degisti;
            _iptal?.Cancel();
            _qr.Image?.Dispose();
        };
        DurumuGoster();
    }

    /// <summary>Maçın hakem bağlantısını gösterir; gerekirse web sunucusunu başlatır.</summary>
    public static void Goster(Form sahip, int macId)
    {
        var mac = new MacServisi().Getir(macId)
            ?? throw new DogrulamaHatasi("Maç bulunamadı; turnuvası silinmiş olabilir. Listeyi yenileyin.");
        if (mac.Durum == MacDurumu.Oynandi)
            throw new DogrulamaHatasi("Bu maç oynandı; hakem girişi yalnızca bitmemiş maçta kullanılır.");

        using var form = new HakemQrFormu(mac, WebYayini.Ortak);
        form.ShowDialog(sahip);
    }

    private async Task SunucuyuHazirlaAsync()
    {
        try
        {
            await _yayin.HazirlaAsync();
        }
        catch (Exception hata)
        {
            _hata = "Bağlantı hazırlanamadı: " + hata.Message;
        }

        if (!IsDisposed)
            DurumuGoster();
    }

    private async Task InternetDugmesiAsync()
    {
        if (_iptal is not null)
        {
            _iptal.Cancel();
            return;
        }

        _hata = null;
        if (_yayin.InternetAdresi is not null)
        {
            _btnInternet.Enabled = false;
            await _yayin.InternettenKapatAsync();
            if (!IsDisposed)
                DurumuGoster();
            return;
        }

        using var iptal = _iptal = new CancellationTokenSource();
        try
        {
            DurumuGoster();
            // Progress, oluşturulduğu iş parçacığında (arayüz) çağırır.
            var ilerleme = new Progress<string>(mesaj =>
            {
                if (!IsDisposed && _iptal == iptal)
                    _lblDurum.Text = mesaj;
            });
            var sonuc = await _yayin.InterneteAcAsync(ilerleme, iptal.Token);
            if (!sonuc.Basarili && !iptal.IsCancellationRequested)
                _hata = sonuc.Hata;
        }
        catch (Exception hata)
        {
            _hata = "İnternete açılamadı: " + hata.Message;
        }
        finally
        {
            _iptal = null;
        }

        if (!IsDisposed)
            DurumuGoster();
    }

    /// <summary>Pencereyi yayının şu anki durumuna getirir; adres olaydan değil özelliklerden okunur.</summary>
    private void DurumuGoster()
    {
        if (IsDisposed)
            return;

        var renk = TasarimRenkleri.Secili;
        bool hazir = _yayin.SunucuCalisiyor;
        bool internette = _yayin.InternetAdresi is not null;
        bool aciliyor = _iptal is not null;

        string? adres = hazir ? _yayin.Baglanti(ErisimTuru.Hakem, _anahtar) : null;
        if (adres != _gosterilenAdres)
        {
            _gosterilenAdres = adres;
            _txtAdres.Text = adres ?? string.Empty;
            var eski = _qr.Image;
            _qr.Image = adres is null ? null : QrUretici.Uret(adres, _qr.Width);
            eski?.Dispose();
        }

        _btnKopyala.Enabled = adres is not null;
        _ilerleme.Visible = aciliyor;
        _btnInternet.Enabled = aciliyor || hazir;
        _btnInternet.Text = aciliyor ? "Vazgeç" : internette ? "Bağlantıyı kapat" : _hata is null ? "İnternete aç" : "Yeniden dene";
        _btnInternet.Appearance.BackColor = aciliyor || internette ? Color.Empty : DXSkinColors.FillColors.Primary;
        _btnInternet.Appearance.ForeColor = aciliyor || internette ? Color.Empty : renk.MorUzeri;

        if (aciliyor)
        {
            _lblDurum.Appearance.ForeColor = renk.Metin2;
            _lblDurum.Text = "İnternete açılıyor...";
        }
        else if (_hata is not null)
        {
            _lblDurum.Appearance.ForeColor = renk.CanliMetin;
            _lblDurum.Text = _hata;
        }
        else if (internette)
        {
            _lblDurum.Appearance.ForeColor = renk.Olumlu;
            _lblDurum.Text = "İnternete açık. Hakem kodu her yerden okutabilir; ilk açılış birkaç saniye sürebilir. Lobi kapanınca bağlantı da kapanır.";
        }
        else
        {
            _lblDurum.Appearance.ForeColor = renk.Metin2;
            _lblDurum.Text = hazir
                ? "Bu adres şu an yalnızca bu bilgisayarda açılır. Hakemin telefonundan girebilmesi için İnternete aç'a bas."
                : "Bağlantı hazırlanıyor...";
        }
    }

    private void Kopyala()
    {
        if (_gosterilenAdres is null)
            return;
        Clipboard.SetText(_gosterilenAdres);
        _btnKopyala.Text = "Kopyalandı";
    }

    private void Yerlestir(Control kontrol, int x, int y, int genislik, int yukseklik)
    {
        kontrol.Bounds = new Rectangle(
            LogicalToDeviceUnits(x), LogicalToDeviceUnits(y), LogicalToDeviceUnits(genislik), LogicalToDeviceUnits(yukseklik));
        Controls.Add(kontrol);
    }
}
