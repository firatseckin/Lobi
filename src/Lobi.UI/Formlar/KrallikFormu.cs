using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using static Lobi.UI.Yardimcilar.EkranOgeleri;

namespace Lobi.UI.Formlar;

/// <summary>
/// Krallıklar: oyunun ya da tek turnuvasının sıralamaları. Hangi tabloların olduğuna oyunun branşı karar verir
/// (<see cref="Brans.Kralliklar"/>). İlk üç kart olarak, sonrası tablo olarak görünür; tıklanınca profil açılır.
/// </summary>
public class KrallikFormu : XtraForm, IYenilenebilir, IKendiBasligi
{
    /// <summary>Tabloda gösterilen en çok satır.</summary>
    private const int SatirSiniri = 50;

    /// <summary>Turnuva listesinde "Tüm turnuvalar" satırının değeri.</summary>
    private const int TumTurnuvalar = 0;

    private readonly IstatistikServisi _servis = new();
    private readonly LabelControl _lblBaslik = Baslik("Krallıklar", 21f);
    private readonly LabelControl _lblAlt = Etiket();
    private readonly LabelControl _lblOyun = Etiket("Oyun");
    private readonly LabelControl _lblTurnuva = Etiket("Turnuva");
    private readonly LookUpEdit _lkpOyun = new();
    private readonly LookUpEdit _lkpTurnuva = new();
    private readonly SekmeSeridi _sekmeler = new();
    private readonly KralKarti _kart1 = new(birinci: true);
    private readonly KralKarti _kart2 = new(birinci: false);
    private readonly KralKarti _kart3 = new(birinci: false);
    private readonly KrallikIzgarasi _tablo = new();
    private readonly LabelControl _lblBosBaslik = Baslik(string.Empty);
    private readonly LabelControl _lblBos = Paragraf();

    private int? _oyunId;
    private int _turnuvaId = TumTurnuvalar;
    private string? _kod;
    private bool _yukleniyor;

    public KrallikFormu()
    {
        Text = "Krallıklar";
        SecimKur(_lkpOyun, "Oyun", 190);
        SecimKur(_lkpTurnuva, "Turnuva", 260);
        _lkpOyun.EditValueChanged += (_, _) =>
        {
            if (_yukleniyor || _lkpOyun.EditValue is not int id)
                return;
            (_oyunId, _turnuvaId) = (id, TumTurnuvalar);
            Islem.Guvenli(this, VerileriYenile);
        };
        _lkpTurnuva.EditValueChanged += (_, _) =>
        {
            if (_yukleniyor || _lkpTurnuva.EditValue is not int id)
                return;
            _turnuvaId = id;
            Islem.Guvenli(this, VerileriYenile);
        };
        _sekmeler.Secildi += kod =>
        {
            _kod = kod;
            Islem.Guvenli(this, VerileriYenile);
        };
        foreach (var kart in new[] { _kart1, _kart2, _kart3 })
            kart.Click += (_, _) => { if (kart.Satir is { } satir) ProfilAc(satir); };
        _tablo.Secildi += ProfilAc;

        Controls.AddRange(new Control[]
        {
            _lblBaslik, _lblAlt, _lblOyun, _lkpOyun, _lblTurnuva, _lkpTurnuva, _sekmeler, _kart1, _kart2, _kart3, _tablo,
            _lblBosBaslik, _lblBos
        });

        _lblBos.Appearance.Font = new Font(WindowsFormsSettings.DefaultFont.FontFamily, 10f);
        TemayiUygula();
        Resize += (_, _) => Yerlestir();
        Load += (_, _) => Islem.Guvenli(this, VerileriYenile);
        EventHandler temaDegisti = (_, _) => TemayiUygula();
        UserLookAndFeel.Default.StyleChanged += temaDegisti;
        FormClosed += (_, _) => UserLookAndFeel.Default.StyleChanged -= temaDegisti;
    }

    private void SecimKur(LookUpEdit lkp, string ad, int listeGenisligi)
    {
        lkp.Properties.ValueMember = nameof(Secenek.Id);
        lkp.Properties.DisplayMember = nameof(Secenek.Ad);
        lkp.Properties.Columns.Add(new LookUpColumnInfo(nameof(Secenek.Ad), ad));
        lkp.Properties.ShowHeader = false;
        lkp.Properties.ShowFooter = false;
        lkp.Properties.AutoHeight = false;
        lkp.Properties.PopupWidth = LogicalToDeviceUnits(listeGenisligi);
        lkp.Properties.NullText = "Oyun yok";
        lkp.AccessibleName = ad;
    }

