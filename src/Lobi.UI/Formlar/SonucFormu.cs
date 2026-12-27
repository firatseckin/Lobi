using System.ComponentModel;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;

namespace Lobi.UI.Formlar;

/// <summary>
/// Bir maçın sonucunu girme, düzeltme ve canlı maçı bitirme penceresi: skor, MVP, e-sporda harita satırları ve
/// isteğe bağlı oyuncu istatistikleri. Hepsi tek seferde kaydedilir.
/// </summary>
public class SonucFormu : DuzenlemeFormu
{
    private const int Kenar = 20;

    private readonly MacServisi _servis = new();
    private readonly IstatistikServisi _istatistikServisi = new();
    private readonly Mac _mac;
    private readonly bool _espor;
    private readonly IReadOnlyList<int> _gorulenOlaylar;
    private readonly Panel _icerik = new();
    private readonly LabelControl _lblBaslik = Etiket();
    private readonly SkorDuvari _duvar = new();
    private readonly SkorSayaci _sayac1 = new();
    private readonly SkorSayaci _sayac2 = new();
    private readonly LabelControl _lblMvp = Etiket("Maçın oyuncusu (MVP)");
    private readonly LookUpEdit _lkpMvp = new();
    private readonly LabelControl _lblOneri = Etiket();
    private readonly LabelControl _lblTaraftar = Etiket();
    private readonly LabelControl _lblHaritalar = Etiket("Haritalar (eklemek için boş satıra yaz)");
    private readonly GridControl _izgaraHaritalar = new();
    private readonly LabelControl _lblIstatistik = Etiket("Oyuncu istatistikleri (isteğe bağlı)");
    private readonly GridControl _izgaraIstatistik = new();
    private readonly LabelControl _lblNot = Etiket();
    private readonly BindingList<HaritaSatiri> _haritalar = new();
    private readonly List<OyuncuSatiri> _oyuncular = new();
    private readonly List<MvpSecenegi> _mvpSecenekleri;
    private bool _mvpElleSecildi;
    private bool _oneriYaziliyor;

    public SonucFormu(Mac mac)
    {
        _mac = mac;
        _espor = mac.Turnuva.Oyun.Brans.HaritaKullanir;
        _gorulenOlaylar = mac.Olaylar.Select(o => o.Id).ToList();
        bool oynandi = mac.Durum == MacDurumu.Oynandi;
        Text = oynandi ? "Sonucu düzelt" : mac.Durum == MacDurumu.Canli ? "Maçı bitir" : "Sonuç gir";
        BoyutuAyarla(_espor ? new Size(940, 660) : new Size(560, 430));

        _lblBaslik.Text = $"{mac.Turnuva.Ad}, {mac.Turnuva.TurAdi(mac.Tur)}";
        _lblBaslik.Appearance.ForeColor = _lblNot.Appearance.ForeColor = _lblOneri.Appearance.ForeColor =
            _lblTaraftar.Appearance.ForeColor = TasarimRenkleri.Secili.Metin2;
        foreach (var etiket in new[] { _lblMvp, _lblHaritalar, _lblIstatistik })
            etiket.Appearance.FontStyleDelta = FontStyle.Bold;

        (_sayac1.Deger, _sayac2.Deger) = oynandi ? (mac.Skor1 ?? 0, mac.Skor2 ?? 0) : mac.CanliSkor;
        _sayac1.AdVer(mac.Takim1.Ad);
        _sayac2.AdVer(mac.Takim2.Ad);
        _sayac1.DegerDegisti += (_, _) => SkorDegisti();
        _sayac2.DegerDegisti += (_, _) => SkorDegisti();

        _mvpSecenekleri = MvpSecenekleri(mac);
        MvpListesiniHazirla();
        // Oynanmış maçta organizatörün eski kararı (boş bıraktıysa da) korunur; öneri yalnızca yazı olarak görünür.
        _mvpElleSecildi = oynandi;

        if (_espor)
        {
            HaritalariHazirla();
            IstatistikleriHazirla();
        }

        _lblNot.Text = NotMetni();
        _lblNot.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        TaraftarMvpsiniGoster(oynandi);

        _icerik.Controls.AddRange(new Control[] { _lblBaslik, _duvar, _sayac1, _sayac2, _lblMvp, _lkpMvp, _lblOneri, _lblTaraftar });
        if (_espor)
            _icerik.Controls.AddRange(new Control[] { _lblHaritalar, _izgaraHaritalar, _lblIstatistik, _izgaraIstatistik });
        _icerik.Controls.Add(_lblNot);
        _icerik.Resize += (_, _) => Yerlestir();
        IcerikKoy(_icerik);
        HataAlani(_lkpMvp, nameof(Mac.MvpOyuncuId));

        SkorDegisti();
    }

