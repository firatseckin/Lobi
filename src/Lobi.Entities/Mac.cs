namespace Lobi.Entities;

/// <summary>Bir turnuvada iki takım arasındaki maç.</summary>
public class Mac : BaseEntity
{
    /// <summary>Yayın bağlantısının en fazla uzunluğu (karakter).</summary>
    public const int YayinBaglantisiSiniri = 300;

    /// <summary>Gol dakikasının üst sınırı (uzatmalar dahil bolca yeter).</summary>
    public const int DakikaSiniri = 200;

    private string? _yayinBaglantisi;

    public int TurnuvaId { get; set; }

    public Turnuva Turnuva { get; set; } = null!;

    public int Takim1Id { get; set; }

    public Takim Takim1 { get; set; } = null!;

    public int Takim2Id { get; set; }

    public Takim Takim2 { get; set; } = null!;

    /// <summary>Lig için hafta, eleme için tur numarası (1'den başlar).</summary>
    public int Tur { get; set; }

    /// <summary>Tur içindeki sıra; eleme ağacında hangi maçın kazananının kiminle eşleşeceğini belirler.</summary>
    public int EslesmeNo { get; set; }

    public DateTime? Tarih { get; set; }

    // Skor ve durum dışarıdan doğrudan değiştirilemez; yalnızca SonucGir ile kurallara uygun girilir (kapsülleme).
    public int? Skor1 { get; private set; }

    public int? Skor2 { get; private set; }

    public MacDurumu Durum { get; private set; } = MacDurumu.Planlandi;

    /// <summary>Canlı e-spor maçında o an oynanan haritanın skoru (Takım 1 açısından); girilmediyse null.</summary>
    public int? AnlikSkor1 { get; private set; }

    public int? AnlikSkor2 { get; private set; }

    /// <summary>AI Spiker'ın bu maç için yazdığı özet.</summary>
    public string? AiOzet { get; set; }

    /// <summary>Maçın en değerli oyuncusu (MVP); seçilmediyse null. Yalnızca <see cref="MvpBelirle"/> ile değişir.</summary>
    public int? MvpOyuncuId { get; private set; }

    public Oyuncu? MvpOyuncu { get; private set; }

    /// <summary>Maç öncesi AI tahmininin gerekçesi; tahmin yoksa null. Yalnızca <see cref="TahminKaydet"/> ile değişir.</summary>
    public string? AiTahmin { get; private set; }

    /// <summary>AI'ın tahmin ettiği skor (Takım 1 - Takım 2).</summary>
    public int? TahminSkor1 { get; private set; }

    public int? TahminSkor2 { get; private set; }

    public DateTime? TahminTarihi { get; private set; }

    public bool TahminVar => TahminSkor1 is not null && TahminSkor2 is not null;

    /// <summary>Maç oynandıysa ve tahmin varsa: AI kazananı (ya da beraberliği) bildi mi? Aksi halde null.</summary>
    public bool? TahminKazananiBildi =>
        Durum == MacDurumu.Oynandi && TahminVar
            ? Math.Sign(Skor1!.Value - Skor2!.Value) == Math.Sign(TahminSkor1!.Value - TahminSkor2!.Value)
            : null;

    /// <summary>Maç oynandıysa ve tahmin varsa: AI skoru da tam bildi mi?</summary>
    public bool? TahminSkoruBildi =>
        Durum == MacDurumu.Oynandi && TahminVar ? Skor1 == TahminSkor1 && Skor2 == TahminSkor2 : null;

    /// <summary>Kazanan takım; maç oynanmadıysa ya da berabere bittiyse null.</summary>
    public Takim? Kazanan =>
        Durum != MacDurumu.Oynandi ? null
        : Skor1 > Skor2 ? Takim1
        : Skor2 > Skor1 ? Takim2
        : null;

    public bool BerabereMi => Durum == MacDurumu.Oynandi && Skor1 == Skor2;

    /// <summary>Maçın yayın adresi (http:// ya da https://); yayın yoksa null.</summary>
    public string? YayinBaglantisi
    {
        get => _yayinBaglantisi;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                _yayinBaglantisi = null;
                return;
            }

