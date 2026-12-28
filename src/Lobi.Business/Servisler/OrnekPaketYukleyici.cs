using Lobi.DataAccess;
using Lobi.DataAccess.Tohumlama;
using Lobi.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lobi.Business.Servisler;

/// <summary>
/// Bir örnek paketi, çağıranın işlemi (<c>Yazma.Yap</c>) içinde veritabanına yazar. Fikstür, sonuç, istatistik ve
/// kayıt kuralları uygulamanın kendi servislerinden geçer. Aynı adla kayıtlı oyun ve takımlar değiştirilmez, örnek
/// turnuvalar onlarla kurulur; eklenemeyenler <see cref="Notlar"/>'da söylenir.
/// </summary>
internal sealed class OrnekPaketYukleyici(LobiContext db, OrnekPaketVerisi paket)
{
    /// <summary>Halı saha maçının süresi (dakika).</summary>
    private const int SahaMacSuresi = 60;

    // Her paketin kendi üreteci vardır: skorlar öteki paketin yüklü olup olmadığına göre değişmez.
    private readonly Random _rastgele = new(2026);
    private readonly DateTime _simdi = DateTime.Now;
    private readonly Dictionary<int, double> _yetenekler = new();
    private readonly Dictionary<int, int> _gucler = new();

    public List<string> Notlar { get; } = new();

    public int EklenenTurnuva { get; private set; }

    public int EklenenTakim { get; private set; }

    public int EklenenOyuncu { get; private set; }

    public void Yukle()
    {
        foreach (var oyun in paket.Oyunlar)
            OyunuYukle(oyun);
    }

    private void OyunuYukle(OrnekOyun veri)
    {
        var oyun = db.Oyunlar.AsEnumerable().FirstOrDefault(o => AdKarsilastirma.Ayni(o.Ad, veri.Ad));
        if (oyun is null)
        {
            oyun = new Oyun
            {
                Ad = veri.Ad,
                Kisaltma = veri.Kisaltma,
                BransTuru = veri.Brans,
                TakimBasinaOyuncu = veri.TakimBasinaOyuncu,
                Ornek = true
            };
            db.Oyunlar.Add(oyun);
            db.SaveChanges();
        }
        else if (oyun.BransTuru != veri.Brans || OyuncuServisi.KadroSiniri(oyun) < veri.Takimlar.Max(t => t.Kadro.Count))
        {
            Notlar.Add($"{veri.Ad} örneği eklenmedi: bu adda bir oyun zaten var ve branşı ya da takım başına oyuncu sayısı farklı.");
            return;
        }

        var takimlar = TakimlariYukle(oyun, veri);
        foreach (var turnuva in veri.Turnuvalar)
            TurnuvayiYukle(oyun, veri, turnuva, takimlar);
    }

