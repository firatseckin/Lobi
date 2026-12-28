using DevExpress.Utils;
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
/// Maç önü ve takım karşılaştırma ekranı. Bir maç seçilirse iki takımı o maç için karşılaştırır ve
/// AI tahmini yapılabilir; yalnızca iki takım seçilirse serbest karşılaştırma yapar.
/// Lobi endeksi (Elo) favorisi ve oranı, taraftar tahmini, ölçüt ölçüt karşılaştırma, aralarındaki maçlar ve
/// AI'ın isabeti gösterilir; maçtan sonra endeks, AI ve taraftardan kimin bildiği görünür.
/// </summary>
public class MacOnuFormu : XtraForm, IOylariGosteren
{
    private const int Kenar = 18;
    private const int Aralik = 14;
    private const int AvatarBoyutu = 76;
    private const int EnAzGenislik = 1000;

    private readonly KarsilastirmaServisi _servis = new();
    private readonly MacServisi _macServisi = new();
    private readonly TakimServisi _takimServisi = new();
    private readonly TaraftarServisi _taraftarServisi = new();

    private readonly PanelControl _secimPaneli = new() { Dock = DockStyle.Top, Height = 62, BorderStyle = BorderStyles.NoBorder };
    private readonly LookUpEdit _lkpMac = new();
    private readonly LookUpEdit _lkpTakim1 = new();
    private readonly LookUpEdit _lkpTakim2 = new();
    private readonly XtraScrollableControl _icerik = new() { Dock = DockStyle.Fill };

    private readonly PictureEdit _avatar1 = Avatar();
    private readonly PictureEdit _avatar2 = Avatar();
    private readonly LabelControl _lblAd1 = Etiket(18f, true);
    private readonly LabelControl _lblAd2 = Etiket(18f, true);
    private readonly LabelControl _lblAlt1 = Etiket(10f);
    private readonly LabelControl _lblAlt2 = Etiket(10f);
    private readonly FormSeridi _form1 = new();
    private readonly FormSeridi _form2 = new();
    private readonly LabelControl _lblVs = Etiket(26f, true);
    private readonly LabelControl _lblMacBilgi = Etiket(10.5f);
    private readonly LabelControl _lblFavori = EkranOgeleri.Baslik(string.Empty, 12f);
    private readonly LabelControl _lblOlasilik = EkranOgeleri.Etiket();
    private readonly OlasilikCubugu _olasilik = new();
    private readonly LabelControl _lblTaraftar = EkranOgeleri.Baslik(string.Empty, 12f);
    private readonly LabelControl _lblTaraftarAlt = EkranOgeleri.Etiket();
    private readonly OlasilikCubugu _taraftar = new();
    private readonly KimBildiSeridi _kimBildi = new();
    private readonly LabelControl _lblBos = EkranOgeleri.Paragraf("Karşılaştırmak için yukarıdan bir maç ya da aynı oyundan iki takım seç.");
    private readonly KarsilastirmaCubuklari _cubuklar = new() { Dock = DockStyle.Fill };
    private readonly GroupControl _grpKarsilastirma;
    private readonly GroupControl _grpTahmin;
    private readonly GroupControl _grpAralarinda;
    private readonly GridControl _listeAralarinda;

    private readonly LabelControl _lblTahminSkor = new() { AllowHtmlString = true, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 70 };
    private readonly LabelControl _lblTahminDurum = new() { AllowHtmlString = true, Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.None, Height = 30 };
    private readonly MemoEdit _memoGerekce = new() { Dock = DockStyle.Fill };
    private readonly SimpleButton _btnTahmin = new() { Text = "AI ile tahmin et", Size = new Size(190, 34) };
    private readonly SimpleButton _btnSil = new() { Text = "Tahmini sil", Size = new Size(120, 34) };
    private readonly MarqueeProgressBarControl _ilerleme = new() { Size = new Size(110, 14), Visible = false };
    private readonly LabelControl _lblIsabet = new() { AllowHtmlString = true };

    private Karsilastirma? _k;
    private int? _macId;
    private bool _secimGuncelleniyor;
    private CancellationTokenSource? _iptal;
    private int? _istekMacId; // süren AI isteğinin maçı; ekran bu arada başka maça geçebilir
    private bool _oyVar; // yerleşim kontrollerin Visible değerine bakamaz: ekran gizliyken hepsi false döner
    private bool _kimBildiVar;