    public void VerileriYenile()
    {
        var oyunlar = new OyunServisi().Listele();
        var turnuvalar = new TurnuvaServisi().Listele();

        if (oyunlar.All(o => o.Id != _oyunId))
        {
            // İlk açılışta en son oynanan oyun gelir ki ekran boş görünmesin.
            _oyunId = (turnuvalar.FirstOrDefault(t => t.Maclar.Any(m => m.Durum == MacDurumu.Oynandi)) ?? turnuvalar.FirstOrDefault())?.OyunId
                ?? oyunlar.FirstOrDefault()?.Id;
        }

        var oyununTurnuvalari = turnuvalar.Where(t => t.OyunId == _oyunId).ToList();
        if (oyununTurnuvalari.All(t => t.Id != _turnuvaId))
            _turnuvaId = TumTurnuvalar;

        _yukleniyor = true;
        try
        {
            Doldur(_lkpOyun, oyunlar.Select(o => new Secenek(o.Id, o.Ad)), _oyunId);
            Doldur(_lkpTurnuva, oyununTurnuvalari.Select(t => new Secenek(t.Id, t.Ad)).Prepend(new(TumTurnuvalar, "Tüm turnuvalar")), _turnuvaId);
        }
        finally
        {
            _yukleniyor = false;
        }

        var oyun = oyunlar.FirstOrDefault(o => o.Id == _oyunId);
        foreach (var kontrol in new Control[] { _lblOyun, _lkpOyun, _lblTurnuva, _lkpTurnuva, _sekmeler })
            kontrol.Visible = oyun is not null;
        _lblAlt.Text = oyun is null ? string.Empty
            : oyun.Brans.TakimMaclariSayilir ? "Oyuncu takımdayken oynanan bütün maçlar sayılır"
            : "Yalnızca verisi girilen maçlar sayılır";
        if (oyun is null)
        {
            BosGoster("Henüz oyun yok", "Oyunlar ekranından bir oyun ekle, turnuva kur; maçlar oynandıkça sıralamalar burada oluşur.");
            return;
        }

        var kralliklar = oyun.Brans.Kralliklar;
        var tur = kralliklar.FirstOrDefault(k => k.Kod == _kod) ?? kralliklar[0];
        _kod = tur.Kod;
        _sekmeler.Goster(kralliklar.Select(k => new Sekme(k.Kod, k.Baslik)).ToList(), tur.Kod, "Krallık türü");

        int? turnuva = _turnuvaId == TumTurnuvalar ? null : _turnuvaId;
        var (satirlar, basliklar) = tur.Kod == KrallikTuru.HaritaKodu ? HaritaSatirlari(oyun.Id, turnuva) : OyuncuSatirlari(oyun, tur, turnuva);
        if (satirlar.Count == 0)
        {
            bool macVar = oyununTurnuvalari.Any(t => (turnuva is null || t.Id == turnuva) && t.Maclar.Any(m => m.Durum == MacDurumu.Oynandi));
            BosGoster(macVar ? $"{tur.Baslik} için henüz veri yok" : "Henüz oynanmış maç yok", VeriNeredenGelir(oyun.Brans, tur.Kod));
            return;
        }

        _lblBosBaslik.Visible = _lblBos.Visible = false;
        _kart1.Satir = satirlar[0];
        _kart2.Satir = satirlar.ElementAtOrDefault(1);
        _kart3.Satir = satirlar.ElementAtOrDefault(2);
        _tablo.Goster(satirlar.Skip(3).ToList(), basliklar, takimTablosu: tur.Kod == KrallikTuru.HaritaKodu);
        _tablo.Visible = satirlar.Count > 3;
        Yerlestir();
    }

    private static void Doldur(LookUpEdit lkp, IEnumerable<Secenek> secenekler, int? secili)
    {
        var yeni = secenekler.ToList();
        if (lkp.Properties.DataSource is not List<Secenek> eski || !eski.SequenceEqual(yeni))
            lkp.Properties.DataSource = yeni;
        lkp.Properties.DropDownRows = Math.Clamp(yeni.Count, 1, 12);
        lkp.EditValue = secili;
    }

