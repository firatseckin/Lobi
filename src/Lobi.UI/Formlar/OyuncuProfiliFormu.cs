using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using Lobi.Business.Servisler;
using Lobi.Business.YapayZeka;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using static Lobi.UI.Yardimcilar.ProfilBilesenleri;

namespace Lobi.UI.Formlar;

/// <summary>
/// Oyuncu profili ("kim kimdir"): kariyer dönemleri, maç istatistikleri, MVP ve kupalar, son maçlar
/// ve elle yazılan ya da AI ile önerilen biyografi.
/// </summary>
public class OyuncuProfiliFormu : ProfilFormu, IYarimIs
{
    private const int RozetBoyutu = 28;

    /// <summary>"Son 5 maçta 1.24 K/D" karosunun baktığı maç sayısı.</summary>
    private const int SonMacSayisi = 5;

    private readonly ProfilServisi _servis = new();
    private readonly IstatistikServisi _istatistikServisi = new();
    private readonly IstatistikSeridi _istatistikler = new();
    private readonly OyuncuServisi _oyuncuServisi = new();
    private readonly OzetKarti _kartMac;
    private readonly OzetKarti _kartOran;
    private readonly OzetKarti _kartMvp;
    private readonly OzetKarti _kartKupa;
    private readonly LabelControl _lblTakimda = new() { AllowHtmlString = true, Cursor = Cursors.Hand };
    private readonly GridControl _listeKariyer;
    private readonly GridControl _listeMaclar;
    private readonly MemoEdit _memo = new() { Dock = DockStyle.Fill };
    private readonly SimpleButton _btnAi = new() { Text = "AI ile tanıtım yaz", Size = new Size(170, 34) };
    private readonly SimpleButton _btnKaydet = new() { Text = "Kaydet", Size = new Size(110, 34) };
    private readonly LabelControl _lblDurum = new() { AllowHtmlString = true };
    private readonly MarqueeProgressBarControl _ilerleme = new() { Size = new Size(120, 14), Visible = false };
    private OyuncuProfili? _profil;
    private CancellationTokenSource? _iptal;
    private bool _degisti;
    private bool _yukleniyor;

    public OyuncuProfiliFormu(int oyuncuId)
        : this(oyuncuId,
            new OzetKarti("Maç", () => MarkaRenkleri.Mor),
            new OzetKarti("Galibiyet oranı", () => MarkaRenkleri.Yesil),
            new OzetKarti("MVP", () => MarkaRenkleri.Altin),
            new OzetKarti("Kupa", () => MarkaRenkleri.Mavi))
    {
    }