    public MacOnuFormu()
    {
        Text = "Maç önü";
        AutoScroll = false;

        SecimPaneliniKur();

        _lblVs.Text = $"<color={Gri}>VS</color>";
        foreach (var etiket in new[] { _lblFavori, _lblOlasilik, _lblTaraftar, _lblTaraftarAlt })
            etiket.AllowHtmlString = true;

        // Birden çok satırlı ve ortalı: genişlik sabit, yükseklik metne göre.
        _lblMacBilgi.AutoSizeMode = LabelAutoSizeMode.Vertical;
        _lblMacBilgi.Width = 560;
        _lblMacBilgi.Appearance.TextOptions.WordWrap = WordWrap.Wrap;

        _grpKarsilastirma = Grup("Karşılaştırma", _cubuklar);
        _grpTahmin = TahminGrubu();
        _listeAralarinda = Liste("Bu iki takım daha önce karşılaşmadı", 54, RozetCizici.Genislik(28), s => FiksturFormu.Ac(ParentForm, s.Anahtar), 150);
        _grpAralarinda = Grup("Aralarındaki maçlar", _listeAralarinda);

        _icerik.Controls.AddRange(new Control[]
        {
            _avatar1, _avatar2, _lblAd1, _lblAd2, _lblAlt1, _lblAlt2, _form1, _form2, _lblVs, _lblMacBilgi,
            _lblFavori, _lblOlasilik, _olasilik, _lblTaraftar, _lblTaraftarAlt, _taraftar, _kimBildi,
            _grpKarsilastirma, _grpTahmin, _grpAralarinda
        });
        _lblBos.Appearance.ForeColor = Color.Gray;
        _lblBos.Location = new Point(Kenar, _secimPaneli.Height + Kenar);
        _lblBos.Size = LogicalToDeviceUnits(new Size(560, 48));
        _icerik.Visible = false; // karşılaştırma yüklenince görünür
        Controls.Add(_icerik);
        Controls.Add(_secimPaneli);
        Controls.Add(_lblBos);

        _icerik.Resize += (_, _) => Yerlestir();
        Load += (_, _) => Islem.Guvenli(this, VerileriYenile);
        FormClosed += (_, _) => _iptal?.Cancel();
    }

    /// <summary>Maç önü ekranını açar; <paramref name="macId"/> verilirse o maç, verilmezse sıradaki maç seçilir.</summary>
    public static void Ac(Form? anaForm, int? macId = null)
    {
        if (anaForm is not AnaForm kabuk)
            return;

        var form = kabuk.EkranGoster(_ => true, () => new MacOnuFormu { _acilistaMac = macId }, out bool yeni);
        if (!yeni && macId is int id)
            Islem.Guvenli(form, () => form.MacSec(id));
    }

    private int? _acilistaMac;

    public void VerileriYenile()
    {
        SecenekleriYukle();

        if (_acilistaMac is int ilk)
        {
            _acilistaMac = null;
            MacSec(ilk);
            return;
        }

        if (_k is null)
        {
            // İlk açılış: sıradaki planlı maç, yoksa son maç.
            if (_lkpMac.Properties.DataSource is List<MacSecenegi> { Count: > 0 } maclar)
                MacSec(maclar[0].Id);
            else
                _icerik.Visible = false;
            return;
        }

        try
        {
            Goster(_macId is int id ? _servis.MacIcin(id) : _servis.Takimlar(_k.Takim1.Takim.Id, _k.Takim2.Takim.Id));
        }
        catch (DogrulamaHatasi)
        {
            // Seçili maç ya da takım silinmiş.
            _k = null;
            _macId = null;
            VerileriYenile();
        }
    }

    /// <summary>Telefondan oy gelince yalnızca taraftar bölümünü yeniler; maç bu arada başladıysa ekranın tamamını.</summary>
    public void OylariYenile()
    {
        if (_k?.Mac is not { } mac)
            return;

        var ozet = _taraftarServisi.MacOzeti(mac.Id);
        if (ozet.Durum != mac.Durum)
        {
            VerileriYenile();
            return;
        }

        TaraftariGoster(ozet);
        Yerlestir();
    }

