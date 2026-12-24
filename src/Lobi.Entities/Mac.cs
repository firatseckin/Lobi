namespace Lobi.Entities;

/// <summary>Bir turnuvada iki takım arasındaki maç.</summary>
public class Mac : BaseEntity
{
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

        Skor1 = skor1;
        Skor2 = skor2;
        Durum = MacDurumu.Oynandi;
        Tarih ??= DateTime.Now;
    }

    /// <summary>
    /// Maç öncesi AI tahminini kaydeder. Tahmin de sonuç gibi turnuvanın kuralına uymalıdır
    /// (eleme maçında beraberlik tahmin edilemez); oynanmış maç için tahmin yapılamaz.
    /// </summary>
    public void TahminKaydet(int skor1, int skor2, string gerekce)
    {
        if (Turnuva is null)
            throw new InvalidOperationException("Tahmin kaydetmek için maçın turnuvası yüklenmiş olmalı.");
        if (Durum == MacDurumu.Oynandi)
            throw new DogrulamaHatasi("Oynanmış bir maç için tahmin yapılamaz.");

        Turnuva.SonucuDogrula(skor1, skor2);
        TahminSkor1 = skor1;
        TahminSkor2 = skor2;
        AiTahmin = string.IsNullOrWhiteSpace(gerekce) ? null : gerekce.Trim();
        TahminTarihi = DateTime.Now;
    }

    public void TahminiSil()
    {
        TahminSkor1 = null;
        TahminSkor2 = null;
        AiTahmin = null;
        TahminTarihi = null;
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

    /// <summary>Girilmiş sonucu ve ona bağlı AI özetini ve MVP'yi siler.</summary>
    public void SonucuSil()
    {
        Skor1 = null;
        Skor2 = null;
        Durum = MacDurumu.Planlandi;
        AiOzet = null;
        MvpOyuncuId = null;
        MvpOyuncu = null;
    }

    public override string ToString() =>
        Durum == MacDurumu.Oynandi
            ? $"{Takim1?.Ad} {Skor1} - {Skor2} {Takim2?.Ad}"
            : $"{Takim1?.Ad} - {Takim2?.Ad}";
}