    /// <summary>Paketteki takımları ekler; oyunda aynı adla kayıtlı olanın kendisini kullanır.</summary>
    /// <returns>Paketteki ad → kayıtlı takım; eklenemeyen takım yer almaz.</returns>
    private Dictionary<string, Takim> TakimlariYukle(Oyun oyun, OrnekOyun veri)
    {
        var kayitlilar = db.Takimlar.Include(t => t.Oyuncular).Where(t => t.OyunId == oyun.Id).ToList();
        var sonuc = new Dictionary<string, Takim>();
        var yeniler = new Dictionary<string, Takim>();
        foreach (var ornek in veri.Takimlar)
        {
            var takim = kayitlilar.FirstOrDefault(t => AdKarsilastirma.Ayni(t.Ad, ornek.Ad));
            if (takim is null)
            {
                takim = new Takim { Ad = ornek.Ad, Kisaltma = ornek.Kisaltma, RozetRengi = ornek.Renk, Oyun = oyun, Ornek = true };
                if (kayitlilar.FirstOrDefault(t => t.Kisaltma == takim.Kisaltma) is { } ayniKisaltma)
                {
                    Notlar.Add($"{ornek.Ad} eklenmedi: {oyun.Ad} oyununda {takim.Kisaltma} kısaltmasını {ayniKisaltma.Ad} kullanıyor.");
                    continue;
                }

                foreach (var oyuncu in ornek.Kadro)
                    takim.Oyuncular.Add(new Oyuncu { Nick = oyuncu.Nick, Rol = oyuncu.Rol, Ornek = true });
                db.Takimlar.Add(takim);
                yeniler[ornek.Ad] = takim;
                EklenenTakim++;
                EklenenOyuncu += takim.Oyuncular.Count;
            }

            sonuc[ornek.Ad] = takim;
        }

        db.SaveChanges();
        KariyerleriYukle(veri, sonuc, yeniler);

        foreach (var ornek in veri.Takimlar.Where(t => sonuc.ContainsKey(t.Ad)))
        {
            _gucler[sonuc[ornek.Ad].Id] = ornek.Guc;
            foreach (var oyuncu in sonuc[ornek.Ad].Oyuncular.OrderBy(o => o.Id))
                _yetenekler[oyuncu.Id] = 0.8 + 0.45 * _rastgele.NextDouble();
        }

        var eskiler = sonuc.Keys.Where(ad => !yeniler.ContainsKey(ad)).ToList();
        if (eskiler.Count > 0)
        {
            Notlar.Add($"{oyun.Ad}: {Say(eskiler)} zaten kayıtlıydı. Yenisi eklenmedi, kayıtlı takım ve oyuncular değiştirilmedi.");
        }

        return sonuc;
    }

    private void KariyerleriYukle(OrnekOyun veri, Dictionary<string, Takim> takimlar, Dictionary<string, Takim> yeniler)
    {
        foreach (var kariyer in veri.Kariyerler)
        {
            if (!yeniler.TryGetValue(kariyer.Takim, out var takim))
                continue;

            var oyuncu = takim.Oyuncular.First(o => o.Nick == kariyer.Nick);
            oyuncu.Biyografi = kariyer.Biyografi;
            foreach (var transfer in kariyer.Gecmis)
            {
                oyuncu.TakimaKatilmaTarihi = transfer.Tarih;
                db.TransferKayitlari.Add(new TransferKaydi
                {
                    Oyuncu = oyuncu,
                    EskiTakim = transfer.Eski is null ? null : takimlar.GetValueOrDefault(transfer.Eski),
                    EskiTakimAdi = transfer.Eski,
                    YeniTakim = takimlar.GetValueOrDefault(transfer.Yeni),
                    YeniTakimAdi = transfer.Yeni,
                    Tarih = transfer.Tarih
                });
            }
        }

        db.SaveChanges();
    }