    private void SecimPaneliniKur()
    {
        LabelControl Yazi(string metin) => new() { Text = metin, AutoSizeMode = LabelAutoSizeMode.Horizontal };

        var lblMac = Yazi("Maç");
        var lblVeya = Yazi("ya da takımları seçin:");
        var lblVs = Yazi("vs");

        _lkpMac.Properties.ValueMember = nameof(MacSecenegi.Id);
        _lkpMac.Properties.DisplayMember = nameof(MacSecenegi.Gosterim);
        _lkpMac.Properties.Columns.Add(new LookUpColumnInfo(nameof(MacSecenegi.Eslesme), "Maç", 190));
        _lkpMac.Properties.Columns.Add(new LookUpColumnInfo(nameof(MacSecenegi.Turnuva), "Turnuva", 200));
        _lkpMac.Properties.Columns.Add(new LookUpColumnInfo(nameof(MacSecenegi.Tarih), "Tarih", 90));
        _lkpMac.Properties.Columns.Add(new LookUpColumnInfo(nameof(MacSecenegi.Durum), "Durum", 110));
        _lkpMac.Properties.NullText = "Serbest karşılaştırma";
        _lkpMac.Properties.DropDownRows = 14;
        _lkpMac.Properties.PopupWidth = 620;
        _lkpMac.Properties.SearchMode = SearchMode.AutoFilter;

        foreach (var lkp in new[] { _lkpTakim1, _lkpTakim2 })
        {
            lkp.Properties.ValueMember = nameof(TakimSecenegi.Id);
            lkp.Properties.DisplayMember = nameof(TakimSecenegi.Gosterim);
            lkp.Properties.Columns.Add(new LookUpColumnInfo(nameof(TakimSecenegi.Ad), "Takım"));
            lkp.Properties.Columns.Add(new LookUpColumnInfo(nameof(TakimSecenegi.Oyun), "Oyun"));
            lkp.Properties.NullText = "Takım seçin";
            lkp.Properties.DropDownRows = 14;
            lkp.Properties.SearchMode = SearchMode.AutoFilter;
        }

        _lkpMac.EditValueChanged += (_, _) =>
        {
            if (!_secimGuncelleniyor && _lkpMac.EditValue is int id)
                Islem.Guvenli(this, () => MacSec(id));
        };
        _lkpTakim1.EditValueChanged += (_, _) => { if (!_secimGuncelleniyor) Islem.Guvenli(this, TakimSecimiDegisti); };
        _lkpTakim2.EditValueChanged += (_, _) => { if (!_secimGuncelleniyor) Islem.Guvenli(this, TakimSecimiDegisti); };

        int x = Kenar;
        void Ekle(Control c, int genislik = 0)
        {
            c.Location = new Point(x, 18);
            if (genislik > 0)
                c.Width = genislik;
            _secimPaneli.Controls.Add(c);
            x = c.Right + 10;
        }

        lblMac.Location = new Point(x, 21);
        Ekle(lblMac);
        Ekle(_lkpMac, 430);
        x += 16;
        Ekle(lblVeya);
        Ekle(_lkpTakim1, 220);
        Ekle(lblVs);
        Ekle(_lkpTakim2, 220);
        foreach (var etiket in new[] { lblMac, lblVeya, lblVs })
            etiket.Top = 21;
    }

    private GroupControl TahminGrubu()
    {
        _lblTahminSkor.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        _lblTahminSkor.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        _lblTahminDurum.Appearance.TextOptions.HAlignment = HorzAlignment.Center;

        _memoGerekce.Properties.ReadOnly = true;
        _memoGerekce.Properties.BorderStyle = BorderStyles.NoBorder;
        _memoGerekce.Properties.ScrollBars = ScrollBars.Vertical;
        _memoGerekce.Properties.Appearance.Font = new Font("Segoe UI", 10.5f);
        _memoGerekce.Properties.NullValuePrompt = "AI, iki takımın endeksine, formuna, istatistiklerine ve aralarındaki maçlara bakarak skor tahmini ve kısa bir gerekçe yazar.";
        _memoGerekce.Properties.NullValuePromptShowForEmptyValue = true;

        _btnTahmin.ImageOptions.SvgImage = Simgeler.Getir(Simgeler.YapayZeka);
        _btnSil.ImageOptions.SvgImage = Simgeler.Getir(Simgeler.Sil);
        foreach (var b in new[] { _btnTahmin, _btnSil })
            b.ImageOptions.SvgImageSize = new Size(16, 16);
        _btnTahmin.Click += async (_, _) => await TahminEtAsync();
        _btnSil.Click += (_, _) => Islem.Guvenli(this, TahminiSil);

        var alt = new PanelControl { Dock = DockStyle.Bottom, Height = 52, BorderStyle = BorderStyles.NoBorder };
        _btnTahmin.Location = new Point(8, 9);
        _btnSil.Location = new Point(_btnTahmin.Right + 8, 9);
        _ilerleme.Location = new Point(_btnSil.Right + 14, 19);
        _lblIsabet.Location = new Point(_btnSil.Right + 14, 17);
        alt.Controls.AddRange(new Control[] { _btnTahmin, _btnSil, _ilerleme, _lblIsabet });

        var grup = Grup("AI tahmini", _memoGerekce);
        grup.Controls.Add(_lblTahminDurum);
        grup.Controls.Add(_lblTahminSkor);
        grup.Controls.Add(alt);
        _memoGerekce.BringToFront();
        return grup;
    }

