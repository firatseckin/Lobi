using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Mask;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;

namespace Lobi.UI.Formlar;

/// <summary>
/// Canlı panel: üstte skor duvarı, altında solda harita ya da gol girişi, sağda olay akışı. Hakemin telefonundan
/// gelen olaylar da burada görünür; yenileme yalnızca maçın durumunu yazar, girilmekte olan alanlara dokunmaz.
/// </summary>
public class CanliMacFormu : XtraForm, IYenilenebilir, IKendiBasligi
{
    private readonly int _macId;
    private readonly CanliMacServisi _servis = new();
    private readonly MacServisi _macServisi = new();
    private readonly Dictionary<int, string> _nickler = new();

    private readonly LabelControl _lblBaslik = Etiket();
    private readonly LabelControl _lblAlt = Etiket();
    private readonly SimpleButton _btnHakem;
    private readonly SimpleButton _btnYayin;
    private readonly SkorDuvari _duvar = new();
    private readonly KartPaneli _girisKarti = new();
    private readonly KartPaneli _olayKarti = new();
    private readonly LabelControl _lblGiris = Etiket();
    private readonly SimpleButton _btnKaydet;

    // E-spor girişi
    private readonly LabelControl _lblHarita = Etiket("Harita");
    private readonly ComboBoxEdit _cmbHarita = new();
    private readonly PictureBox _plaka1 = new() { SizeMode = PictureBoxSizeMode.CenterImage };
    private readonly PictureBox _plaka2 = new() { SizeMode = PictureBoxSizeMode.CenterImage };
    private readonly LabelControl _lblTakim1 = Etiket();
    private readonly LabelControl _lblTakim2 = Etiket();
    private readonly SkorSayaci _sayac1 = new();
    private readonly SkorSayaci _sayac2 = new();
    private readonly System.Windows.Forms.Timer _anlikZamanlayici = new() { Interval = 400 };
    private bool _anlikBekliyor;
    private int _anlikOlaySayisi; // sayaçlardaki skorun ait olduğu haritadan önce biten harita sayısı

    // Gol girişi
    private readonly SimpleButton _btnTakim1 = new();
    private readonly SimpleButton _btnTakim2 = new();
    private readonly LabelControl _lblAtan = Etiket("Golü atan");
    private readonly LabelControl _lblAsist = Etiket("Asist");
    private readonly LabelControl _lblDakika = Etiket("Dakika");
    private readonly LookUpEdit _lkpAtan = new();
    private readonly LookUpEdit _lkpAsist = new();
    private readonly TextEdit _txtDakika = new();
    private bool _ikinciTakim;

    private readonly LabelControl _lblOlaylar = Etiket("Olaylar");
    private readonly SimpleButton _btnGeriAl;
    private readonly OlayListesi _olaylar = new();
    private readonly LabelControl _lblIpucu = Etiket();
    private readonly SimpleButton _btnIptal;
    private readonly SimpleButton _btnAna;

    private Mac? _mac;
    private bool _kapandi;