    private void TurnuvayiYukle(Oyun oyun, OrnekOyun veri, OrnekTurnuva ornek, Dictionary<string, Takim> takimlar)
    {
        if (AdKarsilastirma.Iceriyor(db.Turnuvalar.Select(t => t.Ad), ornek.Ad))
        {
            Notlar.Add($"{ornek.Ad} eklenmedi: bu adda bir turnuva zaten var.");
            return;
        }

        var eksikler = ornek.Takimlar.Where(ad => !takimlar.ContainsKey(ad)).ToList();
        if (eksikler.Count > 0)
        {
            Notlar.Add($"{ornek.Ad} eklenmedi: {string.Join(", ", eksikler)} olmadan kurulamıyor.");
            return;
        }

        Turnuva turnuva = ornek.Lig ? new LigTurnuvasi() : new ElemeTurnuvasi();
        turnuva.Ad = ornek.Ad;
        turnuva.Oyun = oyun;
        turnuva.OyunId = oyun.Id;
        turnuva.SeriUzunlugu = ornek.SeriUzunlugu;
        turnuva.OdulHavuzu = ornek.Odul;
        turnuva.BaslangicTarihi = _simdi.Date.AddDays(ornek.BaslangicGunu);
        turnuva.Kontenjan = ornek.Kontenjan;
        turnuva.Ornek = true;
        db.Turnuvalar.Add(turnuva);
        EklenenTurnuva++;

        var katilanlar = ornek.Takimlar.Select(ad => takimlar[ad]).ToList();
        if (ornek.Kontenjan is not null)
        {
            for (int i = 0; i < katilanlar.Count; i++)
                turnuva.Katilimcilar.Add(new TurnuvaTakim { Takim = katilanlar[i], Sira = i + 1 });
            db.SaveChanges();
            KaydiAc(turnuva, ornek.Basvurular);
            return;
        }

        TurnuvaServisi.FiksturuUret(db, turnuva, katilanlar, kuraCek: false);
        TarihleriVer(turnuva, ornek);
        db.SaveChanges();

        for (int tur = 1; tur <= ornek.OynananTur; tur++)
        {
            foreach (var mac in TurunMaclari(turnuva, tur))
            {
                KazananOylariniEkle(mac, mac.Tarih!.Value.AddHours(-2));
                if (oyun.Brans.GolOlayiKullanir)
                    SahaMaciniOyna(mac);
                else
                    EsporMaciniOyna(mac, veri.Haritalar);
                MvpOylariniVeTepkileriEkle(mac);
            }

            TarihleriVer(turnuva, ornek); // elemede yeni tur bu arada oluştu
        }

        // Sıradaki turun oylaması çoktan başlamış görünür.
        foreach (var mac in TurunMaclari(turnuva, ornek.OynananTur + 1))
            KazananOylariniEkle(mac, _simdi);
        db.SaveChanges();
    }

    private static List<Mac> TurunMaclari(Turnuva turnuva, int tur) =>
        turnuva.Maclar.Where(m => m.Tur == tur).OrderBy(m => m.EslesmeNo).ToList();

    private static void TarihleriVer(Turnuva turnuva, OrnekTurnuva ornek)
    {
        foreach (var mac in turnuva.Maclar)
        {
            mac.Tarih = turnuva.BaslangicTarihi
                .AddDays((mac.Tur - 1) * ornek.TurAraligi)
                .AddHours(ornek.IlkSaat + (ornek.SaatSaat ? mac.EslesmeNo - 1 : 0));
        }
    }

    // ---- Kayıt aşaması ----

    private void KaydiAc(Turnuva turnuva, IReadOnlyList<OrnekBasvuru> basvurular)
    {
        ErisimServisi.Ekle(db, new ErisimAnahtari { Tur = ErisimTuru.Kayit, TurnuvaId = turnuva.Id });

        for (int i = 0; i < basvurular.Count; i++)
        {
            var ornek = basvurular[i];
            var takim = db.Takimlar.Where(t => t.OyunId == turnuva.OyunId).AsEnumerable()
                .FirstOrDefault(t => AdKarsilastirma.Ayni(t.Ad, ornek.TakimAdi));
            var basvuru = new Basvuru
            {
                TurnuvaId = turnuva.Id,
                TakimAdi = takim?.Ad ?? ornek.TakimAdi,
                Kisaltma = takim?.Kisaltma ?? ornek.Kisaltma,
                RozetRengi = takim?.RozetRengi ?? ornek.Renk,
                MevcutTakimId = takim?.Id,
                Davetli = takim is not null,
                Tarih = _simdi.AddMinutes(-40 * (basvurular.Count - i)),
                Ornek = true
            };

            if (takim is null)
            {
                try
                {
                    new TakimServisi().EklemeKurallariniDenetle(db, new Takim
                    {
                        Ad = ornek.TakimAdi, Kisaltma = ornek.Kisaltma, RozetRengi = ornek.Renk, OyunId = turnuva.OyunId
                    });
                }
                catch (DogrulamaHatasi hata)
                {
                    Notlar.Add($"{turnuva.Ad} için {ornek.TakimAdi} başvurusu eklenmedi: {hata.Message}");
                    continue;
                }

                foreach (var oyuncu in ornek.Kadro)
                    basvuru.Oyuncular.Add(new BasvuruOyuncusu { Nick = oyuncu.Nick, Rol = oyuncu.Rol, Ornek = true });
            }

            db.Basvurular.Add(basvuru);
            db.SaveChanges();
            ErisimServisi.Ekle(db, new ErisimAnahtari
            {
                Tur = ErisimTuru.TakimDaveti, TurnuvaId = turnuva.Id, TakimId = takim?.Id, BasvuruId = basvuru.Id
            });
        }

        db.SaveChanges();
    }

