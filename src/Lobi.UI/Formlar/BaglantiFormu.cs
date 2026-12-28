using DevExpress.Utils;
using DevExpress.XtraEditors;
using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using Lobi.Web;
using static Lobi.UI.Yardimcilar.EkranOgeleri;

namespace Lobi.UI.Formlar;

/// <summary>
/// Tek bir bağlantıyı paylaşma penceresi: karekod, kopyalanabilir adres, isteğe bağlı hazır WhatsApp mesajı ve
/// telefonlara açma düğmeleri. Hakem bağlantısı ve takım daveti bu pencereyi kullanır.
/// </summary>
public class BaglantiFormu : XtraForm
{
    private const int Genislik = 460;
    private const int Kenar = 24;
    private const int QrBoyutu = 248;

    private readonly WebYayini _yayin;
    private readonly ErisimTuru _tur;
    private readonly Func<string>? _yenile;
    private readonly string _baslik;
    private readonly string? _mesaj;
    private readonly QrGorunumu _qr = new();
    private readonly TextEdit _txtAdres = new();
    private readonly SimpleButton _btnKopyala;
    private readonly SimpleButton _btnWhatsApp;
    private string _anahtar;

    /// <param name="baslik">Karekodun üstündeki ad (maç, takım).</param>
    /// <param name="mesaj">WhatsApp'ta bağlantının üstüne yazılacak metin; null ise paylaş düğmesi yoktur.</param>
    /// <param name="yenile">Eski bağlantıyı kapatıp yeni anahtarı döndürür; null ise yenileme düğmesi yoktur.</param>
    internal BaglantiFormu(string pencere, string baslik, string aciklama, ErisimTuru tur, string anahtar, string? mesaj,
        WebYayini yayin, Func<string>? yenile = null)
    {
        (_yayin, _tur, _anahtar, _baslik, _mesaj, _yenile) = (yayin, tur, anahtar, baslik, mesaj, yenile);
        Text = pencere;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;

        var lblBaslik = Baslik(baslik);
        lblBaslik.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        var lblAciklama = Paragraf(aciklama);
        lblAciklama.Appearance.ForeColor = TasarimRenkleri.Secili.Metin2;
        lblAciklama.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        _txtAdres.Properties.ReadOnly = true;
        _txtAdres.Properties.AutoHeight = false;
        _txtAdres.AccessibleName = $"{pencere} adresi";
        _btnKopyala = Dugme(this, "Kopyala", Kopyala);
        _btnWhatsApp = Dugme(this, "WhatsApp'ta paylaş", () =>
        {
            if (_yayin.TelefonBaglantisi(_tur, _anahtar) is { } baglanti)
                Paylas.WhatsApp(AiDuyuruServisi.BaglantiEkle(_mesaj!, baglanti));
        });
        var btnKapat = new SimpleButton { Text = "Kapat", DialogResult = DialogResult.Cancel };
        CancelButton = btnKapat;
        var panel = new YayinPaneli(yayin);
        panel.DurumDegisti += BaglantiyiGoster;

        const int ic = Genislik - 2 * Kenar;
        int y = 18;
        Yerlestir(lblBaslik, Kenar, y, ic, 26);
        Yerlestir(lblAciklama, Kenar, y += 30, ic, 40);
        Yerlestir(_qr, (Genislik - QrBoyutu) / 2, y += 48, QrBoyutu, QrBoyutu);
        Yerlestir(_txtAdres, Kenar, y += QrBoyutu + 14, ic - 108, 36);
        Yerlestir(_btnKopyala, Kenar + ic - 100, y, 100, 36);
        Yerlestir(panel, Kenar, y += 50, ic, YayinPaneli.Yukseklik - 20);
        y += YayinPaneli.Yukseklik - 20 + 8;
        if (mesaj is not null)
            Yerlestir(_btnWhatsApp, Kenar, y, 190, 36);
        if (yenile is not null)
        {
            var btnYenile = Dugme(this, "Bağlantıyı yenile", BaglantiyiYenile);
            btnYenile.ToolTip = "Kod istemediğin birinin eline geçtiyse: eski kod çalışmaz olur.";
            Boya(btnYenile, "refresh-cw");
            Yerlestir(btnYenile, Kenar, y, 190, 36);
        }

        Yerlestir(btnKapat, Kenar + ic - 100, y, 100, 36);
        ClientSize = LogicalToDeviceUnits(new Size(Genislik, y + 36 + 18));
        BaglantiyiGoster();
    }