    /// <summary>Kaydedince servisin döndürdüğü özet: yeni tur açıldı mı, turnuva bitti mi.</summary>
    public SonucOzeti? Ozet { get; private set; }

    protected override void Kaydet()
    {
        var haritalar = _espor ? HaritaGirisleri() : null;
        var istatistikler = _espor ? IstatistikGirisleri() : null;
        int skor1 = _sayac1.Deger, skor2 = _sayac2.Deger;

        bool skorYeni = _mac.Durum != MacDurumu.Oynandi || (skor1, skor2) != (_mac.Skor1, _mac.Skor2);
        if (_espor && skorYeni && _mac.Turnuva.SeriSuruyorMu(skor1, skor2)
            && XtraMessageBox.Show(this,
                $"Seri henüz bitmedi: BO{_mac.Turnuva.SeriUzunlugu} serisinde {skor1} - {skor2} skoruyla kazanan belli değil.\n\n" +
                "Yine de bu skorla bitirilsin mi?", "Seri henüz bitmedi",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            throw new OperationCanceledException();

        Ozet = _servis.SonucKaydet(_mac.Id, new SonucGirisi(skor1, skor2, _lkpMvp.EditValue as int?)
        {
            Haritalar = haritalar,
            Istatistikler = istatistikler,
            GorulenOlaylar = _gorulenOlaylar
        });
    }

    private void SkorDegisti()
    {
        _duvar.Goster(_mac.Takim1, _mac.Takim2, _sayac1.Deger, _sayac2.Deger);
        OneriyiGuncelle();
    }

    /// <summary>Yazılan skor ve istatistiklere göre MVP önerir; organizatör elle seçtiyse seçimine dokunmaz.</summary>
    private void OneriyiGuncelle()
    {
        var oneri = _istatistikServisi.MvpOnerisi(_mac.Id, _sayac1.Deger, _sayac2.Deger, GecerliIstatistikler())
            is int id ? _mvpSecenekleri.FirstOrDefault(s => s.Id == id) : null;
        if (!_mvpElleSecildi)
        {
            _oneriYaziliyor = true;
            _lkpMvp.EditValue = oneri?.Id;
            _oneriYaziliyor = false;
        }

        _lblOneri.Text = oneri is not null
            ? $"Öneri: {oneri.Nick} ({(_espor ? "istatistiklere" : "gol ve asistlere")} göre). Değiştirebilirsin."
            : _espor ? "Kazanan takımın istatistikleri girilince MVP önerilir." : "Kazanan takımın golcüsü belli olmadığı için öneri yok.";
    }

    private void TaraftarMvpsiniGoster(bool oynandi)
    {
        _lblTaraftar.Visible = oynandi;
        if (!oynandi)
            return;
        _lblTaraftar.Text = new TaraftarServisi().Mvp(_mac.Id) is { } mvp
            ? $"Taraftarın MVP'si: {mvp.Nick} ({mvp.Oy} / {mvp.Toplam} oy)"
            : "Taraftarın MVP'si: henüz oy yok";
    }

    private string NotMetni() => _mac.Turnuva switch
    {
        LigTurnuvasi lig => $"Galibiyet {lig.GalibiyetPuani}, beraberlik {lig.BeraberlikPuani} puan.",
        ElemeTurnuvasi when !_espor => "Eleme maçında beraberlik olmaz. Uzatma ya da penaltılarla bittiyse skoru kazanan belli olacak şekilde gir.",
        ElemeTurnuvasi => "Eleme maçında beraberlik olmaz; kazanan bir sonraki tura çıkar.",
        _ => string.Empty
    } + (_espor ? " Harita girersen skor haritalardan hesaplanır, istersen elle değiştirebilirsin." : string.Empty);

    /// <summary>
    /// MVP listesi: iki takımın kadrosu. Daha önce seçilmiş MVP sonradan takım değiştirdiyse
    /// o da listede kalır ki seçim kaybolmasın.
    /// </summary>
    private static List<MvpSecenegi> MvpSecenekleri(Mac mac)
    {
        var secenekler = new[] { mac.Takim1, mac.Takim2 }
            .SelectMany(t => t.Oyuncular.OrderBy(o => o.Id).Select(o => new MvpSecenegi(o.Id, o.Nick, t.Ad)))
            .ToList();
        if (mac.MvpOyuncu is { } eski && secenekler.All(s => s.Id != eski.Id))
            secenekler.Add(new MvpSecenegi(eski.Id, eski.Nick, "sonradan takım değiştirdi"));
        return secenekler;
    }

    private void MvpListesiniHazirla()
    {
        _lkpMvp.Properties.DataSource = _mvpSecenekleri;
        _lkpMvp.Properties.ValueMember = nameof(MvpSecenegi.Id);
        _lkpMvp.Properties.DisplayMember = nameof(MvpSecenegi.Gosterim);
        _lkpMvp.Properties.Columns.Add(new LookUpColumnInfo(nameof(MvpSecenegi.Nick), "Oyuncu"));
        _lkpMvp.Properties.Columns.Add(new LookUpColumnInfo(nameof(MvpSecenegi.Takim), "Takım"));
        _lkpMvp.Properties.NullText = "Seçilmedi (isteğe bağlı)";
        _lkpMvp.Properties.AllowNullInput = DefaultBoolean.True;
        _lkpMvp.Properties.AutoHeight = false;
        _lkpMvp.Properties.ShowHeader = false;
        _lkpMvp.Properties.ShowFooter = false;
        _lkpMvp.Properties.DropDownRows = Math.Clamp(_mvpSecenekleri.Count, 1, 14);
        _lkpMvp.Properties.Buttons.Add(new EditorButton(ButtonPredefines.Clear) { ToolTip = "Seçimi kaldır" });
        _lkpMvp.ButtonClick += (_, e) =>
        {
            if (e.Button.Kind != ButtonPredefines.Clear)
                return;
            _lkpMvp.EditValue = null;
            _mvpElleSecildi = true;
        };
        _lkpMvp.EditValue = _mac.MvpOyuncuId;
        _lkpMvp.EditValueChanged += (_, _) =>
        {
            if (!_oneriYaziliyor)
                _mvpElleSecildi = true;
        };
    }

    private void HaritalariHazirla()
    {
        foreach (var olay in _mac.Olaylar.Where(o => o.Tur == OlayTuru.Harita).OrderBy(o => o.Id))
            _haritalar.Add(new HaritaSatiri { Ad = olay.HaritaAdi, Skor1 = olay.HaritaSkor1, Skor2 = olay.HaritaSkor2 });

        var gorunum = Tablo(_izgaraHaritalar);
        gorunum.OptionsView.NewItemRowPosition = NewItemRowPosition.Bottom;
        _izgaraHaritalar.DataSource = _haritalar;

        var adlar = new RepositoryItemComboBox { MaxLength = 40 };
        adlar.Items.AddRange(new CanliMacServisi().HaritaAdlari(_mac.Turnuva.OyunId));
        _izgaraHaritalar.RepositoryItems.Add(adlar);
        var ad = gorunum.Columns.AddVisible(nameof(HaritaSatiri.Ad), "Harita");
        ad.ColumnEdit = adlar;
        ad.Width = LogicalToDeviceUnits(200);
        SayiSutunu(_izgaraHaritalar, gorunum, nameof(HaritaSatiri.Skor1), _mac.Takim1.Kisaltma);
        SayiSutunu(_izgaraHaritalar, gorunum, nameof(HaritaSatiri.Skor2), _mac.Takim2.Kisaltma);

        gorunum.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete && gorunum.IsDataRow(gorunum.FocusedRowHandle))
                gorunum.DeleteRow(gorunum.FocusedRowHandle);
        };
        _haritalar.ListChanged += (_, _) => HaritalardanSkor();
        gorunum.CellValueChanged += (_, _) => HaritalardanSkor();
    }