    private (List<KralSatiri>, List<string>) OyuncuSatirlari(Oyun oyun, KrallikTuru tur, int? turnuvaId)
    {
        var brans = oyun.Brans;
        var asil = brans.KrallikAlanlari.FirstOrDefault(a => a.Kod == tur.Kod); // MVP bir istatistik alanı değildir
        var digerleri = brans.IstatistikAlanlari.Where(a => a.Kod != tur.Kod).ToList();
        var tablo = _servis.KrallikAyrintilari(oyun.Id, tur.Kod, turnuvaId, SatirSiniri);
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

    private (List<KralSatiri>, List<string>) HaritaSatirlari(int oyunId, int? turnuvaId)
    {
        var tablo = _servis.HaritaSiralamasi(oyunId, turnuvaId);
        double enIyi = tablo.Count == 0 ? 1 : Math.Max(1, tablo[0].Satir.Yuzde);
        var satirlar = tablo.Select(t => new KralSatiri(
            t.Satir.Sira, null, t.Takim.Ad, t.Takim, $"%{t.Satir.Yuzde}", t.Satir.Yuzde / enIyi,
            $"{t.Satir.Oynanan} haritada {t.Satir.Kazanilan} galibiyet",
            $"{t.Satir.Oynanan} haritada {t.Satir.Kazanilan} galibiyet",
            [$"%{t.Satir.Yuzde}", t.Satir.Kazanilan.ToString(), t.Satir.Oynanan.ToString()])).ToList();
        return (satirlar, ["Oran", "Kazanılan", "Oynanan"]);
    }

    /// <summary>Boş tabloda, bu verinin uygulamanın neresinden girildiğini anlatır.</summary>
    private static string VeriNeredenGelir(Brans brans, string kod) => kod switch
    {
        KrallikTuru.MvpKodu => "Sonuç girerken maçın oyuncusunu (MVP) seçince burada sayılır.",
        KrallikTuru.HaritaKodu => "Sonucu girilen maçların harita skorlarından kendiliğinden hesaplanır.",
        "A" when brans.GolOlayiKullanir => "Canlı panelde ya da hakem telefonunda golü girerken asisti yapanı da seç; maç bitince burada sıralanır.",
        _ when brans.GolOlayiKullanir => "Golleri canlı panelden ya da hakem telefonundan gir; maç bitince burada sıralanır. " +
                                         "Sonucu elle yazılan maçta golü kimin attığı bilinmez.",
        _ => "Kill, death ve asist, maçın sonuç penceresindeki oyuncu tablosuna yazılır; kaydedince burada sıralanır."
    };

    private void BosGoster(string baslik, string aciklama)
    {
        _kart1.Satir = _kart2.Satir = _kart3.Satir = null;
        _tablo.Visible = false;
        _lblBosBaslik.Text = baslik;
        _lblBos.Text = aciklama;
        _lblBosBaslik.Visible = _lblBos.Visible = true;
        Yerlestir();
    }

    private void ProfilAc(KralSatiri satir) => Islem.Guvenli(this, () =>
    {
        if (satir.OyuncuId is int oyuncu)
            OyuncuProfiliFormu.Ac(ParentForm, oyuncu);
        else
            TakimProfiliFormu.Ac(ParentForm, satir.Takim.Id);
    });

    private void TemayiUygula()
    {
        var renk = TasarimRenkleri.Secili;
        _lblAlt.Appearance.ForeColor = _lblBos.Appearance.ForeColor = renk.Metin2;
        Invalidate(true);
    }

    private void Yerlestir()
    {
        int O(int piksel) => LogicalToDeviceUnits(piksel);
        if (ClientSize.Width < O(300) || ClientSize.Height < O(300))
            return;

        int sol = O(22), sag = ClientSize.Width - O(24), genislik = sag - sol;
        _lkpTurnuva.Bounds = new Rectangle(sag - O(200), O(30), O(200), O(36));
        _lblTurnuva.Bounds = new Rectangle(sag - O(200), O(8), O(200), O(20));
        _lkpOyun.Bounds = new Rectangle(_lkpTurnuva.Left - O(8) - O(170), O(30), O(170), O(36));
        _lblOyun.Bounds = new Rectangle(_lkpOyun.Left, O(8), O(170), O(20));
        int baslikGenisligi = Math.Max(O(80), _lkpOyun.Left - O(16) - sol);
        _lblBaslik.Bounds = new Rectangle(sol, O(10), baslikGenisligi, O(34));
        _lblAlt.Bounds = new Rectangle(sol, O(44), baslikGenisligi, O(20));

        int y = O(82);
        _sekmeler.Height = O(40);
        _sekmeler.Bounds = new Rectangle(sol, y, Math.Min(genislik, _sekmeler.IstenenGenislik), O(40));
        y += O(40) + O(16);
        _lblBosBaslik.Bounds = new Rectangle(sol, y + O(8), genislik, O(28));
        _lblBos.Bounds = new Rectangle(sol, y + O(40), Math.Min(genislik, O(620)), O(64));

        // Tasarımda birincinin kartı 252 pikseldir; kısa pencerede tabloya da yer kalsın diye küçülür.
        int kart = Math.Clamp((int)(ClientSize.Height * 0.36), O(170), O(252));
        int buyuk = _kart2.Satir is null ? genislik : (int)((genislik - O(16)) * 0.6);
        _kart1.Bounds = new Rectangle(sol, y, buyuk, kart);
        int kucuk = (kart - O(16)) / 2, x = sol + buyuk + O(16);
        _kart2.Bounds = new Rectangle(x, y, sag - x, kucuk);
        _kart3.Bounds = new Rectangle(x, y + kart - kucuk, sag - x, kucuk);
        y += kart + O(12);
        _tablo.Bounds = new Rectangle(sol, y, genislik, Math.Max(O(80), ClientSize.Height - y - O(12)));
    }

    private sealed record Secenek(int Id, string Ad);
}