    private CanliMacFormu(int macId)
    {
        _macId = macId;
        Text = "Canlı panel";

        _lblBaslik.Text = "Canlı panel";
        _lblBaslik.Appearance.Font = Tema.BaslikYazisi(21f);
        _lblGiris.Appearance.Font = _lblOlaylar.Appearance.Font = Tema.BaslikYazisi(13.5f);
        foreach (var etiket in new[] { _lblHarita, _lblAtan, _lblAsist, _lblDakika, _lblTakim1, _lblTakim2 })
            etiket.Appearance.FontStyleDelta = FontStyle.Bold;

        _btnHakem = Dugme("Hakem QR'ı", () => BaglantiFormu.Hakem(this, _macId));
        _btnYayin = Dugme("Yayın bağlantısı", YayinBaglantisiniDuzenle);
        _btnKaydet = Dugme("Kaydet", GirisiKaydet);
        _btnGeriAl = Dugme("Son olayı geri al", SonOlayiGeriAl);
        _btnIptal = Dugme("Başlatmayı geri al", BaslatmayiGeriAl);
        _btnAna = Dugme("Maçı bitir", AnaIslem);
        foreach (var yalin in new[] { _btnGeriAl, _btnIptal })
            yalin.PaintStyle = PaintStyles.Light;

        _cmbHarita.Properties.NullValuePrompt = "Harita adı (isteğe bağlı)";
        _cmbHarita.Properties.MaxLength = 40;
        _cmbHarita.KeyDown += EnterKaydeder;
        foreach (var sayac in new[] { _sayac1, _sayac2 })
        {
            sayac.DegerDegisti += (_, _) =>
            {
                // Her tıklama ayrı kayıt olmasın: kullanıcı durunca telefonlara gönderilir.
                _anlikBekliyor = true;
                _anlikOlaySayisi = _mac?.Olaylar.Count ?? 0;
                _anlikZamanlayici.Stop();
                _anlikZamanlayici.Start();
            };
        }
        _anlikZamanlayici.Tick += (_, _) => AnlikSkoruGonder();

        _btnTakim1.Click += (_, _) => TakimSec(ikinci: false);
        _btnTakim2.Click += (_, _) => TakimSec(ikinci: true);
        foreach (var secici in new[] { _lkpAtan, _lkpAsist })
        {
            secici.Properties.ValueMember = nameof(OyuncuSecenegi.Id);
            secici.Properties.DisplayMember = nameof(OyuncuSecenegi.Nick);
            secici.Properties.Columns.Add(new LookUpColumnInfo(nameof(OyuncuSecenegi.Nick), "Oyuncu"));
            secici.Properties.ShowHeader = false;
            secici.Properties.ShowFooter = false;
            secici.Properties.AllowNullInput = DefaultBoolean.True;
            secici.Properties.Buttons.Add(new EditorButton(ButtonPredefines.Clear) { ToolTip = "Seçimi kaldır" });
            secici.ButtonClick += (gonderen, e) =>
            {
                if (e.Button.Kind == ButtonPredefines.Clear)
                    ((LookUpEdit)gonderen!).EditValue = null;
            };
        }
        _lkpAtan.Properties.NullText = "Belirtilmedi";
        _lkpAsist.Properties.NullText = "Yok";
        _txtDakika.Properties.MaskSettings.Configure<MaskSettings.RegExp>(m => m.MaskExpression = "\\d{0,3}");
        _txtDakika.KeyDown += EnterKaydeder;
        foreach (var alan in new TextEdit[] { _cmbHarita, _lkpAtan, _lkpAsist, _txtDakika })
            alan.Properties.AutoHeight = false;

        _girisKarti.Controls.AddRange(new Control[]
        {
            _lblGiris, _lblHarita, _cmbHarita, _plaka1, _lblTakim1, _sayac1, _plaka2, _lblTakim2, _sayac2,
            _btnTakim1, _btnTakim2, _lblAtan, _lkpAtan, _lblAsist, _lkpAsist, _lblDakika, _txtDakika, _btnKaydet
        });
        _olayKarti.Controls.AddRange(new Control[] { _lblOlaylar, _btnGeriAl, _olaylar });
        Controls.AddRange(new Control[]
        {
            _lblBaslik, _lblAlt, _btnHakem, _btnYayin, _duvar, _girisKarti, _olayKarti, _lblIpucu, _btnIptal, _btnAna
        });

        TemayiUygula();
        Resize += (_, _) => Yerlestir();
        Load += (_, _) => Islem.Guvenli(this, VerileriYenile);

        EventHandler temaDegisti = (_, _) => TemayiUygula();
        UserLookAndFeel.Default.StyleChanged += temaDegisti;
        FormClosed += (_, _) =>
        {
            UserLookAndFeel.Default.StyleChanged -= temaDegisti;
            _kapandi = true;
            if (_anlikBekliyor)
                AnlikSkoruGonder();
            _anlikZamanlayici.Dispose();
        };
    }

    public int MacId => _macId;

    /// <summary>Maçın canlı panelini açar; zaten açıksa ona geçer.</summary>
    public static void Ac(Form? anaForm, int macId) =>
        (anaForm as AnaForm)?.EkranGoster(f => f.MacId == macId, () => new CanliMacFormu(macId), out _);

