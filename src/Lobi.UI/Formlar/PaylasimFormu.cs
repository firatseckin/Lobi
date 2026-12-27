using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using Lobi.Web;
using static Lobi.UI.Yardimcilar.EkranOgeleri;

namespace Lobi.UI.Formlar;

/// <summary>
/// Paylaşım ekranı: takip sayfasının karekodu ve adresi, telefonlara açma (internet ya da yerel ağ) ve takip
/// bağlantısını yenileme. Kurulum başına tek takip bağlantısı vardır.
/// </summary>
public class PaylasimFormu : XtraForm, IYenilenebilir, IKendiBasligi
{
    private readonly WebYayini _yayin = WebYayini.Ortak;
    private readonly ErisimServisi _erisim = new();
    private readonly LabelControl _lblBaslik = Baslik("Paylaşım", 21f);
    private readonly LabelControl _lblAlt = Etiket("Kodu okutanlar maçları, canlı skoru ve oylamaları telefonundan takip eder.");
    private readonly SimpleButton _btnDuyuru;
    private readonly KartPaneli _qrKarti = new();
    private readonly QrGorunumu _qr = new();
    private readonly TextEdit _txtAdres = new();
    private readonly SimpleButton _btnKopyala;
    private readonly SimpleButton _btnWhatsApp;
    private readonly KartPaneli _yayinKarti = new();
    private readonly LabelControl _lblYayin = Baslik("Telefonlara aç");
    private readonly YayinPaneli _panel;
    private readonly KartPaneli _yenileKarti = new();
    private readonly LabelControl _lblYenile = Baslik("Takip bağlantısını yenile");
    private readonly LabelControl _lblYenileAciklama = Paragraf(
        "Kod istemediğin birinin eline geçtiyse yenile: eski kod ve paylaşılmış eski bağlantılar çalışmaz olur, yeni kodu yeniden paylaşman gerekir.");
    private readonly SimpleButton _btnYenile;
    private string? _anahtar;

    public PaylasimFormu()
    {
        Text = "Paylaşım";
        _btnDuyuru = Dugme(this, "Duyuru yaz", () => DuyuruFormu.Ac(ParentForm));
        _btnKopyala = Dugme(this, "Kopyala", Kopyala);
        _btnWhatsApp = Dugme(this, "WhatsApp'ta paylaş", () =>
        {
            if (TelefonBaglantisi() is { } baglanti)
                Paylas.WhatsApp(AiDuyuruServisi.BaglantiEkle(HazirMesaj.Takip(), baglanti));
        });
        _btnYenile = Dugme(this, "Takip bağlantısını yenile", BaglantiyiYenile);
        _txtAdres.Properties.ReadOnly = true;
        _txtAdres.Properties.AutoHeight = false;
        _txtAdres.AccessibleName = "Takip sayfasının adresi";
        _panel = new YayinPaneli(_yayin);
        _panel.DurumDegisti += BaglantiyiGoster;

        _qrKarti.Controls.AddRange(new Control[] { _qr, _txtAdres, _btnKopyala, _btnWhatsApp });
        _yayinKarti.Controls.AddRange(new Control[] { _lblYayin, _panel });
        _yenileKarti.Controls.AddRange(new Control[] { _lblYenile, _lblYenileAciklama, _btnYenile });
        Controls.AddRange(new Control[] { _lblBaslik, _lblAlt, _btnDuyuru, _qrKarti, _yayinKarti, _yenileKarti });

        TemayiUygula();
        Resize += (_, _) => Yerlestir();
        Load += (_, _) =>
        {
            Yerlestir();
            Islem.Guvenli(this, VerileriYenile);
        };
        EventHandler temaDegisti = (_, _) => TemayiUygula();
        UserLookAndFeel.Default.StyleChanged += temaDegisti;
        FormClosed += (_, _) => UserLookAndFeel.Default.StyleChanged -= temaDegisti;
    }

    public void VerileriYenile()
    {
        _anahtar = _erisim.TakipAnahtari();
        BaglantiyiGoster();
    }

    private string? TelefonBaglantisi() => _anahtar is null ? null : _yayin.TelefonBaglantisi(ErisimTuru.Takip, _anahtar);