    private void SecenekleriYukle()
    {
        var simdi = DateTime.Now;
        var maclar = _macServisi.Listele();
        var secenekler = maclar
            .OrderBy(m => m.Durum == MacDurumu.Oynandi ? 1 : 0)
            .ThenBy(m => m.Durum == MacDurumu.Oynandi ? -(m.Tarih ?? simdi).Ticks : (m.Tarih ?? DateTime.MaxValue).Ticks)
            .Select(m => new MacSecenegi(
                m.Id,
                $"{m.Takim1.Kisaltma} vs {m.Takim2.Kisaltma}  •  {m.Turnuva.TurAdi(m.Tur)}",
                m.Turnuva.Ad,
                m.Tarih?.ToString("dd MMM HH:mm", Turkce) ?? "-",
                m.Durum == MacDurumu.Oynandi ? $"Oynandı {m.Skor1}-{m.Skor2}"
                    : m.Durum == MacDurumu.Canli ? Metinler.Durum(m.Durum)
                    : m.TahminVar ? "Tahmin var" : "Oynanacak"))
            .ToList();

        _secimGuncelleniyor = true;
        _lkpMac.Properties.DataSource = secenekler;
        _lkpTakim1.Properties.DataSource = _takimServisi.Listele()
            .OrderBy(t => t.Oyun.Ad).ThenBy(t => t.Ad)
            .Select(t => new TakimSecenegi(t.Id, t.OyunId, t.Ad, t.Oyun.Kisaltma))
            .ToList();
        Takim2ListesiniSuz();
        _secimGuncelleniyor = false;
    }

    /// <summary>İkinci takım listesinde yalnızca birinci takımla aynı oyunun takımları görünür.</summary>
    private void Takim2ListesiniSuz()
    {
        var hepsi = _lkpTakim1.Properties.DataSource as List<TakimSecenegi> ?? new();
        var birinci = hepsi.FirstOrDefault(t => Equals(t.Id, _lkpTakim1.EditValue));
        _lkpTakim2.Properties.DataSource = birinci is null ? hepsi : hepsi.Where(t => t.OyunId == birinci.OyunId && t.Id != birinci.Id).ToList();
    }

    private void MacSec(int macId)
    {
        var k = _servis.MacIcin(macId);
        _macId = macId;
        _secimGuncelleniyor = true;
        _lkpMac.EditValue = macId;
        _lkpTakim1.EditValue = k.Takim1.Takim.Id;
        Takim2ListesiniSuz();
        _lkpTakim2.EditValue = k.Takim2.Takim.Id;
        _secimGuncelleniyor = false;
        Goster(k);
    }

    private void TakimSecimiDegisti()
    {
        _secimGuncelleniyor = true;
        Takim2ListesiniSuz();
        if (_lkpTakim2.Properties.DataSource is List<TakimSecenegi> liste && liste.All(t => !Equals(t.Id, _lkpTakim2.EditValue)))
            _lkpTakim2.EditValue = null;
        _lkpMac.EditValue = null;
        _secimGuncelleniyor = false;
        _macId = null;

        if (_lkpTakim1.EditValue is int t1 && _lkpTakim2.EditValue is int t2)
            Goster(_servis.Takimlar(t1, t2));
    }