            var adres = value.Trim();
            if (!adres.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                && !adres.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                throw new DogrulamaHatasi("Yayın bağlantısı http:// ya da https:// ile başlamalı.", nameof(YayinBaglantisi));
            if (adres.Length > YayinBaglantisiSiniri)
                throw new DogrulamaHatasi($"Yayın bağlantısı en fazla {YayinBaglantisiSiniri} karakter olabilir.", nameof(YayinBaglantisi));
            _yayinBaglantisi = adres;
        }
    }

    /// <summary>Canlı maçta girilen harita ve gol olayları.</summary>
    public ICollection<MacOlayi> Olaylar { get; set; } = new List<MacOlayi>();

    /// <summary>Olaylardan çıkan skor: kazanılan harita ya da atılan gol sayısı. Olaylar yüklü olmalıdır.</summary>
    public (int Skor1, int Skor2) CanliSkor =>
        (Olaylar.Count(o => o.TakimId == Takim1Id), Olaylar.Count(o => o.TakimId == Takim2Id));

    /// <summary>Planlanmış maçı canlıya alır.</summary>
    public void CanliBaslat()
    {
        if (Durum != MacDurumu.Planlandi)
            throw new DogrulamaHatasi("Yalnızca henüz başlamamış bir maç canlı başlatılabilir.", tur: HataTuru.Cakisma);

        Durum = MacDurumu.Canli;
        Tarih ??= DateTime.Now;
    }

    /// <summary>Yanlışlıkla başlatılan maçı planlanmış haline döndürür; olay girilmişse izin verilmez.</summary>
    public void CanliIptal()
    {
        if (Durum != MacDurumu.Canli)
            throw new DogrulamaHatasi("Yalnızca canlı bir maçın başlatılması iptal edilebilir.");
        if (Olaylar.Count > 0)
            throw new DogrulamaHatasi("Olay girilmiş bir maç iptal edilemez; önce olayları geri alın.");

        AnlikSkoruTemizle();
        Durum = MacDurumu.Planlandi;
    }

    /// <summary>O an oynanan haritanın skorunu yazar; harita bitip eklenince temizlenir.</summary>
    public void AnlikHaritaSkoru(int skor1, int skor2)
    {
        CanliOlmali();
        if (!OyununBransi().HaritaKullanir)
            throw new DogrulamaHatasi("Bu branşta harita skoru girilmez; golleri girin.");
        if (skor1 < 0 || skor2 < 0)
            throw new DogrulamaHatasi("Harita skoru negatif olamaz.");
        SeriSurmeli();

        AnlikSkor1 = skor1;
        AnlikSkor2 = skor2;
    }

    /// <summary>
    /// Biten haritayı ekler. Haritayı yüksek skorlu takım kazanır; seri uzunluğu belliyse
    /// gereken galibiyete ulaşıldıktan sonra yeni harita eklenemez.
    /// </summary>
    public MacOlayi HaritaEkle(string haritaAdi, int skor1, int skor2)
    {
        CanliOlmali();
        var olay = HaritaOlayiEkle(haritaAdi, skor1, skor2);
        AnlikSkoruTemizle();
        return olay;
    }

    /// <summary>
    /// Maçın harita listesini verilenle değiştirir (sonuç ekranı için; maç canlı olmak zorunda değildir).
    /// Kurallar <see cref="HaritaEkle"/> ile aynıdır. Liste zaten aynıysa olaylara dokunulmaz.
    /// Olaylar yüklü olmalıdır.
    /// </summary>
    public void HaritalariYaz(IReadOnlyList<HaritaGirisi> haritalar)
    {
        var mevcut = Olaylar.Where(o => o.Tur == OlayTuru.Harita).OrderBy(o => o.Id).ToList();
        if (mevcut.Select(o => new HaritaGirisi(o.HaritaAdi ?? string.Empty, o.HaritaSkor1 ?? 0, o.HaritaSkor2 ?? 0))
            .SequenceEqual(haritalar))
            return;

        foreach (var olay in mevcut)
            Olaylar.Remove(olay);
        foreach (var harita in haritalar)
            HaritaOlayiEkle(harita.Ad, harita.Skor1, harita.Skor2);
    }

    private MacOlayi HaritaOlayiEkle(string haritaAdi, int skor1, int skor2)
    {
        if (!OyununBransi().HaritaKullanir)
            throw new DogrulamaHatasi("Bu branşta harita girilmez; golleri girin.");

        var ad = Dogrula.BosOlamaz(haritaAdi, "Harita adı", 40);
        if (skor1 < 0 || skor2 < 0)
            throw new DogrulamaHatasi("Harita skoru negatif olamaz.");
        if (skor1 == skor2)
            throw new DogrulamaHatasi("Harita berabere bitemez, bir takım kazanmalı.");

        SeriSurmeli();

        return OlayEkle(new MacOlayi
        {
            MacId = Id,
            Tur = OlayTuru.Harita,
            TakimId = skor1 > skor2 ? Takim1Id : Takim2Id,
            HaritaAdi = ad,
            HaritaSkor1 = skor1,
            HaritaSkor2 = skor2
        });
    }

    /// <summary>
    /// Golü <paramref name="takimId"/> takımına yazar. Atan ve asist yapan biliniyorsa o takımın oyuncusu
    /// olmalıdır (kendi kalesine golde atan boş bırakılır).
    /// </summary>
    public MacOlayi GolEkle(int takimId, Oyuncu? atan, Oyuncu? asist, int? dakika)
    {
        CanliOlmali();
        if (!OyununBransi().GolOlayiKullanir)
            throw new DogrulamaHatasi("Bu branşta gol girilmez; biten haritaları girin.");

        if (takimId != Takim1Id && takimId != Takim2Id)
            throw new DogrulamaHatasi("Gol yazılan takım bu maçta oynamıyor.");
        TakiminOyuncusuOlmali(atan, takimId);
        TakiminOyuncusuOlmali(asist, takimId);
        if (atan is not null && asist is not null && atan.Id == asist.Id)
            throw new DogrulamaHatasi("Asisti yapan, golü atan oyuncu olamaz.");
        if (dakika is < 0 or > DakikaSiniri)
            throw new DogrulamaHatasi($"Dakika 0 ile {DakikaSiniri} arasında olmalı.");

        return OlayEkle(new MacOlayi
        {
            MacId = Id,
            Tur = OlayTuru.Gol,
            TakimId = takimId,
            OyuncuId = atan?.Id,
            AsistOyuncuId = asist?.Id,
            Dakika = dakika
        });
    }

    /// <summary>En son eklenen olayı kaldırır ve döndürür.</summary>
    public MacOlayi SonOlayiGeriAl()
    {
        CanliOlmali();

        // Kaydedilmiş olaylarda kimlik sırası ekleme sırasıdır; henüz kaydedilmemişler (Id 0) en yenilerdir.
        var son = Olaylar.OrderBy(o => o.Id == 0 ? int.MaxValue : o.Id).LastOrDefault()
            ?? throw new DogrulamaHatasi("Geri alınacak olay yok.", tur: HataTuru.Cakisma);
        Olaylar.Remove(son);
        return son;
    }

    /// <summary>
    /// Seri uzunluğu belliyse ve bir takım gereken harita sayısına ulaştıysa true.
    /// Turnuva ve olaylar yüklü olmalıdır.
    /// </summary>
    public bool SeriBitti => Turnuva?.SeriBittiMi(CanliSkor.Skor1, CanliSkor.Skor2) == true;

    private void SeriSurmeli()
    {
        if (SeriBitti)
        {
            throw new DogrulamaHatasi(
                $"Seri bitti: BO{Turnuva.SeriUzunlugu} serisinde bir takım gereken harita sayısına ulaştı.",
                tur: HataTuru.Cakisma);
        }
    }

    private void CanliOlmali()
    {
        if (Durum != MacDurumu.Canli)
            throw new DogrulamaHatasi("Olay girmek için maç canlı olmalı.", tur: HataTuru.Cakisma);
    }

    private Brans OyununBransi() =>
        Turnuva?.Oyun?.Brans
        ?? throw new InvalidOperationException("Olay girmek için maçın turnuvası ve oyunu yüklenmiş olmalı.");

    private void TakiminOyuncusuOlmali(Oyuncu? oyuncu, int takimId)
    {
        if (oyuncu is null)
            return;
        if (oyuncu.TakimId != Takim1Id && oyuncu.TakimId != Takim2Id)
            throw new DogrulamaHatasi($"{oyuncu.Nick} bu maçtaki takımlardan birinde oynamıyor.");
        if (oyuncu.TakimId != takimId)
            throw new DogrulamaHatasi($"{oyuncu.Nick} golün yazıldığı takımda oynamıyor.");
    }

    private MacOlayi OlayEkle(MacOlayi olay)
    {
        Olaylar.Add(olay);
        return olay;
    }

    /// <summary>
    /// Sonucu turnuvanın kurallarına göre doğrulayıp kaydeder. Kural, turnuvanın türüne göre değişir:
    /// eleme maçında beraberlik kabul edilmez.
    /// </summary>
    public void SonucGir(int skor1, int skor2)
    {
        if (Turnuva is null)
            throw new InvalidOperationException("Sonuç girmek için maçın turnuvası yüklenmiş olmalı.");

        Turnuva.SonucuDogrula(skor1, skor2);

        // Skor değişirse eski AI özeti artık yanlış olur.
        if (Durum == MacDurumu.Oynandi && (Skor1 != skor1 || Skor2 != skor2))
            AiOzet = null;

        AnlikSkoruTemizle();
        Skor1 = skor1;
        Skor2 = skor2;
        Durum = MacDurumu.Oynandi;
        Tarih ??= DateTime.Now;
    }

    /// <summary>
    /// Maç öncesi AI tahminini kaydeder. Tahmin de sonuç gibi turnuvanın kuralına uymalıdır
    /// (eleme maçında beraberlik tahmin edilemez); yalnızca başlamamış maç için yapılabilir.
    /// </summary>
    public void TahminKaydet(int skor1, int skor2, string gerekce)
    {
        if (Turnuva is null)
            throw new InvalidOperationException("Tahmin kaydetmek için maçın turnuvası yüklenmiş olmalı.");
        TahminDegistirilebilirOlmali();

        Turnuva.SonucuDogrula(skor1, skor2);
        TahminSkor1 = skor1;
        TahminSkor2 = skor2;
        AiTahmin = string.IsNullOrWhiteSpace(gerekce) ? null : gerekce.Trim();
        TahminTarihi = DateTime.Now;
    }

    /// <summary>Tahmini siler; yalnızca başlamamış maçta yapılabilir.</summary>
    public void TahminiSil()
    {
        TahminDegistirilebilirOlmali();

        TahminSkor1 = null;
        TahminSkor2 = null;
        AiTahmin = null;
        TahminTarihi = null;
    }

    /// <summary>
    /// "Kim bildi" adil kalsın diye AI tahmini maç başladıktan sonra yazılamaz, değiştirilemez ve silinemez.
    /// </summary>
    private void TahminDegistirilebilirOlmali()
    {
        if (Durum != MacDurumu.Planlandi)
            throw new DogrulamaHatasi("AI tahmini yalnızca henüz başlamamış bir maçta yapılabilir, değiştirilebilir ya da silinebilir.");
    }

    /// <summary>
    /// Maçın MVP'sini seçer ya da (null ile) kaldırır. MVP, oynanmış maçta iki takımdan birinin oyuncusu olmalıdır.
    /// </summary>
    public void MvpBelirle(Oyuncu? oyuncu)
    {
        if (oyuncu is null)
        {
            MvpOyuncuId = null;
            MvpOyuncu = null;
            return;
        }

        if (Durum != MacDurumu.Oynandi)
            throw new DogrulamaHatasi("MVP seçmek için önce maçın sonucunu girin.", nameof(MvpOyuncuId));
        if (oyuncu.TakimId != Takim1Id && oyuncu.TakimId != Takim2Id)
            throw new DogrulamaHatasi($"{oyuncu.Nick} bu maçtaki takımlardan birinde oynamıyor.", nameof(MvpOyuncuId));

        MvpOyuncuId = oyuncu.Id;
        MvpOyuncu = oyuncu;
    }

    /// <summary>
    /// Girilmiş sonucu ve ona bağlı AI özetini, MVP'yi ve canlı olayları siler.
    /// Olayların veritabanından da silinmesi için <see cref="Olaylar"/> yüklü olmalıdır.
    /// </summary>
    public void SonucuSil()
    {
        Olaylar.Clear();
        AnlikSkoruTemizle();
        Skor1 = null;
        Skor2 = null;
        Durum = MacDurumu.Planlandi;
        AiOzet = null;
        MvpOyuncuId = null;
        MvpOyuncu = null;
    }

    private void AnlikSkoruTemizle()
    {
        AnlikSkor1 = null;
        AnlikSkor2 = null;
    }

    public override string ToString() =>
        Durum == MacDurumu.Oynandi
            ? $"{Takim1?.Ad} {Skor1} - {Skor2} {Takim2?.Ad}"
            : $"{Takim1?.Ad} - {Takim2?.Ad}";
}