    public void VerileriYenile()
    {
        var mac = _macServisi.Getir(_macId);
        if (mac is null)
        {
            // Turnuvası silinmiş ya da önceki turun sonucu değiştiği için maç kaldırılmış.
            Close();
            return;
        }

        bool ilk = _mac is null;
        _mac = mac;
        var brans = mac.Turnuva.Oyun.Brans;
        bool espor = brans.HaritaKullanir;
        bool canli = mac.Durum == MacDurumu.Canli;
        bool oynandi = mac.Durum == MacDurumu.Oynandi;
        var (skor1, skor2) = oynandi ? (mac.Skor1!.Value, mac.Skor2!.Value) : mac.CanliSkor;

        _lblAlt.Text = $"{mac.Turnuva.Ad}, {mac.Turnuva.TurAdi(mac.Tur)}" + (espor ? mac.Turnuva.SeriUzunlugu switch
        {
            null => string.Empty,
            1 => ", tek harita",
            int seri => $", {seri} haritalık seri"
        } : string.Empty);
        _duvar.Goster(mac.Takim1, mac.Takim2,
            canli || oynandi ? skor1 : null, canli || oynandi ? skor2 : null,
            canli ? "CANLI" : oynandi ? "BİTTİ" : "BAŞLAMADI", canli, bitti: oynandi);

        if (ilk)
            GirisiKur(mac, espor);
        EsporGirisiniGoster(mac, espor && canli);
        if (!espor)
            KadroyuYukle();
        bool girilebilir = canli && !(espor && mac.SeriBitti);
        foreach (Control kontrol in _girisKarti.Controls)
        {
            if (kontrol != _lblGiris)
                kontrol.Enabled = girilebilir;
        }

        var satirlar = OlaySatirlari(mac);
        _olaylar.Goster(satirlar, espor ? "Henüz biten harita yok." : "Henüz gol yok.");
        _btnGeriAl.Enabled = canli && satirlar.Count > 0;
        _btnHakem.Enabled = !oynandi;
        _btnYayin.ToolTip = mac.YayinBaglantisi ?? "Bu maçın yayın adresi girilmemiş.";

        _btnIptal.Visible = canli && satirlar.Count == 0;
        _btnAna.Text = canli ? "Maçı bitir" : oynandi ? "Sonucu düzelt" : "Canlı başlat";
        _lblIpucu.Text = Ipucu(mac, espor);
        // E-sporda bitirme düğmesi kazanan belli olunca öne çıkar; öncesinde de basılabilir ama onay ister.
        EkranOgeleri.Boya(_btnAna, "flag", !oynandi && !(canli && espor && mac.Turnuva.SeriSuruyorMu(skor1, skor2)));
        EkranOgeleri.Boya(_btnKaydet, espor ? "check" : "plus", girilebilir);
        Yerlestir();
    }

    private string Ipucu(Mac mac, bool espor)
    {
        if (mac.Durum == MacDurumu.Oynandi)
            return mac.MvpOyuncu is { } mvp ? $"Maç bitti. MVP: {mvp.Nick}" : "Maç bitti.";
        if (mac.Durum == MacDurumu.Planlandi)
            return "Maç başlayınca kazanan oylaması ve AI tahmini kapanır.";
        if (!espor)
        {
            return new IstatistikServisi().MvpOnerisi(mac.Id) is int id
                ? $"Bitirince MVP önerisi {Nick(id)} olarak gelir, değiştirebilirsin."
                : "Girdiğin goller takip eden telefonlarda birkaç saniyede görünür.";
        }

        if (mac.SeriBitti)
        {
            var (skor1, skor2) = mac.CanliSkor;
            return $"Seriyi {(skor1 > skor2 ? mac.Takim1 : mac.Takim2).Ad} kazandı. Maçı bitirebilirsin.";
        }

        return mac.Turnuva.SeriUzunlugu switch
        {
            null => "Seri uzunluğu belirlenmemiş; maçı istediğin zaman bitirebilirsin.",
            1 => "Haritayı alan maçı kazanır.",
            int seri => $"Seriyi {seri / 2 + 1} harita alan kazanır. Kazanan belli olunca maçı bitirebilirsin."
        };
    }