    private void Goster(Karsilastirma k)
    {
        _k = k;
        var (o1, o2) = (k.Takim1, k.Takim2);
        var renk1 = CizimKontrolu.Renk(o1.Takim.RozetRengi, MarkaRenkleri.Mor);
        var renk2 = CizimKontrolu.Renk(o2.Takim.RozetRengi, MarkaRenkleri.Mavi);

        Text = k.Mac is null ? $"{o1.Takim.Kisaltma} - {o2.Takim.Kisaltma}" : $"Maç önü: {o1.Takim.Kisaltma} - {o2.Takim.Kisaltma}";
        _avatar1.Image = RozetCizici.TakimLogosu(o1.Takim, AvatarBoyutu * 2);
        _avatar2.Image = RozetCizici.TakimLogosu(o2.Takim, AvatarBoyutu * 2);
        _lblAd1.Text = Html(o1.Takim.Ad);
        _lblAd2.Text = Html(o2.Takim.Ad);
        _lblAlt1.Text = Soluk($"Endeks {o1.Endeks}  •  {o1.EndeksSirasi}. sırada");
        _lblAlt2.Text = Soluk($"Endeks {o2.Endeks}  •  {o2.EndeksSirasi}. sırada");
        _form1.Sonuclar = o1.SonBesMac;
        _form2.Sonuclar = o2.SonBesMac;

        if (k.Mac is { } mac)
        {
            string tarih = mac.Tarih?.ToString("d MMMM, HH:mm", Turkce) ?? string.Empty;
            string sonuc = mac.Durum == MacDurumu.Oynandi
                ? $"<br><size=+4><b>{mac.Skor1}  -  {mac.Skor2}</b></size>"
                : mac.Durum == MacDurumu.Canli ? $"<br><color={KirmiziRenk}><b>CANLI</b></color>" : string.Empty;
            _lblMacBilgi.Text = $"<b>{Html(k.TurAdi)}</b>  •  {Html(mac.Turnuva.Ad)}<br>{Soluk(tarih)}{sonuc}";
        }
        else
        {
            _lblMacBilgi.Text = $"<b>Serbest karşılaştırma</b><br>{Soluk(Html(o1.Takim.Oyun.Ad))}";
        }

        foreach (var cubuk in new[] { _olasilik, _taraftar })
        {
            cubuk.Renk1 = renk1;
            cubuk.Renk2 = renk2;
            cubuk.Etiket1 = o1.Takim.Kisaltma;
            cubuk.Etiket2 = o2.Takim.Kisaltma;
        }

        FavoriyiGoster(k);
        TaraftariGoster(k.Mac is null ? null : _taraftarServisi.MacOzeti(k.Mac.Id));

        _cubuklar.Renk1 = renk1;
        _cubuklar.Renk2 = renk2;
        _cubuklar.Olcutler = Olcutler(k);

        _listeAralarinda.DataSource = k.AralarindakiMaclar.Select(m => new ProfilSatiri(
            m.TurnuvaId,
            RozetCizici.TakimLogosu(m.Sonuc == MacSonucu.Galibiyet ? m.Takim : m.Sonuc == MacSonucu.Maglubiyet ? m.Rakip : m.Takim, 28),
            MacMetni(m, takimiGoster: true),
            m.Sonuc == MacSonucu.Beraberlik ? Soluk("Berabere") : $"<b>{Html((m.Sonuc == MacSonucu.Galibiyet ? m.Takim : m.Rakip).Kisaltma)}</b> kazandı"))
            .ToList();

        TahminiGoster();
        _icerik.Visible = true;
        Yerlestir();
    }

    /// <summary>"Favori: X · %77 · 1.30". Oran takip sayfasındakiyle aynı yerden gelir ve yalnızca gücü anlatır.</summary>
    private void FavoriyiGoster(Karsilastirma k)
    {
        var sans = k.Sans;
        _olasilik.Oran1 = sans.Yuzde1 / 100.0;
        var (takim, yuzde, oran) = sans.Favori >= 0 ? (k.Takim1.Takim, sans.Yuzde1, sans.Oran1) : (k.Takim2.Takim, sans.Yuzde2, sans.Oran2);
        _lblFavori.Text = sans.Favori == 0
            ? "Favori yok: iki takımın endeksi eşit"
            : $"Favori: {Html(takim.Ad)}  ·  %{yuzde}  ·  {Metinler.Oran(oran)}";
        _lblOlasilik.Text = Soluk(k.Mac?.Durum == MacDurumu.Oynandi
            ? "Maç öncesindeki Lobi endeksine (Elo) göre kazanma olasılığı"
            : "Lobi endeksine (Elo) göre kazanma olasılığı");
    }

    /// <summary>Taraftar oylarını, maç bittiyse "kim bildi?"yi gösterir; maçsız karşılaştırmada ikisi de yoktur.</summary>
    private void TaraftariGoster(MacTaraftarOzeti? ozet)
    {
        _lblTaraftar.Visible = _lblTaraftarAlt.Visible = ozet is not null;
        _taraftar.Visible = _oyVar = ozet?.Tahmin.Yuzde1 is not null;
        _kimBildi.Visible = _kimBildiVar = ozet?.Durum == MacDurumu.Oynandi;
        if (ozet is null || _k is not { } k)
            return;

        var (takim1, takim2) = (k.Takim1.Takim, k.Takim2.Takim);
        bool acik = ozet.Durum == MacDurumu.Planlandi;
        if (ozet.Tahmin.Yuzde1 is int yuzde1)
        {
            _taraftar.Oran1 = yuzde1 / 100.0;
            _lblTaraftar.Text = $"Taraftar tahmini: {ozet.Tahmin.Toplam} oy";
            _lblTaraftarAlt.Text = Soluk(
                $"{Html(takim1.Kisaltma)} {ozet.Tahmin.Oy1} oy, {Html(takim2.Kisaltma)} {ozet.Tahmin.Oy2} oy. " +
                (acik ? "Oylama maç başlayınca kapanır." : "Oylama maç başlayınca kapandı."));
        }
        else
        {
            _lblTaraftar.Text = "Taraftar tahmini: oy yok";
            _lblTaraftarAlt.Text = Soluk(acik
                ? "Taraftarlar takip sayfasından, maç başlayana kadar oy verir."
                : "Maç başlamadan önce takip sayfasından oy veren olmadı.");
        }

        if (ozet.Durum != MacDurumu.Oynandi)
            return;

        Takim? Secilen(int secim) => secim > 0 ? takim1 : secim < 0 ? takim2 : null;
        _kimBildi.Goster(new BilenSatiri[]
        {
            new("Lobi endeksi", Secilen(ozet.Secimler.Endeks), "favori yoktu", ozet.KimBildi.Endeks),
            new("AI", Secilen(ozet.Secimler.Ai), ozet.KimBildi.Ai is null ? "tahmin yapılmadı" : "berabere dedi", ozet.KimBildi.Ai),
            new("Taraftar", Secilen(ozet.Secimler.Taraftar), ozet.Tahmin.Toplam == 0 ? "oy yoktu" : "oylar eşitti", ozet.KimBildi.Taraftar)
        });
    }