    // ---- Maçlar ----

    private void EsporMaciniOyna(Mac mac, IReadOnlyList<string> havuz)
    {
        var haritalar = havuz.OrderBy(_ => _rastgele.Next()).ToList(); // OrderBy anahtarı her öğe için bir kez üretir
        var (kadro1, kadro2) = (Kadro(mac.Takim1, mac), Kadro(mac.Takim2, mac));
        var satirlar = kadro1.Concat(kadro2)
            .ToDictionary(o => o.Id, o => new OyuncuMacIstatistigi { MacId = mac.Id, OyuncuId = o.Id });
        double sans1 = Math.Clamp(0.5 + 0.06 * GucFarki(mac), 0.15, 0.85);

        mac.CanliBaslat();
        for (int i = 0; !mac.SeriBitti; i++)
        {
            var (kazanan, kaybeden) = havuz.Count == 0 ? OldurmeSkoru() : RauntSkoru();
            var (skor1, skor2) = _rastgele.NextDouble() < sans1 ? (kazanan, kaybeden) : (kaybeden, kazanan);
            mac.HaritaEkle(havuz.Count == 0 ? $"{i + 1}. oyun" : haritalar[i], skor1, skor2);

            // LoL'de harita skoru zaten öldürme sayısıdır; raunt sayılan oyunlarda raunt başına ortalama 3-4 öldürme olur.
            int oldurme1 = havuz.Count == 0 ? skor1 : skor1 * 4 + skor2 * 3 + _rastgele.Next(-3, 7);
            int oldurme2 = havuz.Count == 0 ? skor2 : skor2 * 4 + skor1 * 3 + _rastgele.Next(-3, 7);
            int enCokOlum = havuz.Count == 0 ? int.MaxValue : skor1 + skor2; // rauntta bir kez ölünür
            OldurmeleriDagit(satirlar, kadro1, kadro2, oldurme1, enCokOlum, asistOrani: havuz.Count == 0 ? 2.1 : 0.4);
            OldurmeleriDagit(satirlar, kadro2, kadro1, oldurme2, enCokOlum, asistOrani: havuz.Count == 0 ? 2.1 : 0.4);
        }

        Bitir(mac, satirlar.Values.ToList());
        IstatistikServisi.Yaz(db, mac.Id,
            satirlar.Values.Select(s => new IstatistikSatiri(s.OyuncuId, s.Deger1, s.Deger2, s.Deger3)).ToList());
    }

    private (int Kazanan, int Kaybeden) RauntSkoru() =>
        _rastgele.Next(10) == 0 ? (16, 14) : (13, _rastgele.Next(3, 12));

    private (int Kazanan, int Kaybeden) OldurmeSkoru()
    {
        int kazanan = _rastgele.Next(16, 31);
        return (kazanan, _rastgele.Next(5, kazanan - 3));
    }