    /// <summary>Haritalar değişince skor kazanılan harita sayısı olur; kullanıcı sonra elle değiştirebilir.</summary>
    private void HaritalardanSkor()
    {
        var bitenler = _haritalar.Where(h => h.Skor1 is not null && h.Skor2 is not null).ToList();
        if (bitenler.Count == 0)
            return;
        _sayac1.Deger = bitenler.Count(h => h.Skor1 > h.Skor2);
        _sayac2.Deger = bitenler.Count(h => h.Skor2 > h.Skor1);
        SkorDegisti();
    }

    private void IstatistikleriHazirla()
    {
        var alanlar = _mac.Turnuva.Oyun.Brans.IstatistikAlanlari;
        foreach (var satir in _istatistikServisi.GirisListesi(_mac.Id))
        {
            _oyuncular.Add(new OyuncuSatiri
            {
                OyuncuId = satir.OyuncuId,
                Nick = satir.Nick,
                Grup = satir.TakimId == _mac.Takim1Id ? 0 : satir.TakimId == _mac.Takim2Id ? 1 : 2,
                Deger1 = satir.Degerler?.Deger1,
                Deger2 = satir.Degerler?.Deger2,
                Deger3 = satir.Degerler?.Deger3
            });
        }

        var gorunum = Tablo(_izgaraIstatistik);
        _izgaraIstatistik.DataSource = _oyuncular;
        var grup = gorunum.Columns.AddField(nameof(OyuncuSatiri.Grup));
        grup.GroupIndex = 0;
        gorunum.GroupFormat = "{1}";
        gorunum.OptionsBehavior.AutoExpandAllGroups = true;
        gorunum.CustomColumnDisplayText += (_, e) =>
        {
            if (e.Column == grup && e.Value is int no)
                e.DisplayText = no switch { 0 => _mac.Takim1.Ad, 1 => _mac.Takim2.Ad, _ => "Kadrodan ayrılanlar" };
        };

        var nick = gorunum.Columns.AddVisible(nameof(OyuncuSatiri.Nick), "Oyuncu");
        nick.OptionsColumn.AllowEdit = nick.OptionsColumn.AllowFocus = false;
        nick.Width = LogicalToDeviceUnits(200);
        string[] degerler = [nameof(OyuncuSatiri.Deger1), nameof(OyuncuSatiri.Deger2), nameof(OyuncuSatiri.Deger3)];
        foreach (var (alan, ozellik) in alanlar.Zip(degerler))
            SayiSutunu(_izgaraIstatistik, gorunum, ozellik, alan.Ad);
        gorunum.CellValueChanged += (_, _) => OneriyiGuncelle();
    }