    private static List<Olcut> Olcutler(Karsilastirma k)
    {
        var (a, b) = (k.Takim1, k.Takim2);
        var (ia, ib) = (a.Istatistik, b.Istatistik);
        string Yuzde(Istatistik i) => i.GalibiyetYuzdesi is int y ? $"%{y}" : "–";
        string Isaretli(int v) => v > 0 ? $"+{v}" : v.ToString();

        var liste = new List<Olcut>
        {
            new("Lobi endeksi", a.Endeks, b.Endeks, a.Endeks.ToString(), b.Endeks.ToString()),
            new("Galibiyet oranı", ia.GalibiyetYuzdesi ?? 0, ib.GalibiyetYuzdesi ?? 0, Yuzde(ia), Yuzde(ib)),
            new("Maç", ia.Mac, ib.Mac, ia.Mac.ToString(), ib.Mac.ToString()),
            new("Galibiyet", ia.Galibiyet, ib.Galibiyet, ia.Galibiyet.ToString(), ib.Galibiyet.ToString()),
            new("Skor averajı", ia.Alinan - ia.Verilen, ib.Alinan - ib.Verilen, Isaretli(ia.Alinan - ia.Verilen), Isaretli(ib.Alinan - ib.Verilen)),
            new("Kupa", a.SampiyonlukSayisi, b.SampiyonlukSayisi, a.SampiyonlukSayisi.ToString(), b.SampiyonlukSayisi.ToString())
        };

        if (a.Puan is { } pa && b.Puan is { } pb)
        {
            liste.Add(new("Ligdeki puanı", pa.Puan, pb.Puan, pa.Puan.ToString(), pb.Puan.ToString()));
            liste.Add(new("Ligdeki sırası", pa.Sira, pb.Sira, $"{pa.Sira}.", $"{pb.Sira}.", BuyukIyi: false));
        }

        int g1 = k.AralarindakiMaclar.Count(m => m.Sonuc == MacSonucu.Galibiyet);
        int g2 = k.AralarindakiMaclar.Count(m => m.Sonuc == MacSonucu.Maglubiyet);
        liste.Add(new("Aralarındaki galibiyet", g1, g2, g1.ToString(), g2.ToString()));
        return liste;
    }