    /// <summary>Maçın hakem bağlantısını gösterir.</summary>
    public static void Hakem(Form sahip, int macId)
    {
        var mac = new MacServisi().Getir(macId)
            ?? throw new DogrulamaHatasi("Maç bulunamadı; turnuvası silinmiş olabilir. Listeyi yenileyin.");
        if (mac.Durum == MacDurumu.Oynandi)
            throw new DogrulamaHatasi("Bu maç oynandı; hakem girişi yalnızca bitmemiş maçta kullanılır.");

        using var form = new BaglantiFormu("Hakem QR'ı", $"{mac.Takim1.Ad} - {mac.Takim2.Ad}",
            "Hakem bu kodu okutunca maçın skorunu telefonundan girer. Bağlantı yalnızca bu maç içindir.",
            ErisimTuru.Hakem, new ErisimServisi().HakemAnahtari(macId), mesaj: null, WebYayini.Ortak,
            yenile: () => new ErisimServisi().HakemAnahtariniYenile(macId));
        form.ShowDialog(sahip);
    }

    /// <summary>Kayıtlı takım için turnuvaya davet bağlantısı üretip gösterir.</summary>
    public static void Davet(Form sahip, Takim takim, KayitTurnuvasi turnuva)
    {
        string anahtar = new KayitServisi().TakimDavetEt(turnuva.Id, takim.Id);
        using var form = new BaglantiFormu("Takım daveti", takim.Ad,
            $"{turnuva.Ad} daveti. Kaptan bağlantıdan katılımı onaylar, takım Başvurular ekranına düşer.",
            ErisimTuru.TakimDaveti, anahtar, HazirMesaj.Davet(takim.Ad, turnuva.Ad), WebYayini.Ortak);
        form.ShowDialog(sahip);
    }

    /// <summary>Adres tünel açılıp kapandıkça değişir; olaydan değil yayının özelliklerinden okunur.</summary>
    private void BaglantiyiGoster()
    {
        string? telefon = _yayin.TelefonBaglantisi(_tur, _anahtar);
        _qr.Goster(telefon, _baslik);
        string adres = _yayin.Baglanti(_tur, _anahtar) ?? string.Empty;
        if (_txtAdres.Text != adres)
        {
            _txtAdres.Text = adres;
            _btnKopyala.Text = "Kopyala";
        }

        _btnKopyala.Enabled = adres.Length > 0;
        _btnWhatsApp.Enabled = telefon is not null;
        Boya(_btnKopyala, null);
        Boya(_btnWhatsApp, "message-circle");
    }

    private void BaglantiyiYenile()
    {
        if (XtraMessageBox.Show(this,
                "Eski kodu okutmuş telefon artık skor giremez; hakemin yeni kodu okutması gerekir.\n\nBağlantı yenilensin mi?",
                "Bağlantıyı yenile", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        _anahtar = _yenile!();
        BaglantiyiGoster();
    }

    private void Kopyala()
    {
        Paylas.Kopyala(_txtAdres.Text);
        _btnKopyala.Text = "Kopyalandı";
    }

    private void Yerlestir(Control kontrol, int x, int y, int genislik, int yukseklik)
    {
        kontrol.Bounds = new Rectangle(
            LogicalToDeviceUnits(x), LogicalToDeviceUnits(y), LogicalToDeviceUnits(genislik), LogicalToDeviceUnits(yukseklik));
        Controls.Add(kontrol);
    }
}