    private void BaglantiyiGoster()
    {
        string? telefon = TelefonBaglantisi();
        _qr.Goster(telefon, "Turnuvayı telefonundan takip et");
        string adres = _anahtar is null ? string.Empty : _yayin.Baglanti(ErisimTuru.Takip, _anahtar) ?? string.Empty;
        if (_txtAdres.Text != adres)
        {
            _txtAdres.Text = adres;
            _btnKopyala.Text = "Kopyala";
        }

        _btnKopyala.Enabled = adres.Length > 0;
        _btnWhatsApp.Enabled = telefon is not null;
        Boya(_btnKopyala, "copy");
        Boya(_btnWhatsApp, "message-circle");
    }

    private void Kopyala()
    {
        Paylas.Kopyala(_txtAdres.Text);
        _btnKopyala.Text = "Kopyalandı";
    }

    private void BaglantiyiYenile()
    {
        if (XtraMessageBox.Show(this,
                "Eski QR ve paylaştığın takip bağlantıları çalışmaz olacak; takip edenlerin yeni kodu okutması gerekecek.\n\nTakip bağlantısı yenilensin mi?",
                "Takip bağlantısı", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        _anahtar = _erisim.TakipAnahtariniYenile();
        BaglantiyiGoster();
        VeriOlaylari.Bildir(this);
    }

    private void TemayiUygula()
    {
        var renk = TasarimRenkleri.Secili;
        _lblAlt.Appearance.ForeColor = _lblYenileAciklama.Appearance.ForeColor = renk.Metin2;
        foreach (var kart in new[] { _qrKarti, _yayinKarti, _yenileKarti })
            kart.TemayiUygula();
        Boya(_btnDuyuru, "megaphone");
        Boya(_btnYenile, "refresh-cw");
        BaglantiyiGoster();
        _qr.Invalidate();
    }

    private void Yerlestir()
    {
        int O(int piksel) => LogicalToDeviceUnits(piksel);
        if (ClientSize.Width < O(300) || ClientSize.Height < O(300))
            return;

        int sol = O(22), sag = ClientSize.Width - O(24), p = O(16);
        int duyuru = Genislik(_btnDuyuru);
        _btnDuyuru.Bounds = new Rectangle(sag - duyuru, O(10), duyuru, O(36));
        _lblBaslik.Bounds = new Rectangle(sol, O(4), _btnDuyuru.Left - sol - O(8), O(34));
        _lblAlt.Bounds = new Rectangle(sol, O(38), _btnDuyuru.Left - sol - O(8), O(20));

        int y = O(74), yukseklik = ClientSize.Height - y - O(18);
        int solKart = (sag - sol - O(20)) / 2;
        int qr = Math.Max(O(120), Math.Min(solKart - 2 * p, yukseklik - 2 * p - O(36) * 2 - O(12) - O(8)));
        _qrKarti.Bounds = new Rectangle(sol, y, solKart, Math.Min(yukseklik, qr + 2 * p + O(36) * 2 + O(20)));
        _qr.Bounds = new Rectangle((solKart - qr) / 2, p, qr, qr);
        int satir = p + qr + O(12);
        _txtAdres.Bounds = new Rectangle(p, satir, solKart - 2 * p, O(36));
        satir += O(44);
        int dugme = (solKart - 2 * p - O(8)) / 2;
        _btnKopyala.Bounds = new Rectangle(p, satir, dugme, O(36));
        _btnWhatsApp.Bounds = new Rectangle(p + dugme + O(8), satir, dugme, O(36));

        int sagX = sol + solKart + O(20), sagKart = sag - sagX;
        _yayinKarti.Bounds = new Rectangle(sagX, y, sagKart, O(YayinPaneli.Yukseklik) + 2 * p + O(34));
        _lblYayin.Bounds = new Rectangle(p, p, sagKart - 2 * p, O(26));
        _panel.Bounds = new Rectangle(p, p + O(34), sagKart - 2 * p, O(YayinPaneli.Yukseklik));

        _yenileKarti.Bounds = new Rectangle(sagX, _yayinKarti.Bottom + O(20), sagKart, O(172));
        _lblYenile.Bounds = new Rectangle(p, p, sagKart - 2 * p, O(26));
        _lblYenileAciklama.Bounds = new Rectangle(p, p + O(32), sagKart - 2 * p, O(62));
        _btnYenile.Bounds = new Rectangle(p, _yenileKarti.Height - p - O(36), Genislik(_btnYenile), O(36));
    }
}