    /// <summary>Üç değeri de boş bırakılan oyuncu kaydedilmez; biri yazıldıysa ötekiler sıfır sayılır.</summary>
    private List<IstatistikSatiri> GecerliIstatistikler() => _oyuncular
        .Where(o => o.Deger1 is not null || o.Deger2 is not null || o.Deger3 is not null)
        .Select(o => new IstatistikSatiri(o.OyuncuId, o.Deger1 ?? 0, o.Deger2 ?? 0, o.Deger3 ?? 0))
        .ToList();

    private List<IstatistikSatiri> IstatistikGirisleri()
    {
        DuzenlemeyiBitir(_izgaraIstatistik);
        return GecerliIstatistikler();
    }

    private List<HaritaGirisi> HaritaGirisleri()
    {
        DuzenlemeyiBitir(_izgaraHaritalar);
        var dolular = _haritalar.Where(h => !string.IsNullOrWhiteSpace(h.Ad) || h.Skor1 is not null || h.Skor2 is not null).ToList();
        if (dolular.Any(h => h.Skor1 is null || h.Skor2 is null))
            throw new DogrulamaHatasi("Haritalarda iki takımın skorunu da gir ya da satırı Delete ile sil.");
        return dolular
            .Select((h, i) => new HaritaGirisi(string.IsNullOrWhiteSpace(h.Ad) ? $"{i + 1}. harita" : h.Ad.Trim(), h.Skor1!.Value, h.Skor2!.Value))
            .ToList();
    }

    /// <summary>Hücrede yazılmakta olan değeri satıra geçirir.</summary>
    private static void DuzenlemeyiBitir(GridControl izgara)
    {
        var gorunum = (GridView)izgara.MainView;
        gorunum.CloseEditor();
        gorunum.UpdateCurrentRow();
    }

    private static GridView Tablo(GridControl izgara)
    {
        var gorunum = new GridView(izgara);
        izgara.MainView = gorunum;
        gorunum.OptionsView.ShowGroupPanel = false;
        gorunum.OptionsView.ShowIndicator = false;
        gorunum.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        gorunum.OptionsCustomization.AllowSort = gorunum.OptionsCustomization.AllowFilter = gorunum.OptionsCustomization.AllowGroup = false;
        gorunum.OptionsMenu.EnableColumnMenu = false;
        gorunum.OptionsNavigation.EnterMoveNextColumn = true;
        gorunum.OptionsBehavior.EditorShowMode = EditorShowMode.MouseDown;
        gorunum.OptionsDetail.EnableMasterViewMode = false;
        return gorunum;
    }