    private OyuncuProfiliFormu(int oyuncuId, OzetKarti mac, OzetKarti oran, OzetKarti mvp, OzetKarti kupa)
        : base(mac, oran, mvp, kupa)
    {
        OyuncuId = oyuncuId;
        Text = "Oyuncu profili";
        (_kartMac, _kartOran, _kartMvp, _kartKupa) = (mac, oran, mvp, kupa);

        BaslikAltKontrolu = _lblTakimda;
        Controls.Add(_lblTakimda);
        _lblTakimda.Click += (_, _) => TakimProfiliniAc();

        Buton("Düzenle", Simgeler.Duzenle, Duzenle);
        Buton("Takım profili", Simgeler.Takim, TakimProfiliniAc);

        _listeKariyer = Liste("Kariyer bilgisi yok", 56, RozetCizici.Genislik(RozetBoyutu), s =>
        {
            if (s.Anahtar > 0)
                TakimProfiliFormu.Ac(ParentForm, s.Anahtar);
        }, 110);
        _listeMaclar = Liste("Henüz maçı yok", 54, RozetCizici.Genislik(RozetBoyutu), s => FiksturFormu.Ac(ParentForm, s.Anahtar), 150);

        SatirEkle(LogicalToDeviceUnits(IstatistikSeridi.GrupYuksekligi), (Grup("İstatistikler", _istatistikler), 1f));
        SatirEkle(330, (Grup("Kariyer", _listeKariyer), 1f), (BiyografiGrubu(), 1.25f));
        SatirEkle(280, (Grup("Son maçlar", _listeMaclar), 1f));

        _kartMac.Click += (_, _) => _listeMaclar.Focus();

        FormClosing += (_, e) =>
        {
            if (_degisti && XtraMessageBox.Show(this, "Biyografide kaydedilmemiş değişiklik var. Yine de kapatılsın mı?",
                    "Oyuncu profili", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                e.Cancel = true;
            else
                _iptal?.Cancel();
        };
    }

    public int OyuncuId { get; }

    public bool YarimIsVar => _degisti || _iptal is not null;

    /// <summary>Oyuncunun profilini açar; zaten açıksa ona geçer.</summary>
    public static void Ac(Form? anaForm, int oyuncuId)
    {
        (anaForm as AnaForm)?.EkranGoster(f => f.OyuncuId == oyuncuId, () => new OyuncuProfiliFormu(oyuncuId), out _);
    }

    public override void VerileriYenile() => KayitYoksaKapat(Yukle);

    private GroupControl BiyografiGrubu()
    {
        _memo.Properties.MaxLength = Oyuncu.BiyografiSiniri;
        _memo.Properties.NullValuePrompt = "Bu oyuncu hakkında kısa bir tanıtım yazın ya da \"AI ile tanıtım yaz\"a basın.";
        _memo.Properties.NullValuePromptShowForEmptyValue = true;
        _memo.Properties.ScrollBars = ScrollBars.Vertical;
        _memo.Properties.Appearance.Font = new Font("Segoe UI", 10.5f);
        _memo.EditValueChanged += (_, _) =>
        {
            if (!_yukleniyor)
                _degisti = true;
            SayaciGoster();
        };

        _btnAi.ImageOptions.SvgImage = Simgeler.Getir(Simgeler.YapayZeka);
        _btnKaydet.ImageOptions.SvgImage = Simgeler.Getir(Simgeler.Onayla);
        foreach (var buton in new[] { _btnAi, _btnKaydet })
            buton.ImageOptions.SvgImageSize = new Size(16, 16);
        _btnAi.Click += async (_, _) => await TanitimYazAsync();
        _btnKaydet.Click += (_, _) => Islem.Guvenli(this, BiyografiyiKaydet);

        var alt = new PanelControl { Dock = DockStyle.Bottom, Height = 52, BorderStyle = BorderStyles.NoBorder };
        _btnAi.Location = new Point(8, 9);
        _btnKaydet.Location = new Point(_btnAi.Right + 8, 9);
        _ilerleme.Location = new Point(_btnKaydet.Right + 14, 19);
        _lblDurum.Location = new Point(_btnKaydet.Right + 14, 17);
        alt.Controls.AddRange(new Control[] { _btnAi, _btnKaydet, _ilerleme, _lblDurum });

        var grup = Grup("Biyografi", _memo);
        grup.Controls.Add(alt);
        _memo.BringToFront();
        return grup;
    }

    private void Yukle()
    {
        var p = _servis.OyuncuProfili(OyuncuId);
        _profil = p;
        var o = p.Oyuncu;
        var takim = o.Takim;

        Text = o.Nick;
        Avatar.Image = RozetCizici.OyuncuKarosu(BasHarfler(o.Nick), takim.RozetRengi, AvatarBoyutu * 2);
        LblBaslik.Text = Html(o.Nick);
        string rol = o.Rol is null ? string.Empty : $"{Html(o.Rol)}  •  ";
        LblAlt.Text = Soluk($"{rol}{Html(takim.Ad)}  •  {Html(takim.Oyun.Ad)}");

        var guncel = p.Kariyer[0];
        _lblTakimda.Text = guncel.Baslangic is DateTime bas
            ? $"<color={Gri}>{Html(takim.Kisaltma)} formasıyla</color> <b>{AyYil(bas)}</b> <color={Gri}>tarihinden beri ({Sure(bas, DateTime.Now)})</color>"
            : $"<color={Gri}>{Html(takim.Kisaltma)} formasıyla (uygulamadaki kayıtlardan önce katıldı)</color>";

        var ist = p.Istatistik;
        _kartMac.Deger = ist.Mac.ToString();
        _kartMac.AltYazi = ist.Mac == 0 ? "Henüz maçı yok" : $"{ist.Galibiyet} G  •  {ist.Beraberlik} B  •  {ist.Maglubiyet} M";
        _kartOran.Deger = ist.GalibiyetYuzdesi is int yuzde ? $"%{yuzde}" : "–";
        _kartOran.AltYazi = ist.Mac == 0 ? string.Empty : $"Skor toplamı {ist.Alinan} - {ist.Verilen}";
        _kartMvp.Deger = p.MvpSayisi.ToString();
        _kartMvp.AltYazi = p.MvpSayisi == 0 ? "Henüz MVP seçilmedi" : "kez maçın oyuncusu";
        _kartKupa.Deger = p.Kupalar.Count.ToString();
        _kartKupa.AltYazi = p.Kupalar.Count == 0 ? "Henüz kupa yok" : p.Kupalar[^1];

        IstatistikleriGoster(takim.Oyun.Brans, p.IstatistikOzeti);

        _listeKariyer.DataSource = p.Kariyer.Select(d => new ProfilSatiri(
            d.Takim?.Id ?? 0,
            d.Takim is not null ? RozetCizici.TakimLogosu(d.Takim, RozetBoyutu) : RozetCizici.Plaka(BasHarfler(d.TakimAdi), "#6B7280", RozetBoyutu),
            $"<b>{Html(d.TakimAdi)}</b>{(d.Guncel ? $"  <color={YesilRenk}><size=-1>şu anki takımı</size></color>" : string.Empty)}{(d.Takim is null ? KucukSoluk("  (silinmiş takım)") : string.Empty)}<br>" +
            KucukSoluk($"{(d.Baslangic is DateTime b ? AyYil(b) : "Kayıtlardan önce")}  –  {(d.Bitis is DateTime e ? AyYil(e) : "bugün")}"),
            d.Baslangic is DateTime db ? Soluk(Sure(db, d.Bitis ?? DateTime.Now)) : null)).ToList();

        bool takimiGoster = p.Maclar.Select(m => m.Takim.Id).Distinct().Count() > 1;
        _listeMaclar.DataSource = p.Maclar.Select(m => new ProfilSatiri(
            m.TurnuvaId,
            RozetCizici.TakimLogosu(m.Rakip, RozetBoyutu),
            MacMetni(m, takimiGoster),
            SonucHarfi(m.Sonuc) + (m.MvpOyuncuId == OyuncuId
                ? $"<br><size=-1><color={AltinRenk}><b>★ MVP</b></color></size>"
                : m.MvpNick is null ? string.Empty : $"<br>{KucukSoluk($"MVP: {Html(m.MvpNick)}")}"))).ToList();

        // Kullanıcının yazdığı kaydedilmemiş metin, başka ekrandan gelen yenilemeyle silinmesin.
        if (!_degisti)
        {
            _yukleniyor = true;
            _memo.EditValue = o.Biyografi;
            _yukleniyor = false;
        }

        SayaciGoster();
        Yerlestir();
    }

    private void IstatistikleriGoster(Brans brans, OyuncuIstatistikOzeti ozet)
    {
        var karolar = new List<IstatistikKarosu>();
        if (ozet.MacSayisi > 0)
        {
            foreach (var alan in brans.IstatistikAlanlari)
                karolar.Add(new(Metinler.Deger(alan.Kod, ozet.Toplamlar[alan.Kod]), alan.Ad, $"maç başına {Metinler.Deger(alan.Kod, ozet.MacBasina[alan.Kod])}"));
            foreach (var oran in brans.KrallikAlanlari.Except(brans.IstatistikAlanlari))
                karolar.Add(new(Metinler.Deger(oran.Kod, ozet.Toplamlar[oran.Kod]), oran.Ad, "bütün maçlarında"));

            // Az maçı olanda "son 5 maç" toplamın aynısıdır; ayrıca yazılmaz.
            if (ozet.MacSayisi > SonMacSayisi)
            {
                var alan = brans.KrallikAlanlari.Except(brans.IstatistikAlanlari).FirstOrDefault() ?? brans.IstatistikAlanlari[0];
                var son = _istatistikServisi.OyuncuOzeti(OyuncuId, SonMacSayisi);
                karolar.Add(new(Metinler.Deger(alan.Kod, son.Toplamlar[alan.Kod]), alan.Ad, $"son {SonMacSayisi} maçta"));
            }

            karolar.Add(new(ozet.MacSayisi.ToString(), "Maç", brans.TakimMaclariSayilir ? "takımdayken oynanan" : "istatistiği girilen"));
        }

        _istatistikler.Goster(karolar, brans.GolOlayiKullanir
            ? "Takımının oynanmış maçı yok. Gol ve asistler, maçta girilen gollerden kendiliğinden sayılır."
            : "Bu oyuncu için henüz kill, death ve asist girilmedi. Maçın sonuç penceresindeki oyuncu tablosuna yazılınca burada görünür.");
    }

    private void SayaciGoster()
    {
        if (_iptal is not null)
            return;
        int uzunluk = _memo.Text.Length;
        string durum = _degisti ? $"<color={AltinRenk}>Kaydedilmedi</color>  •  " : string.Empty;
        _lblDurum.Text = $"{durum}<color={Gri}>{uzunluk} / {Oyuncu.BiyografiSiniri}</color>";
    }

    private void BiyografiyiKaydet()
    {
        _oyuncuServisi.BiyografiKaydet(OyuncuId, _memo.Text);
        _degisti = false;
        VerileriYenile();
        VeriOlaylari.Bildir(this);
        _lblDurum.Text = $"<color={YesilRenk}>Kaydedildi</color>";
    }

    private async Task TanitimYazAsync()
    {
        if (_iptal is not null)
            return;

        try
        {
            var ayarlar = YapayZekaAyarlari.Yukle();
            if (!ayarlar.AnahtarVar)
            {
                using (var form = new YapayZekaAyarFormu())
                    form.ShowDialog(this);
                ayarlar = YapayZekaAyarlari.Yukle();
                if (!ayarlar.AnahtarVar)
                    return;
            }

            if (!string.IsNullOrWhiteSpace(_memo.Text) &&
                XtraMessageBox.Show(this, "Mevcut biyografinin yerine AI'ın önerisi yazılacak (kaydetmeden önce düzenleyebilirsiniz). Devam edilsin mi?",
                    "AI ile tanıtım", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            var servis = new AiTanitimServisi(ayarlar.ServisOlustur());
            Mesgul(true);
            _iptal = new CancellationTokenSource();
            string oneri = await servis.TanitimYazAsync(OyuncuId, _iptal.Token);
            if (IsDisposed)
                return;

            _memo.EditValue = oneri;
            _degisti = true;
        }
        catch (OperationCanceledException)
        {
            // Ekran kapatıldı.
        }
        catch (YapayZekaHatasi ex)
        {
            if (!IsDisposed)
                XtraMessageBox.Show(this, ex.Message, "AI ile tanıtım", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (DogrulamaHatasi ex)
        {
            if (!IsDisposed)
                XtraMessageBox.Show(this, ex.Message, "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                XtraMessageBox.Show(this, "Tanıtım yazılamadı:\n\n" + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _iptal?.Dispose();
            _iptal = null;
            if (!IsDisposed)
            {
                Mesgul(false);
                if (_degisti && !string.IsNullOrEmpty(_memo.Text))
                    _lblDurum.Text = $"<color={AltinRenk}>Öneri hazır; okuyup düzenleyin, sonra Kaydet'e basın.</color>";
            }
        }
    }

    private void Mesgul(bool mesgul)
    {
        _btnAi.Enabled = _btnKaydet.Enabled = !mesgul;
        _memo.Properties.ReadOnly = mesgul;
        _ilerleme.Visible = mesgul;
        _lblDurum.Visible = !mesgul;
        if (!mesgul)
            SayaciGoster();
    }

    private void TakimProfiliniAc()
    {
        if (_profil is not null)
            TakimProfiliFormu.Ac(ParentForm, _profil.Oyuncu.TakimId);
    }

    private void Duzenle()
    {
        var oyuncu = _oyuncuServisi.Getir(OyuncuId)
            ?? throw new DogrulamaHatasi("Oyuncu bulunamadı; silinmiş olabilir.");

        // Düzenleme penceresi biyografiyi de kaydeder; ekrandaki kaydedilmemiş metin kaybolmasın.
        if (_degisti)
            oyuncu.Biyografi = _memo.Text;

        using var form = new OyuncuDuzenleFormu(oyuncu, null);
        if (form.ShowDialog(this) != DialogResult.OK)
            return;

        _degisti = false;
        VerileriYenile();
        VeriOlaylari.Bildir(this);
    }
}