    private void TahminiGoster()
    {
        var mac = _k?.Mac;
        bool macVar = mac is not null;
        // Tahmin yalnızca başlamamış maçta yapılır ve silinir; canlı ve oynanmış maçta yalnızca gösterilir.
        bool basladi = macVar && mac!.Durum != MacDurumu.Planlandi;
        _btnTahmin.Enabled = macVar && !basladi && _iptal is null;
        _btnTahmin.Text = mac?.TahminVar == true ? "Yeniden tahmin et" : "AI ile tahmin et";
        _btnSil.Enabled = mac?.TahminVar == true && !basladi && _iptal is null;

        if (mac is null)
        {
            _lblTahminSkor.Text = Soluk("AI tahmini bir maç için yapılır");
            _lblTahminDurum.Text = Soluk("Yukarıdan bir maç seçin.");
            _memoGerekce.EditValue = null;
        }
        else if (!mac.TahminVar)
        {
            _lblTahminSkor.Text = Soluk(basladi ? "Bu maç için tahmin yapılmamıştı" : "Henüz tahmin yok");
            _lblTahminDurum.Text = basladi ? Soluk("Tahmin yalnızca henüz başlamamış maçlar için yapılır.") : string.Empty;
            _memoGerekce.EditValue = null;
        }
        else
        {
            var (k1, k2) = (_k!.Takim1.Takim.Kisaltma, _k.Takim2.Takim.Kisaltma);
            _lblTahminSkor.Text = $"<size=+10>{Html(k1)}  <b>{mac.TahminSkor1}  -  {mac.TahminSkor2}</b>  {Html(k2)}</size>";
            _lblTahminDurum.Text = mac.TahminKazananiBildi switch
            {
                true when mac.TahminSkoruBildi == true => $"<color={YesilRenk}><b>✓ Skoru da tam bildi!</b></color>  {Soluk($"(Sonuç {mac.Skor1} - {mac.Skor2})")}",
                true => $"<color={YesilRenk}><b>✓ Kazananı bildi</b></color>  {Soluk($"(Sonuç {mac.Skor1} - {mac.Skor2})")}",
                false => $"<color={KirmiziRenk}><b>✗ Bilemedi</b></color>  {Soluk($"(Sonuç {mac.Skor1} - {mac.Skor2})")}",
                null => Soluk($"Tahmin tarihi: {mac.TahminTarihi?.ToString("d MMMM HH:mm", Turkce)}")
            };
            _memoGerekce.EditValue = mac.AiTahmin;
        }

        // Yenileme, süren isteğin göstergesini silmesin; istek bitince sonucu yazılır.
        if (_iptal is not null && mac?.Id == _istekMacId)
            _lblTahminSkor.Text = Soluk("AI düşünüyor...");

        var basari = _macServisi.TahminBasarisi();
        _lblIsabet.Text = basari.Toplam == 0
            ? Soluk("AI'ın isabeti, tahmin edilen maçlar oynandıkça burada görünür.")
            : $"{Soluk("AI'ın isabeti:")} <b>%{basari.Yuzde}</b> " +
              Soluk($"({basari.Toplam} maçta {basari.KazananiBildi} doğru{(basari.SkoruBildi > 0 ? $", {basari.SkoruBildi} tam skor" : string.Empty)})");
    }