    /// <summary>Bir takımın öldürmelerini ve asistlerini kendi kadrosuna, karşılığı olan ölümleri rakibe paylaştırır.</summary>
    private void OldurmeleriDagit(Dictionary<int, OyuncuMacIstatistigi> satirlar, List<Oyuncu> takim, List<Oyuncu> rakip,
        int oldurme, int enCokOlum, double asistOrani)
    {
        if (takim.Count == 0 || rakip.Count == 0)
            return;

        var olumler = rakip.ToDictionary(o => o.Id, _ => 0);
        for (int i = 0; i < oldurme; i++)
        {
            var olebilenler = rakip.Where(o => olumler[o.Id] < enCokOlum).ToList();
            if (olebilenler.Count == 0)
                break;

            satirlar[Sec(takim, o => _yetenekler[o.Id] * OldurmePayi(o.Rol)).Id].Deger1++;
            var olen = Sec(olebilenler, o => 1 / (0.6 + 0.4 * _yetenekler[o.Id]));
            olumler[olen.Id]++;
            satirlar[olen.Id].Deger2++;
        }

        for (int i = 0; i < (int)(oldurme * asistOrani); i++)
            satirlar[Sec(takim, o => AsistPayi(o.Rol)).Id].Deger3++;
    }

    private static double OldurmePayi(string? rol) => rol switch
    {
        "Nişancı" or "Orta" => 1.4,
        "AWP" or "Giriş" or "Düellocu" => 1.15,
        "Destek" or "Kaptan" => 0.85,
        _ => 1
    };

    private static double AsistPayi(string? rol) => rol is "Destek" or "Orman" ? 1.6 : 1;

    private void SahaMaciniOyna(Mac mac)
    {
        var (kadro1, kadro2) = (Kadro(mac.Takim1, mac), Kadro(mac.Takim2, mac));
        int gol1 = GolSayisi(GucFarki(mac)), gol2 = GolSayisi(-GucFarki(mac));
        if (gol1 == gol2 && mac.Turnuva is ElemeTurnuvasi)
        {
            if (GucFarki(mac) >= 0)
                gol1++;
            else
                gol2++;
        }

        var dakikalar = Enumerable.Range(1, SahaMacSuresi).OrderBy(_ => _rastgele.Next()).Take(gol1 + gol2).Order().ToList();
        var goller = Enumerable.Repeat(true, gol1).Concat(Enumerable.Repeat(false, gol2)).OrderBy(_ => _rastgele.Next()).ToList();

        mac.CanliBaslat();
        for (int i = 0; i < goller.Count; i++)
        {
            var (takim, kadro) = goller[i] ? (mac.Takim1, kadro1) : (mac.Takim2, kadro2);
            var atan = kadro.Count == 0 ? null : Sec(kadro, o => _yetenekler[o.Id] * GolPayi(o.Rol));
            var digerleri = kadro.Where(o => o != atan).ToList();
            var asist = digerleri.Count > 0 && _rastgele.NextDouble() < 0.7 ? Sec(digerleri, o => GolAsistPayi(o.Rol)) : null;
            mac.GolEkle(takim.Id, atan, asist, dakikalar[i]);
            db.SaveChanges(); // olayların sırası kimlik sırasıdır
        }

        Bitir(mac, []);
    }

    /// <summary>Eşit güçte takım başına ortalama 3 gol; fark açıldıkça güçlü olan daha çok atar.</summary>
    private int GolSayisi(int gucFarki)
    {
        double olasilik = Math.Clamp(0.3 + 0.045 * gucFarki, 0.08, 0.6);
        return Enumerable.Range(0, 10).Count(_ => _rastgele.NextDouble() < olasilik);
    }

    private static double GolPayi(string? rol) => rol switch
    {
        "Forvet" => 6,
        "Orta Saha" => 2.5,
        "Kaleci" => 0.05,
        _ => 0.8
    };

    private static double GolAsistPayi(string? rol) => rol switch
    {
        "Orta Saha" => 4,
        "Forvet" => 3,
        "Kaleci" => 0.3,
        _ => 1.2
    };

