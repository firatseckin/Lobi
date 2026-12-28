using DevExpress.XtraGrid;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using static Lobi.UI.Yardimcilar.ProfilBilesenleri;

namespace Lobi.UI.Formlar;

/// <summary>
/// Takım profili: rozet ve form, maç istatistikleri, kadro (MVP sayılarıyla), turnuva sonuçları,
/// transferler ve tüm maçlar. Satırlara çift tıklayınca ilgili oyuncu profili ya da fikstür açılır.
/// </summary>
public class TakimProfiliFormu : ProfilFormu
{
    private const int RozetBoyutu = 28;

    private readonly ProfilServisi _servis = new();
    private readonly IstatistikServisi _istatistikServisi = new();
    private readonly IstatistikSeridi _istatistikler = new();
    private readonly FormSeridi _form = new();
    private readonly OzetKarti _kartMac;
    private readonly OzetKarti _kartOran;
    private readonly OzetKarti _kartKupa;
    private readonly OzetKarti _kartSiradaki;
    private readonly GridControl _listeKadro;
    private readonly GridControl _listeTurnuvalar;
    private readonly GridControl _listeTransferler;
    private readonly GridControl _listeMaclar;
    private TakimProfili? _profil;

    public TakimProfiliFormu(int takimId)
        : this(takimId,
            new OzetKarti("Maç", () => MarkaRenkleri.Mor),
            new OzetKarti("Galibiyet oranı", () => MarkaRenkleri.Yesil),
            new OzetKarti("Kupa", () => MarkaRenkleri.Altin),
            new OzetKarti("Sıradaki maç", () => MarkaRenkleri.Mavi))
    {
    }

    private TakimProfiliFormu(int takimId, OzetKarti mac, OzetKarti oran, OzetKarti kupa, OzetKarti siradaki)
        : base(mac, oran, kupa, siradaki)
    {
        TakimId = takimId;
        Text = "Takım profili";
        (_kartMac, _kartOran, _kartKupa, _kartSiradaki) = (mac, oran, kupa, siradaki);

        Avatar.Width = RozetCizici.Genislik(AvatarBoyutu);
        BaslikAltKontrolu = _form;
        Controls.Add(_form);

        Buton("Düzenle", Simgeler.Duzenle, Duzenle);

        _listeKadro = Liste("Kadroda oyuncu yok", 52, 32, s => OyuncuProfiliFormu.Ac(ParentForm, s.Anahtar), LogicalToDeviceUnits(130));
        _listeTurnuvalar = Liste("Henüz bir turnuvaya katılmadı", 52, 0, s => FiksturFormu.Ac(ParentForm, s.Anahtar), 150);
        _listeTransferler = Liste("Transfer kaydı yok", 52, 0, s => OyuncuProfiliFormu.Ac(ParentForm, s.Anahtar), 140);
        _listeMaclar = Liste("Henüz maç yok", 54, RozetCizici.Genislik(RozetBoyutu), s => FiksturFormu.Ac(ParentForm, s.Anahtar), 150);

        SatirEkle(LogicalToDeviceUnits(IstatistikSeridi.GrupYuksekligi), (Grup("İstatistikler", _istatistikler), 1f));
        SatirEkle(330,
            (Grup("Kadro", _listeKadro), 1f),
            (Grup("Turnuvalar", _listeTurnuvalar), 1f),
            (Grup("Transferler", _listeTransferler), 1f));
        SatirEkle(300, (Grup("Maçlar", _listeMaclar), 1f));

        _kartMac.Click += (_, _) => _listeMaclar.Focus();
        _kartKupa.Click += (_, _) => _listeTurnuvalar.Focus();
        _kartSiradaki.Click += (_, _) =>
        {
            if (_profil?.SiradakiMac is { } mac)
                FiksturFormu.Ac(ParentForm, mac.TurnuvaId);
        };
    }

    public int TakimId { get; }