    private void SayiSutunu(GridControl izgara, GridView gorunum, string alan, string baslik)
    {
        var sayi = new RepositoryItemSpinEdit
        {
            IsFloatValue = false,
            MinValue = 0,
            MaxValue = OyuncuMacIstatistigi.DegerSiniri,
            AllowNullInput = DefaultBoolean.True
        };
        sayi.Buttons.Clear();
        izgara.RepositoryItems.Add(sayi);
        var sutun = gorunum.Columns.AddVisible(alan, baslik);
        sutun.ColumnEdit = sayi;
        sutun.Width = LogicalToDeviceUnits(64);
        sutun.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Center;
        sutun.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Center;
    }

    /// <summary>İstenen boyutu (%100 ölçekte) uygular; ekrana sığmıyorsa kısaltır.</summary>
    private void BoyutuAyarla(Size boyut)
    {
        var istenen = LogicalToDeviceUnits(boyut);
        var ekran = Screen.PrimaryScreen?.WorkingArea.Size ?? istenen;
        ClientSize = new Size(
            Math.Min(istenen.Width, ekran.Width - LogicalToDeviceUnits(24)),
            Math.Min(istenen.Height, ekran.Height - LogicalToDeviceUnits(56)));
    }

    private int O(int piksel) => LogicalToDeviceUnits(piksel);

    private void Yerlestir()
    {
        int sol = O(Kenar), genislik = _icerik.ClientSize.Width - 2 * O(Kenar);
        int alt = _icerik.ClientSize.Height;
        if (genislik < O(200) || alt < O(200))
            return;

        _lblBaslik.Bounds = new Rectangle(sol, O(10), genislik, O(24));
        _duvar.Bounds = new Rectangle(sol, O(40), genislik, O(132));
        int y = O(40) + O(132) + O(8);
        int sayac = O(148);
        _sayac1.Bounds = new Rectangle(sol + (genislik / 2 - sayac) / 2, y, sayac, O(36));
        _sayac2.Bounds = new Rectangle(sol + genislik / 2 + (genislik / 2 - sayac) / 2, y, sayac, O(36));
        y += O(36) + O(12);

        int notY = alt - O(26);
        _lblNot.Bounds = new Rectangle(sol, _espor ? notY : alt - O(42), genislik, _espor ? O(24) : O(40));
        int solSutun = _espor ? (genislik - O(20)) * 45 / 100 : genislik;

        _lblMvp.Bounds = new Rectangle(sol, y, solSutun, O(22));
        _lkpMvp.Bounds = new Rectangle(sol, y + O(24), solSutun, O(34));
        _lblOneri.Bounds = new Rectangle(sol, y + O(60), solSutun, O(22));
        _lblTaraftar.Bounds = new Rectangle(sol, y + O(82), solSutun, O(22));
        if (!_espor)
            return;

        int x2 = sol + solSutun + O(20);
        _lblIstatistik.Bounds = new Rectangle(x2, y, genislik - solSutun - O(20), O(22));
        _izgaraIstatistik.Bounds = new Rectangle(x2, y + O(26), genislik - solSutun - O(20), notY - O(8) - y - O(26));
        int haritaY = y + (_mac.Durum == MacDurumu.Oynandi ? O(112) : O(90));
        _lblHaritalar.Bounds = new Rectangle(sol, haritaY, solSutun, O(22));
        _izgaraHaritalar.Bounds = new Rectangle(sol, haritaY + O(26), solSutun, notY - O(8) - haritaY - O(26));
    }

    private static LabelControl Etiket(string yazi = "")
    {
        var etiket = new LabelControl { Text = yazi, AutoSizeMode = LabelAutoSizeMode.None, AutoEllipsis = true, UseMnemonic = false };
        etiket.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        return etiket;
    }

    private sealed record MvpSecenegi(int Id, string Nick, string Takim)
    {
        public string Gosterim => $"{Nick}  ({Takim})";
    }

    /// <summary>Harita tablosunun satırı.</summary>
    public sealed class HaritaSatiri
    {
        public string? Ad { get; set; }

        public int? Skor1 { get; set; }

        public int? Skor2 { get; set; }
    }

    /// <summary>İstatistik tablosunun satırı; değerlerin anlamı branşın alan sırasıdır.</summary>
    public sealed class OyuncuSatiri
    {
        public int OyuncuId { get; init; }

        public string Nick { get; init; } = string.Empty;

        /// <summary>0 birinci takım, 1 ikinci takım, 2 kadrodan ayrılmış.</summary>
        public int Grup { get; init; }

        public int? Deger1 { get; set; }

        public int? Deger2 { get; set; }

        public int? Deger3 { get; set; }
    }
}