    /// <summary>Branşa göre hangi alanların görüneceğini bir kez kurar.</summary>
    private void GirisiKur(Mac mac, bool espor)
    {
        foreach (Control kontrol in new Control[] { _lblHarita, _cmbHarita, _plaka1, _lblTakim1, _sayac1, _plaka2, _lblTakim2, _sayac2 })
            kontrol.Visible = espor;
        foreach (Control kontrol in new Control[] { _btnTakim1, _btnTakim2, _lblAtan, _lkpAtan, _lblAsist, _lkpAsist, _lblDakika, _txtDakika })
            kontrol.Visible = !espor;

        _btnKaydet.Text = espor ? "Haritayı bitir" : "Golü kaydet";
        _btnTakim1.Text = _lblTakim1.Text = mac.Takim1.Ad;
        _btnTakim2.Text = _lblTakim2.Text = mac.Takim2.Ad;
        _sayac1.AdVer(mac.Takim1.Ad);
        _sayac2.AdVer(mac.Takim2.Ad);
        _plaka1.Image = RozetCizici.TakimLogosu(mac.Takim1, O(30));
        _plaka2.Image = RozetCizici.TakimLogosu(mac.Takim2, O(30));
        if (espor)
            _cmbHarita.Properties.Items.AddRange(_servis.HaritaAdlari(mac.Turnuva.OyunId));
        else
            _lblGiris.Text = "Gol ekle";
        TakimSeciminiGoster();
    }

    private void EsporGirisiniGoster(Mac mac, bool canliEspor)
    {
        if (!mac.Turnuva.Oyun.Brans.HaritaKullanir)
            return;

        _lblGiris.Text = canliEspor && !mac.SeriBitti ? $"{mac.Olaylar.Count + 1}. haritayı gir" : "Haritalar";
        // Sayaçlardaki harita bu arada telefondan bitirildiyse yazılan skor sonraki haritaya ait değildir.
        if (_anlikBekliyor && mac.Olaylar.Count != _anlikOlaySayisi)
        {
            _anlikZamanlayici.Stop();
            _anlikBekliyor = false;
        }

        // Kullanıcının az önce değiştirdiği ve henüz gönderilmemiş skorun üstüne yazılmaz.
        if (!_anlikBekliyor)
        {
            _sayac1.Deger = mac.AnlikSkor1 ?? 0;
            _sayac2.Deger = mac.AnlikSkor2 ?? 0;
        }
    }

    private void AnlikSkoruGonder()
    {
        _anlikZamanlayici.Stop();
        _anlikBekliyor = false;
        try
        {
            _servis.AnlikHaritaSkoru(_macId, _sayac1.Deger, _sayac2.Deger, _anlikOlaySayisi);
        }
        catch (DogrulamaHatasi)
        {
            // Harita, maç ya da seri bu arada telefondan bitirildi; panel güncel hali gösterir.
            if (!_kapandi)
                SessizYenile();
        }
        catch (Exception hata)
        {
            // Anlık skor bir sonraki tıklamada yeniden gönderilir; bunun için iletişim kutusu açılmaz.
            System.Diagnostics.Trace.TraceError($"Anlık skor gönderilemedi: {hata}");
        }
    }

    /// <summary>
    /// Zamanlayıcıdan ve tema değişiminden yeniler: kullanıcının başlatmadığı bu yenilemede hata penceresi açılmaz,
    /// yakalanmayan bir hata da uygulamayı düşürmez. Panel bir sonraki değişiklikte yeniden denenir.
    /// </summary>
    private void SessizYenile()
    {
        try
        {
            VerileriYenile();
        }
        catch (Exception hata)
        {
            System.Diagnostics.Trace.TraceError($"Canlı panel yenilenemedi: {hata}");
        }
    }

    private void TakimSec(bool ikinci)
    {
        if (_ikinciTakim == ikinci)
            return;
        _ikinciTakim = ikinci;
        _lkpAtan.EditValue = _lkpAsist.EditValue = null;
        TakimSeciminiGoster();
        KadroyuYukle();
    }

    private void TakimSeciminiGoster()
    {
        var renk = TasarimRenkleri.Secili;
        foreach (var (dugme, secili) in new[] { (_btnTakim1, !_ikinciTakim), (_btnTakim2, _ikinciTakim) })
        {
            dugme.Appearance.BackColor = secili ? DXSkinColors.FillColors.Primary : Color.Empty;
            dugme.Appearance.ForeColor = secili ? renk.MorUzeri : Color.Empty;
            dugme.AccessibleDescription = secili ? "Seçili takım" : string.Empty;
        }
    }