    /// <summary>Takımın profilini açar; zaten açıksa ona geçer.</summary>
    public static void Ac(Form? anaForm, int takimId)
    {
        (anaForm as AnaForm)?.EkranGoster(f => f.TakimId == takimId, () => new TakimProfiliFormu(takimId), out _);
    }

    public override void VerileriYenile() => KayitYoksaKapat(Yukle);

    private void Yukle()
    {
        var p = _servis.TakimProfili(TakimId);
        _profil = p;
        var takim = p.Takim;

        Text = takim.Ad;
        Avatar.Image = RozetCizici.TakimLogosu(takim, AvatarBoyutu * 2);
        LblBaslik.Text = Html(takim.Ad);
        LblAlt.Text = Soluk($"{Html(takim.Oyun.Ad)}  •  {Html(takim.Kisaltma)}  •  {takim.Oyuncular.Count} oyuncu  •  " +
                           $"{p.Turnuvalar.Count} turnuva");
        _form.Sonuclar = p.SonBesMac;

        var ist = p.Istatistik;
        _kartMac.Deger = ist.Mac.ToString();
        _kartMac.AltYazi = ist.Mac == 0 ? "Henüz maç oynamadı" : $"{ist.Galibiyet} G  •  {ist.Beraberlik} B  •  {ist.Maglubiyet} M";
        _kartOran.Deger = ist.GalibiyetYuzdesi is int yuzde ? $"%{yuzde}" : "–";
        _kartOran.AltYazi = ist.Mac == 0 ? string.Empty : $"Skor toplamı {ist.Alinan} - {ist.Verilen}";
        _kartKupa.Deger = p.SampiyonlukSayisi.ToString();
        _kartKupa.AltYazi = p.Turnuvalar.FirstOrDefault(t => t.Sampiyon) is { } kupa
            ? $"Son: {kupa.Ad}"
            : "Henüz kupa yok";

        if (p.SiradakiMac is { } siradaki)
        {
            _kartSiradaki.Deger = $"vs {siradaki.Rakip.Kisaltma}";
            _kartSiradaki.AltYazi = $"{siradaki.TurAdi}  •  {siradaki.Tarih?.ToString("dd MMM, HH:mm", Turkce)}";
        }
        else
        {
            _kartSiradaki.Deger = "–";
            _kartSiradaki.AltYazi = "Planlanmış maç yok";
        }

        var brans = takim.Oyun.Brans;
        var istatistikler = _istatistikServisi.TakimIstatistikleri(TakimId);
        IstatistikleriGoster(brans, ist, istatistikler);
        // Kadro satırında yer dar: saha sporunda gol ve asist, e-sporda kill ve K/D.
        var kisaAlanlar = brans.KrallikAlanlari.Where(a => a.YuksekIyi && (brans.GolOlayiKullanir || a.Kod != "A")).ToList();

        _listeKadro.DataSource = p.Kadro.Select(k => new ProfilSatiri(
            k.Oyuncu.Id,
            RozetCizici.OyuncuKarosu(BasHarfler(k.Oyuncu.Nick), takim.RozetRengi, 32),
            $"<b>{Html(k.Oyuncu.Nick)}</b><br>{KucukSoluk(Html(k.Oyuncu.Rol ?? "Rol belirtilmedi"))}",
            string.Join("<br>", new[]
            {
                k.MvpSayisi > 0 ? $"<color={AltinRenk}>★ {k.MvpSayisi} MVP</color>" : null,
                istatistikler.Oyuncular.TryGetValue(k.Oyuncu.Id, out var ozet) && ozet.Toplamlar.Values.Any(v => v > 0)
                    ? KucukSoluk(Metinler.Degerler(kisaAlanlar, ozet.Toplamlar))
                    : null
            }.OfType<string>()))).ToList();

        _listeTurnuvalar.DataSource = p.Turnuvalar.Select(t => new ProfilSatiri(
            t.TurnuvaId,
            null,
            $"<b>{Html(t.Ad)}</b><br>{KucukSoluk($"{Html(t.FormatAdi)}  •  {t.Baslangic.ToString("dd MMM yyyy", Turkce)}")}",
            t.Sampiyon ? $"<color={AltinRenk}><b>★ Şampiyon</b></color>"
                : t.Sonuc == "Finalist" ? $"<b>{t.Sonuc}</b>"
                : t.DevamEdiyor ? t.Sonuc
                : Soluk(t.Sonuc))).ToList();

        _listeTransferler.DataSource = p.Transferler.Select(t => new ProfilSatiri(
            t.OyuncuId,
            null,
            t.Gelen
                ? $"<color={YesilRenk}>→</color> <b>{Html(t.OyuncuNick)}</b> katıldı<br>" +
                  KucukSoluk(t.DigerTakim is null ? "Kadroya eklendi" : $"{Html(t.DigerTakim)} takımından")
                : $"<color={KirmiziRenk}>←</color> <b>{Html(t.OyuncuNick)}</b> ayrıldı<br>" +
                  KucukSoluk($"{Html(t.DigerTakim)} takımına"),
            Soluk(t.Tarih.ToString("dd MMM yyyy", Turkce)))).ToList();

        // Önce oynanmış maçlar (en yeni başta), sonra oynanacaklar (en yakını başta).
        var siraliMaclar = p.Maclar.Where(m => m.Sonuc != MacSonucu.Oynanmadi)
            .Concat(p.Maclar.Where(m => m.Sonuc == MacSonucu.Oynanmadi).OrderBy(m => m.Tarih ?? DateTime.MaxValue));
        _listeMaclar.DataSource = siraliMaclar.Select(m => new ProfilSatiri(
            m.TurnuvaId,
            RozetCizici.TakimLogosu(m.Rakip, RozetBoyutu),
            MacMetni(m, takimiGoster: false),
            m.Sonuc == MacSonucu.Oynanmadi
                ? Soluk(m.Tarih?.ToString("dd MMM HH:mm", Turkce) ?? "planlandı")
                : SonucHarfi(m.Sonuc) + (m.MvpNick is null ? string.Empty : $"<br><size=-1><color={AltinRenk}>★ {Html(m.MvpNick)}</color></size>")))
            .ToList();

        Yerlestir();
    }