    /// <summary>Canlı maçı olaylardan çıkan skorla ve uygulamanın önerdiği MVP ile bitirir.</summary>
    private void Bitir(Mac mac, IReadOnlyList<OyuncuMacIstatistigi> satirlar)
    {
        db.SaveChanges();
        var (skor1, skor2) = mac.CanliSkor;
        int? mvp = mac.Turnuva.Oyun.Brans.MvpOner(mac, satirlar);
        MacServisi.SonucuUygula(db, mac.Id, skor1, skor2, mvpDegisiyor: true, mvp);
    }

    /// <summary>
    /// Takımın maç günü kadrosunda olan asıl oyuncuları. Kayıtlı bir takıma sonradan katılan oyuncuya, o takımda
    /// olmadığı günlerden istatistik yazılmaz.
    /// </summary>
    private static List<Oyuncu> Kadro(Takim takim, Mac mac) =>
        takim.Oyuncular
            .Where(o => o.TakimaKatilmaTarihi is null || o.TakimaKatilmaTarihi <= mac.Tarih)
            .OrderBy(o => o.Id)
            .Take(mac.Turnuva.Oyun.TakimBasinaOyuncu)
            .ToList();

    private int GucFarki(Mac mac) => _gucler[mac.Takim1Id] - _gucler[mac.Takim2Id];

    // ---- Taraftar ----

    private void KazananOylariniEkle(Mac mac, DateTime tarih)
    {
        double sans1 = Math.Clamp(0.5 + 0.07 * GucFarki(mac), 0.12, 0.88);
        int adet = _rastgele.Next(14, 38);
        for (int i = 1; i <= adet; i++)
        {
            int takimId = _rastgele.NextDouble() < sans1 ? mac.Takim1Id : mac.Takim2Id;
            db.TaraftarOylari.Add(new TaraftarOyu { MacId = mac.Id, CihazKimligi = Cihaz(i), Tur = OyTuru.Kazanan, TakimId = takimId, Tarih = tarih });
        }
    }

    private void MvpOylariniVeTepkileriEkle(Mac mac)
    {
        var tarih = mac.Tarih!.Value.AddHours(2);
        var adaylar = Kadro(mac.Takim1, mac).Concat(Kadro(mac.Takim2, mac)).ToList();
        int adet = adaylar.Count == 0 ? 0 : _rastgele.Next(10, 26);
        for (int i = 1; i <= adet; i++)
        {
            // Taraftar çoğunlukla resmi MVP'yi seçer, ama her zaman değil.
            int oyuncuId = mac.MvpOyuncuId is int mvp && _rastgele.NextDouble() < 0.4 ? mvp : Sec(adaylar, o => _yetenekler[o.Id]).Id;
            db.TaraftarOylari.Add(new TaraftarOyu { MacId = mac.Id, CihazKimligi = Cihaz(i), Tur = OyTuru.Mvp, OyuncuId = oyuncuId, Tarih = tarih });
        }

        foreach (string emoji in TaraftarServisi.Emojiler)
            db.TepkiSayaclari.Add(new TepkiSayaci { MacId = mac.Id, Emoji = emoji, Adet = _rastgele.Next(3, 45) });
    }

    private static string Cihaz(int sira) => $"ornek-{sira:000}";

    /// <summary>Paylarına göre rastgele bir oyuncu.</summary>
    private Oyuncu Sec(IReadOnlyList<Oyuncu> oyuncular, Func<Oyuncu, double> pay)
    {
        double kalan = _rastgele.NextDouble() * oyuncular.Sum(pay);
        foreach (var oyuncu in oyuncular)
        {
            kalan -= pay(oyuncu);
            if (kalan < 0)
                return oyuncu;
        }

        return oyuncular[^1];
    }

    /// <summary>"KATZ" ya da çoksa "24 takım (T2, Gen.H, ...)".</summary>
    internal static string Say(IReadOnlyList<string> takimlar) =>
        takimlar.Count <= 3
            ? string.Join(", ", takimlar)
            : $"{takimlar.Count} takım ({string.Join(", ", takimlar.Take(3))}...)";
}