    /// <summary>Seçili takımın kadrosunu listelere koyar; kadro aynıysa açık liste ve seçim bozulmaz.</summary>
    private void KadroyuYukle()
    {
        if (_mac is null)
            return;
        var kadro = (_ikinciTakim ? _mac.Takim2 : _mac.Takim1).Oyuncular
            .OrderBy(o => o.Id)
            .Select(o => new OyuncuSecenegi(o.Id, o.Nick))
            .ToList();
        if (_lkpAtan.Properties.DataSource is List<OyuncuSecenegi> mevcut && mevcut.SequenceEqual(kadro))
            return;

        foreach (var secici in new[] { _lkpAtan, _lkpAsist })
        {
            object? secili = secici.EditValue;
            secici.Properties.DataSource = kadro;
            secici.Properties.DropDownRows = Math.Clamp(kadro.Count, 1, 12);
            secici.EditValue = kadro.Any(o => Equals(o.Id, secili)) ? secili : null;
        }
    }

    private void EnterKaydeder(object? gonderen, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter || !_btnKaydet.Enabled || gonderen is ComboBoxEdit { IsPopupOpen: true })
            return;
        e.Handled = e.SuppressKeyPress = true;
        _btnKaydet.PerformClick();
    }

    private void GirisiKaydet()
    {
        if (_mac is null)
            return;
        if (_mac.Turnuva.Oyun.Brans.HaritaKullanir)
            HaritayiBitir(_mac);
        else
            GoluKaydet(_mac);
    }

    private void HaritayiBitir(Mac mac)
    {
        _anlikZamanlayici.Stop();
        try
        {
            // Ad boşsa telefon sayfasıyla aynı ad verilir.
            string ad = string.IsNullOrWhiteSpace(_cmbHarita.Text) ? $"{mac.Olaylar.Count + 1}. harita" : _cmbHarita.Text;
            _servis.HaritaEkle(_macId, ad, _sayac1.Deger, _sayac2.Deger, beklenenOlaySayisi: mac.Olaylar.Count);
            _anlikBekliyor = false;
        }
        catch (DogrulamaHatasi hata) when (hata.Tur == HataTuru.Cakisma)
        {
            // Aynı harita telefondan da bitirildi: uyarı gösterilirken panel güncel olay listesiyle gelsin.
            _anlikBekliyor = false;
            SessizYenile();
            throw;
        }
        finally
        {
            if (_anlikBekliyor)
                _anlikZamanlayici.Start();
        }

        if (!_cmbHarita.Properties.Items.Contains(_cmbHarita.Text) && !string.IsNullOrWhiteSpace(_cmbHarita.Text))
            _cmbHarita.Properties.Items.Add(_cmbHarita.Text);
        _cmbHarita.EditValue = null;
        Degisti();
    }

    private void GoluKaydet(Mac mac)
    {
        int? dakika = int.TryParse(_txtDakika.Text, out int d) ? d : null;
        _servis.GolEkle(_macId, _ikinciTakim ? mac.Takim2Id : mac.Takim1Id,
            _lkpAtan.EditValue as int?, _lkpAsist.EditValue as int?, dakika);
        _lkpAtan.EditValue = _lkpAsist.EditValue = null;
        _txtDakika.EditValue = null;
        Degisti();
    }

    private void SonOlayiGeriAl()
    {
        _servis.SonOlayiGeriAl(_macId);
        Degisti();
    }

    private void BaslatmayiGeriAl()
    {
        _anlikZamanlayici.Stop();
        _anlikBekliyor = false;
        _servis.CanliIptal(_macId);
        Degisti();
    }

    private void AnaIslem()
    {
        if (_mac?.Durum == MacDurumu.Planlandi)
        {
            _servis.CanliBaslat(_macId);
            Degisti();
            return;
        }

        if (_anlikBekliyor)
            AnlikSkoruGonder();
        SonucIslemleri.SonucPenceresi(this, _macId, VerileriYenile);
    }

    private void YayinBaglantisiniDuzenle() => YayinBaglantisiFormu.Goster(this, _macId, VerileriYenile);

    private void Degisti()
    {
        VerileriYenile();
        VeriOlaylari.Bildir(this);
    }

    /// <summary>Olay satırları, en yenisi başta. Golde sağdaki skor o golden sonraki skordur.</summary>
    private List<OlaySatiri> OlaySatirlari(Mac mac)
    {
        var satirlar = new List<OlaySatiri>();
        int skor1 = 0, skor2 = 0, haritaNo = 0;
        foreach (var olay in mac.Olaylar.OrderBy(o => o.Id))
        {
            bool birinci = olay.TakimId == mac.Takim1Id;
            var takim = birinci ? mac.Takim1 : mac.Takim2;
            if (birinci)
                skor1++;
            else
                skor2++;

            satirlar.Add(olay.Tur == OlayTuru.Harita
                ? new OlaySatiri($"{++haritaNo}. harita", takim, olay.HaritaAdi ?? string.Empty, null, $"{olay.HaritaSkor1}–{olay.HaritaSkor2}")
                : new OlaySatiri(
                    olay.Dakika is int dakika ? $"{dakika}. dk" : "–",
                    takim,
                    olay.OyuncuId is int atan ? Nick(atan) : "Gol",
                    olay.AsistOyuncuId is int asist ? $"asist {Nick(asist)}" : null,
                    $"{skor1}–{skor2}"));
        }

        satirlar.Reverse();
        return satirlar;
    }

    private string Nick(int oyuncuId)
    {
        var kadrodaki = _mac!.Takim1.Oyuncular.Concat(_mac.Takim2.Oyuncular).FirstOrDefault(o => o.Id == oyuncuId);
        if (kadrodaki is not null)
            return kadrodaki.Nick;
        // Maçtan sonra takım değiştiren oyuncu iki kadroda da yoktur.
        if (!_nickler.TryGetValue(oyuncuId, out var nick))
            _nickler[oyuncuId] = nick = new OyuncuServisi().Getir(oyuncuId)?.Nick ?? "Silinmiş oyuncu";
        return nick;
    }

    private void TemayiUygula()
    {
        var renk = TasarimRenkleri.Secili;
        _lblAlt.Appearance.ForeColor = _lblIpucu.Appearance.ForeColor = renk.Metin2;
        _girisKarti.TemayiUygula();
        _olayKarti.TemayiUygula();
        _olaylar.TemayiUygula();
        _sayac1.TemayiUygula();
        _sayac2.TemayiUygula();
        foreach (var (dugme, simge) in new[] { (_btnHakem, "qr-code"), (_btnYayin, "link"), (_btnGeriAl, "undo-2"), (_btnIptal, "undo-2") })
            dugme.ImageOptions.SvgImage = Simgeler.Cizgi(simge, renk.Metin);
        TakimSeciminiGoster();
        if (_mac is not null)
            SessizYenile();
        _duvar.Invalidate();
        _olaylar.Invalidate(true);
    }

    private int O(int piksel) => LogicalToDeviceUnits(piksel);

    /// <summary>
    /// Tasarımdaki 1366x800 yerleşimi. Pencere kısaysa skor duvarı küçülür, giriş kartı küçülmez: 1366x768
    /// ekranda görev çubuğuyla birlikte de hiçbir düğme kesilmez.
    /// </summary>
    private void Yerlestir()
    {
        if (ClientSize.Width < O(200) || ClientSize.Height < O(200))
            return;

        int sol = O(22), sag = ClientSize.Width - O(24), genislik = sag - sol;
        int y = O(4);

        int x = sag;
        foreach (var dugme in new[] { _btnYayin, _btnHakem })
        {
            int w = DugmeGenisligi(dugme);
            x -= w;
            dugme.Bounds = new Rectangle(x, y + O(6), w, O(36));
            x -= O(8);
        }
        _lblBaslik.Bounds = new Rectangle(sol, y, Math.Max(O(100), x - sol), O(34));
        _lblAlt.Bounds = new Rectangle(sol, y + O(34), Math.Max(O(100), x - sol), O(20));
        y += O(54) + O(12);

        int altY = ClientSize.Height - O(18) - O(36);
        const int kart = 284;
        int duvar = Math.Clamp(altY - O(16) - O(kart) - O(16) - y, O(120), O(264));
        _duvar.Bounds = new Rectangle(sol, y, genislik, duvar);
        y += duvar + O(16);

        int kartYuksekligi = altY - O(16) - y;
        int solKart = (int)((genislik - O(20)) * 1.15 / 2.15);
        _girisKarti.Bounds = new Rectangle(sol, y, solKart, kartYuksekligi);
        _olayKarti.Bounds = new Rectangle(sol + solKart + O(20), y, genislik - solKart - O(20), kartYuksekligi);
        GirisKartiniYerlestir(solKart, kartYuksekligi);
        OlayKartiniYerlestir(_olayKarti.Width, kartYuksekligi);

        int ana = DugmeGenisligi(_btnAna), iptal = DugmeGenisligi(_btnIptal);
        _btnAna.Bounds = new Rectangle(sag - ana, altY, ana, O(36));
        _btnIptal.Bounds = new Rectangle(sag - ana - O(8) - iptal, altY, iptal, O(36));
        int ipucuSag = _btnIptal.Visible ? _btnIptal.Left : _btnAna.Left;
        _lblIpucu.Bounds = new Rectangle(sol, altY, Math.Max(O(50), ipucuSag - O(14) - sol), O(36));
    }

    private void GirisKartiniYerlestir(int genislik, int yukseklik)
    {
        int p = O(16), ic = genislik - 2 * p;
        _lblGiris.Bounds = new Rectangle(p, p, ic, O(26));
        int y = p + O(26) + O(12);

        // E-spor: harita adı ve iki sayaç
        _lblHarita.Bounds = new Rectangle(p, y, ic, O(20));
        _cmbHarita.Bounds = new Rectangle(p, y + O(24), ic, O(36));
        int satir = y + O(24) + O(36) + O(12);
        foreach (var (plaka, ad, sayac) in new[] { (_plaka1, _lblTakim1, _sayac1), (_plaka2, _lblTakim2, _sayac2) })
        {
            int plakaGenisligi = RozetCizici.Genislik(O(30));
            plaka.Bounds = new Rectangle(p, satir, plakaGenisligi, O(36));
            sayac.Bounds = new Rectangle(genislik - p - O(148), satir, O(148), O(36));
            ad.Bounds = new Rectangle(p + plakaGenisligi + O(10), satir, Math.Max(O(20), sayac.Left - p - plakaGenisligi - O(20)), O(36));
            satir += O(36) + O(8);
        }

        // Saha sporu: takım seçimi başlığın sağında, atan ve asist yan yana, dakika altta
        int baslikGenisligi = O(110);
        int secim = Math.Min(O(180), (ic - baslikGenisligi - O(6)) / 2);
        _btnTakim2.Bounds = new Rectangle(genislik - p - secim, p - O(4), secim, O(34));
        _btnTakim1.Bounds = new Rectangle(_btnTakim2.Left - O(6) - secim, p - O(4), secim, O(34));
        if (_btnTakim1.Visible)
            _lblGiris.Width = baslikGenisligi;
        int yarim = (ic - O(14)) / 2;
        _lblAtan.Bounds = new Rectangle(p, y, yarim, O(20));
        _lkpAtan.Bounds = new Rectangle(p, y + O(24), yarim, O(36));
        _lblAsist.Bounds = new Rectangle(p + yarim + O(14), y, yarim, O(20));
        _lkpAsist.Bounds = new Rectangle(p + yarim + O(14), y + O(24), yarim, O(36));
        _lblDakika.Bounds = new Rectangle(p, y + O(74), O(120), O(20));
        _txtDakika.Bounds = new Rectangle(p, y + O(98), O(120), O(36));

        _btnKaydet.Bounds = new Rectangle(p, yukseklik - p - O(36), DugmeGenisligi(_btnKaydet), O(36));
    }

    private void OlayKartiniYerlestir(int genislik, int yukseklik)
    {
        int p = O(16);
        int geri = DugmeGenisligi(_btnGeriAl);
        _btnGeriAl.Bounds = new Rectangle(genislik - O(8) - geri, O(10), geri, O(34));
        _lblOlaylar.Bounds = new Rectangle(p, O(12), Math.Max(O(20), _btnGeriAl.Left - p), O(30));
        _olaylar.Bounds = new Rectangle(p, O(48), genislik - 2 * p, Math.Max(0, yukseklik - O(48) - O(12)));
    }

    private static int DugmeGenisligi(SimpleButton dugme) => EkranOgeleri.Genislik(dugme);

    private SimpleButton Dugme(string yazi, Action islem) => EkranOgeleri.Dugme(this, yazi, islem);

    private static LabelControl Etiket(string yazi = "") => EkranOgeleri.Etiket(yazi);

    /// <summary>Atan ve asist listelerindeki oyuncu.</summary>
    public sealed record OyuncuSecenegi(int Id, string Nick);
}