    private void IstatistikleriGoster(Brans brans, Istatistik ist, TakimIstatistikleri istatistikler)
    {
        var karolar = new List<IstatistikKarosu>();
        if (ist.Mac > 0)
        {
            string MacBasina(int toplam) => $"maç başına {Metinler.Deger(string.Empty, Math.Round((decimal)toplam / ist.Mac, 2))}";
            karolar.Add(new(ist.Alinan.ToString(), brans.HaritaKullanir ? "Kazandığı harita" : "Attığı gol", MacBasina(ist.Alinan)));
            karolar.Add(new(ist.Verilen.ToString(), brans.HaritaKullanir ? "Kaybettiği harita" : "Yediği gol", MacBasina(ist.Verilen)));
            foreach (var lider in istatistikler.Liderler)
            {
                karolar.Add(new(Metinler.Deger(lider.Alan.Kod, lider.Deger), lider.Nick,
                    lider.Alan.Kod == "KD" ? "en yüksek K/D" : $"en çok {Metinler.KucukAd(lider.Alan)}"));
            }
        }

        _istatistikler.Goster(karolar, "Takımın oynanmış maçı yok. Sonuçlar girildikçe skor toplamları ve öne çıkan oyuncular burada görünür.");
    }

    private void Duzenle()
    {
        var takim = new TakimServisi().Getir(TakimId)
            ?? throw new DogrulamaHatasi("Takım bulunamadı; silinmiş olabilir.");
        using var form = new TakimDuzenleFormu(takim);
        if (form.ShowDialog(this) != DialogResult.OK)
            return;

        VerileriYenile();
        VeriOlaylari.Bildir(this);
    }
}