    private async Task TahminEtAsync()
    {
        if (_iptal is not null || _k?.Mac is not { } mac)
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

            var servis = new AiTahminServisi(ayarlar.ServisOlustur());
            _iptal = new CancellationTokenSource();
            _istekMacId = mac.Id;
            Mesgul(true);
            try
            {
                await servis.TahminYapAsync(mac.Id, _iptal.Token);
            }
            finally
            {
                // Hata penceresi açılmadan önce ekran "düşünüyor" halinden çıkar.
                _iptal.Dispose();
                _iptal = null;
                _istekMacId = null;
                if (!IsDisposed)
                    Mesgul(false);
            }

            if (IsDisposed)
                return;

            // İstek sürerken ekran yenilenmiş ya da başka bir maça geçmiş olabilir; seçili ne ise onun son hali gelir.
            VerileriYenile();
            VeriOlaylari.Bildir(this);
        }
        catch (OperationCanceledException)
        {
            // Ekran kapatıldı.
        }
        catch (YapayZekaHatasi ex)
        {
            if (!IsDisposed)
                XtraMessageBox.Show(this, ex.Message, "AI tahmini", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (DogrulamaHatasi ex)
        {
            if (!IsDisposed)
                MacDegisti(ex);
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                XtraMessageBox.Show(this, "Tahmin yapılamadı:\n\n" + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>
    /// Servis, maç bu arada başladığı ya da silindiği için reddetti: önce maçın son hali yüklenir, sonra neden yazılır.
    /// </summary>
    private void MacDegisti(DogrulamaHatasi neden)
    {
        Islem.Guvenli(this, VerileriYenile);
        XtraMessageBox.Show(this, neden.Message, "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private void TahminiSil()
    {
        if (_k?.Mac is not { } mac)
            return;
        if (XtraMessageBox.Show(this, "Bu maçın AI tahmini silinsin mi?", "AI tahmini", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        try
        {
            _macServisi.TahminiSil(mac.Id);
        }
        catch (DogrulamaHatasi ex)
        {
            MacDegisti(ex);
            return;
        }

        VerileriYenile();
        VeriOlaylari.Bildir(this);
    }

    private void Mesgul(bool mesgul)
    {
        _ilerleme.Visible = mesgul;
        _lblIsabet.Visible = !mesgul;
        _lkpMac.Enabled = _lkpTakim1.Enabled = _lkpTakim2.Enabled = !mesgul;
        if (mesgul)
        {
            _btnTahmin.Enabled = _btnSil.Enabled = false;
            _lblTahminSkor.Text = Soluk("AI düşünüyor...");
        }
        else
        {
            TahminiGoster();
        }
    }

    private void Yerlestir()
    {
        int x0 = Kenar + _icerik.AutoScrollPosition.X;
        int y = Kenar + _icerik.AutoScrollPosition.Y;
        int w = Math.Max(EnAzGenislik, _icerik.ClientSize.Width) - 2 * Kenar;
        int sag = x0 + w;

        // Üst bant: solda birinci takım, sağda ikinci takım (ayna), ortada maç bilgisi.
        _avatar1.Location = new Point(x0, y);
        _lblAd1.Location = new Point(_avatar1.Right + 14, y + 2);
        _lblAlt1.Location = new Point(_lblAd1.Left + 2, _lblAd1.Bottom + 2);
        _form1.Location = new Point(_lblAd1.Left + 2, _lblAlt1.Bottom + 6);

        _avatar2.Location = new Point(sag - _avatar2.Width, y);
        _lblAd2.Location = new Point(_avatar2.Left - 14 - _lblAd2.Width, y + 2);
        _lblAlt2.Location = new Point(_avatar2.Left - 16 - _lblAlt2.Width, _lblAd2.Bottom + 2);
        _form2.Location = new Point(_avatar2.Left - 16 - _form2.Width, _lblAlt2.Bottom + 6);

        int orta = x0 + w / 2;
        _lblVs.Location = new Point(orta - _lblVs.Width / 2, y - 4);
        _lblMacBilgi.Location = new Point(orta - _lblMacBilgi.Width / 2, _lblVs.Bottom + 2);

        y = Math.Max(Math.Max(_avatar1.Bottom, _form1.Bottom), _lblMacBilgi.Bottom) + 18;
        // Solda endeksin favorisi, sağda taraftarın tahmini; maçsız karşılaştırmada favori bütün genişliği alır.
        int O(int piksel) => LogicalToDeviceUnits(piksel);
        bool taraftarVar = _k?.Mac is not null;
        int yarim = taraftarVar ? (w - O(24)) / 2 : w;
        int cubukY = y + O(30), altY = cubukY + O(36) + O(6);
        _lblFavori.Bounds = new Rectangle(x0, y, yarim, O(26));
        _olasilik.Bounds = new Rectangle(x0, cubukY, yarim, O(36));
        _lblOlasilik.Bounds = new Rectangle(x0, altY, yarim, O(20));
        int taraftarX = sag - yarim;
        _lblTaraftar.Bounds = new Rectangle(taraftarX, y, yarim, O(26));
        _taraftar.Bounds = new Rectangle(taraftarX, cubukY, yarim, O(36));
        _lblTaraftarAlt.Bounds = new Rectangle(taraftarX, _oyVar ? altY : cubukY, yarim, O(20));

        y = altY + O(20) + Aralik;
        if (_kimBildiVar)
        {
            _kimBildi.Bounds = new Rectangle(x0, y, w, O(46));
            y = _kimBildi.Bottom + Aralik;
        }

        int ustYukseklik = Math.Max(380, _cubuklar.GerekenYukseklik + 44);
        int solGenislik = (w - Aralik) / 2;
        _grpKarsilastirma.Bounds = new Rectangle(x0, y, solGenislik, ustYukseklik);
        _grpTahmin.Bounds = new Rectangle(x0 + solGenislik + Aralik, y, w - solGenislik - Aralik, ustYukseklik);
        y += ustYukseklik + Aralik;

        int altYukseklik = Math.Max(220, _icerik.ClientSize.Height - (y - _icerik.AutoScrollPosition.Y) - Kenar);
        _grpAralarinda.Bounds = new Rectangle(x0, y, w, altYukseklik);
        y += altYukseklik + Kenar;

        _icerik.AutoScrollMinSize = new Size(EnAzGenislik, y - _icerik.AutoScrollPosition.Y);
    }

    private static PictureEdit Avatar()
    {
        var p = new PictureEdit { Size = new Size(RozetCizici.Genislik(AvatarBoyutu), AvatarBoyutu), BorderStyle = BorderStyles.NoBorder };
        p.Properties.SizeMode = PictureSizeMode.Zoom;
        p.Properties.ShowMenu = false;
        p.Properties.ReadOnly = true;
        p.BackColor = Color.Transparent;
        p.Properties.Appearance.BackColor = Color.Transparent;
        return p;
    }

    private static LabelControl Etiket(float boyut, bool kalin = false)
    {
        var etiket = new LabelControl { AllowHtmlString = true };
        etiket.Appearance.Font = new Font(kalin ? "Segoe UI Semibold" : "Segoe UI", boyut);
        etiket.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        return etiket;
    }

    private sealed record MacSecenegi(int Id, string Eslesme, string Turnuva, string Tarih, string Durum)
    {
        public string Gosterim => $"{Eslesme}  •  {Turnuva}";
    }

    private sealed record TakimSecenegi(int Id, int OyunId, string Ad, string Oyun)
    {
        public string Gosterim => $"{Ad} ({Oyun})";
    }
}
