# Lobi 2.0 – Sosyal turnuva platformu: uygulama planı

> **Ajanlar için:** Bu plan görev görev uygulanır (superpowers:executing-plans ya da superpowers:subagent-driven-development). Adımlar `- [ ]` ile işaretlenir.

**Amaç:** Lobi'yi organizatörün masaüstünden yönettiği, takipçi/kaptan/oyuncu/hakemin telefondan bağlantıyla katıldığı branştan bağımsız bir turnuva platformuna dönüştürmek.

**Mimari:** Mevcut katmanlar (Entities → DataAccess → Business → UI) korunur. Yeni `Lobi.Web` katmanı Lobi sürecinin içinde küçük bir ASP.NET Core sunucusu açar, aynı iş katmanını kullanır ve gömülü mobil sayfayı sunar. Telefonlar Cloudflare geçici tüneli (ya da yerel ağ) üzerinden bağlanır, sayfa 2 sn'de bir sürüm numarasıyla yoklar. Masaüstü DevExpress Fluent kabuğa geçer.

**Teknoloji:** C#, .NET 10, WinForms + DevExpress 26.1.7, EF Core 10.0.16 + SQLite, ASP.NET Core (FrameworkReference), QRCoder, xUnit, cloudflared (ilk kullanımda indirilir), saf HTML/CSS/JS.

**Tasarım dokümanı:** `belgeler/tasarim/2026-12-27-lobi-sosyal-tasarim.md` (uygulayıcı ikisini birlikte okur).

## Genel kısıtlar

- Hedef çatılar: `net10.0` (Entities, DataAccess, Business, Web, Testler), `net10.0-windows` (UI). DevExpress `26.1.7`, EF Core `10.0.16`.
- UI derleme çıktısı `Lobi.exe` (`AssemblyName` Lobi, `RootNamespace` Lobi.UI); yönetici izni gerektiren hiçbir şey yok (port localhost'a bağlanır, kurulum kullanıcı başına).
- Uygulamanın alt başlığı **"Turnuva Yönetim Sistemi"**, slogan **"Turnuvan tek ekranda."**
- Gemini anahtarı yalnızca `%APPDATA%\Lobi\ayarlar.json`; repoda, web yanıtlarında ve sayfada asla yok. Gemini çağrıları yalnızca masaüstü sürecinde.
- Takım/oyuncu isimleri kurgusal; gerçek logo yok. Arayüz metinleri Türkçe.
- Kadro sınırı mevcut kural: `Oyun.TakimBasinaOyuncu + OyuncuServisi.YedekSiniri (2)`.
- Erişim anahtarı: 16 rastgele bayt, base64url (22 karakter). Web sunucusu varsayılan portu `5080` (doluysa bir sonraki boş port).
- Takip sayfası yoklama aralığı 2 sn; değişiklik yoksa `204 No Content`.
- Emoji tepki kümesi: 🔥 😮 😂 👏. Yeni MacDurumu: `Canli`.
- E-spor istatistik alanları `Kill`, `Death`, `Asist`; saha sporu `Gol`, `Asist`. Seri uzunlukları BO1/BO3/BO5.
- AI duyuru metni en fazla 600 karakter (bağlantı hariç).
- Mevcut veritabanları veri kaybı olmadan yeni migration'lara geçer; boş veritabanında otomatik örnek veri yerine karşılama ekranı.
- Her görev sonunda: `dotnet build Lobi.slnx -v q` 0 hata, `dotnet test tests/Lobi.Testler` geçer, commit.
- Komutlar PowerShell'de `C:\Users\secki\Desktop\proje espor` içinde çalışır.

## İnceleme odağı

1. **Eski veritabanı yükseltmesi:** `MacTahminleri` şemasındaki dolu bir veritabanı yeni migration'larla açılınca tüm kayıtlar durur, oyunlar `Espor` branşına düşer (test: Görev 3).
2. **Eşzamanlı yazma:** Masaüstü kayıt yaparken telefonlardan art arda oy ve hakem olayı gelirse hiçbiri "database is locked" ile düşmez (test: Görev 6).
3. **Webden gelen tuhaf girdi:** `<script>` içeren takım adı/nick düz metin olarak saklanır ve sayfada metin olarak basılır; sınırı aşan uzunluk Türkçe doğrulama mesajıyla reddedilir (test: Görev 9 ve 11).
4. **Kapanmış durumlar:** Kapanmış oylamaya oy, bitmiş maça hakem olayı, kapanmış kayda başvuru, kullanılmış davete tekrar katılım → açık bir Türkçe hata (4xx), çökme yok (test: Görev 8, 9, 11).
5. **Canlı skorda kural ihlali:** BO3'te 3. haritayı kazanmış takıma 4. harita, maçta olmayan oyuncuya gol, olay yokken geri al, elemede berabere bitir → doğrulama hatası (test: Görev 4 ve 6).

---

### Görev 1: Test projesi ve test veritabanı

**Dosyalar:**
- Oluştur: `tests/Lobi.Testler/Lobi.Testler.csproj`, `tests/Lobi.Testler/TestVeritabani.cs`, `tests/Lobi.Testler/RegresyonTestleri.cs`
- Değiştir: `src/Lobi.DataAccess/VeritabaniYolu.cs`, `Lobi.slnx`

**Arayüzler:**
- Üretir: `VeritabaniYolu.Gecici(string yol) : IDisposable` (bu süre boyunca `Varsayilan` verilen yolu döndürür); `TestVeritabani : IDisposable` (geçici klasörde yeni db, `Database.Migrate()`, `Yol` özelliği, `Context()` yardımcı), `TestVeritabani.OrnekKur()` (2 oyun, 8 takım × 5 oyuncu, deterministik).

- [ ] **Adım 1:** xUnit test projesi (`net10.0`, Business ve DataAccess referansı, `[assembly: CollectionBehavior(DisableTestParallelization = true)]`), `Lobi.slnx`'e `/tests/` klasörüyle eklenir.
- [ ] **Adım 2: Başarısız testleri yaz** (`RegresyonTestleri`):
  - `Lig_4Takim_6MacUretir`: 4 takımlı tek devreli lig `Olustur` → 6 maç, 3 hafta.
  - `Eleme_BerabereSonucReddedilir`: eleme maçına `SonucGir(1,1)` → `DogrulamaHatasi`.
  - `Eleme_TurBitinceSonrakiTurOlusur`: 4 takımlı elemede iki yarı final girilince final maçı oluşur, finalden sonra `SonucOzeti.Sampiyon` dolu.
  - `LobiEndeksi_Simetrik`: iki takımın kazanma olasılıkları toplamı 1 (±0.0001).
  - `KadroSiniri_Asilamaz`: 5 kişilik oyunda 8. oyuncu eklenince `DogrulamaHatasi`.
- [ ] **Adım 3:** `dotnet test tests/Lobi.Testler` → `VeritabaniYolu.Gecici` yok diye derleme hatası.
- [ ] **Adım 4:** `VeritabaniYolu.Gecici` ve `TestVeritabani`'yı yaz (`AsyncLocal` değil, düz statik geçersiz kılma; testler sıralı çalışır).
- [ ] **Adım 5:** `dotnet test tests/Lobi.Testler` → 5 test geçer.
- [ ] **Adım 6: Commit** — `git add tests Lobi.slnx src/Lobi.DataAccess/VeritabaniYolu.cs; git commit -m "Test projesi ve regresyon testleri"`

### Görev 2: Tasarım dili ve mockuplar (onay kapısı)

**Çıktı:** claude.ai'de bir **Design System** artifact'ı ("Lobi") ve bir **Design** tuvali ("Lobi 2.0 ekranları").

- [ ] **Adım 1:** Design System: renkler (mor ana renk, altın şampiyonluk, kırmızı CANLI, koyu ve açık tema), yazı ölçeği (masaüstü Segoe UI Variable, telefon gömülü ücretsiz font), boşluk/yarıçap, bileşenler: rozet, takım kartı, maç kartı (planlandı/canlı/bitti), CANLI etiketi, oy çubuğu, düğmeler, boş durum.
- [ ] **Adım 2:** Design tuvali: telefon (takip ana sayfası, maç sayfası 3 hâli, kayıt formu, takım davet, hakem paneli) ve masaüstü (Fluent kabuk + ana sayfa, canlı panel, başvurular, karşılama ekranı, takım kartları, krallıklar).
- [ ] **Adım 3:** Fırat'a gönder; yorumlara göre düzelt. **Görev 13–19 bu onay olmadan kodlanmaz.** Görev 3–12 onay beklenirken yapılır.

### Görev 3: Branşlar

**Dosyalar:**
- Oluştur: `src/Lobi.Entities/Branslar/Brans.cs`, `EsporBransi.cs`, `SahaSporuBransi.cs`, `src/Lobi.Entities/Branslar/IstatistikAlani.cs`
- Değiştir: `src/Lobi.Entities/Oyun.cs`, `src/Lobi.DataAccess/Yapilandirmalar/OyunVeTakimYapilandirmalari.cs`, migration `Branslar`
- Test: `tests/Lobi.Testler/BransTestleri.cs`

**Arayüzler:**
- Üretir: `enum BransTuru { Espor = 0, SahaSporu = 1 }`; `Oyun.BransTuru` (varsayılan `Espor`), `Oyun.Brans => Brans.Getir(BransTuru)`;
  `abstract class Brans { string Ad; string SkorBirimi; bool HaritaKullanir; bool GolOlayiKullanir; IReadOnlyList<IstatistikAlani> IstatistikAlanlari; static Brans Getir(BransTuru); }`;
  `record IstatistikAlani(string Kod, string Ad, bool YuksekIyi)`. Strateji deseni: Oyun somut kalır, davranış Brans alt sınıfından gelir.

- [ ] **Adım 1: Testleri yaz:** `Espor_AlanlariKillDeathAsist` (kodlar `K`,`D`,`A`; `D` için `YuksekIyi=false`), `SahaSporu_AlanlariGolAsist` (`G`,`A`), `Espor_HaritaKullanir_SahaGolKullanir`, `EskiVeritabani_YukseltilinceVeriKorunur` (TestVeritabani'yı `Migrate("MacTahminleri")` ile kur, 1 oyun + 2 takım + 1 oynanmış maç ekle, `Migrate()` → kayıtlar aynı, `Oyun.BransTuru == Espor`).
- [ ] **Adım 2:** `dotnet test` → derleme hatası.
- [ ] **Adım 3:** Sınıfları ve `Oyun.BransTuru`'yu yaz; `dotnet tool run dotnet-ef migrations add Branslar --project src/Lobi.DataAccess --startup-project src/Lobi.DataAccess --output-dir Migrations` (sütun varsayılanı 0).
- [ ] **Adım 4:** `dotnet test` → geçer.
- [ ] **Adım 5: Commit** — `"Branş kavramı: e-spor ve saha sporu"`

### Görev 4: Canlı maç modeli

**Dosyalar:**
- Oluştur: `src/Lobi.Entities/MacOlayi.cs`, `src/Lobi.Entities/OyuncuMacIstatistigi.cs`
- Değiştir: `src/Lobi.Entities/Mac.cs`, `src/Lobi.Entities/Temel/Durumlar.cs`, `src/Lobi.Entities/Turnuvalar/Turnuva.cs`, yapılandırmalar, migration `CanliMac`
- Test: `tests/Lobi.Testler/CanliMacModelTestleri.cs`

**Arayüzler:**
- Tüketir: `Oyun.Brans` (Görev 3).
- Üretir: `MacDurumu.Canli`; `Turnuva.SeriUzunlugu : int?` (yalnızca 1/3/5 ya da null); `Mac.YayinBaglantisi : string?` (en fazla 300, `http(s)://` ile başlamalı);
  `enum OlayTuru { Harita, Gol }`; `MacOlayi { Id, MacId, Tur, TakimId, OyuncuId?, AsistOyuncuId?, Dakika?, HaritaAdi?, HaritaSkor1?, HaritaSkor2?, Zaman }`;
  `Mac.Olaylar`, `Mac.CanliBaslat()`, `Mac.HaritaEkle(string haritaAdi, int skor1, int skor2) : MacOlayi`, `Mac.GolEkle(int takimId, Oyuncu? atan, Oyuncu? asist, int? dakika) : MacOlayi`, `Mac.SonOlayiGeriAl() : MacOlayi`, `Mac.CanliSkor : (int Skor1, int Skor2)` (harita: kazanılan harita sayısı; gol: gol sayısı);
  `OyuncuMacIstatistigi { MacId, OyuncuId, Deger1, Deger2, Deger3 }` (anahtar: MacId+OyuncuId; değerler 0–999).

- [ ] **Adım 1: Testleri yaz:**
  - `CanliBaslat_YalnizcaPlanlanmisMacta` (oynanmış maçta → `DogrulamaHatasi`).
  - `Harita_BO3_IkiKazananSeriyiBitirir`: 13-9, 9-13, 13-7 → `CanliSkor == (2,1)`; ardından 4. harita → `DogrulamaHatasi("Seri bitti…")`.
  - `Harita_SahaSporundaReddedilir`, `Gol_EsporundaReddedilir`.
  - `Gol_MacDisiOyuncuReddedilir`; `Gol_AsistAtanlaAyniOlamaz`.
  - `GeriAl_OlayYokkenHata`; `GeriAl_SonOlayiSiler` (skor geri iner).
  - `Olay_CanliOlmayanMactaReddedilir`.
  - `SonucuSil_OlaylariDaTemizler`.
- [ ] **Adım 2:** `dotnet test` → başarısız.
- [ ] **Adım 3:** Modeli yaz; kural: harita skoru negatif olamaz ve berabere olamaz; `SeriUzunlugu` null ise harita sayısı sınırsız (organizatör bitirir). Migration `CanliMac`.
- [ ] **Adım 4:** `dotnet test` → geçer.
- [ ] **Adım 5: Commit** — `"Canlı maç modeli: harita ve gol olayları, seri uzunluğu"`

### Görev 5: Sosyal veri modeli

**Dosyalar:**
- Oluştur: `src/Lobi.Entities/Sosyal/ErisimAnahtari.cs`, `TaraftarOyu.cs`, `TepkiSayaci.cs`, `Basvuru.cs`, `BasvuruOyuncusu.cs`
- Değiştir: `LobiContext.cs`, yeni `Yapilandirmalar/SosyalYapilandirmalar.cs`, migration `SosyalKatman`
- Test: `tests/Lobi.Testler/SosyalModelTestleri.cs`

**Arayüzler:**
- Üretir: `enum ErisimTuru { Takip, Kayit, TakimDaveti, Hakem }`; `ErisimAnahtari { Id, Anahtar (benzersiz), Tur, TurnuvaId?, TakimId?, MacId?, BasvuruId?, Aktif, OlusturmaTarihi }`;
  `enum OyTuru { Kazanan, Mvp }`; `TaraftarOyu { Id, MacId, CihazKimligi (en fazla 64), Tur, TakimId?, OyuncuId?, Tarih }` (benzersiz: MacId+CihazKimligi+Tur);
  `TepkiSayaci { MacId, Emoji, Adet }` (anahtar MacId+Emoji); `enum BasvuruDurumu { Bekliyor, Onaylandi, Reddedildi }`;
  `Basvuru { Id, TurnuvaId, MevcutTakimId?, TakimAdi, Kisaltma, RozetRengi, Durum, Tarih, Oyuncular }`, `BasvuruOyuncusu { Id, BasvuruId, Nick, Rol? }` (alan doğrulamaları Takim/Oyuncu ile aynı sınırlar).

- [ ] **Adım 1: Testleri yaz:** `AyniCihazAyniOyTuru_IkinciKayitReddedilir` (DB benzersizlik ihlali), `Basvuru_AdSiniriTakimlaAyni` (81 karakter → `DogrulamaHatasi`), `Basvuru_ScriptMetniDuzSaklanir` (`<script>x</script>` olduğu gibi okunur), `ErisimAnahtari_Benzersiz`.
- [ ] **Adım 2–4:** başarısız → yaz (+ migration `SosyalKatman`) → geçer.
- [ ] **Adım 5: Commit** — `"Sosyal veri modeli: erişim anahtarları, oylar, başvurular"`

### Görev 6: Değişiklik yayını ve canlı maç servisi

**Dosyalar:**
- Oluştur: `src/Lobi.Business/DegisiklikYayini.cs`, `src/Lobi.Business/Servisler/CanliMacServisi.cs`
- Değiştir: `src/Lobi.DataAccess/LobiContext.cs` (SQLite bağlantısında `Default Timeout=10`, açılışta `PRAGMA journal_mode=WAL`), `CrudServisi.cs`, `MacServisi.cs`, `TurnuvaServisi.cs` (her yazmadan sonra `DegisiklikYayini.Bildir`)
- Test: `tests/Lobi.Testler/CanliMacServisiTestleri.cs`

**Arayüzler:**
- Üretir: `enum DegisiklikTuru { Genel, Basvuru, OyuncuKatildi, MacOlayi, Sonuc, Oy }`; `record Degisiklik(long Surum, DegisiklikTuru Tur, int? Id, bool Webden)`;
  `static class DegisiklikYayini { long Surum; event Action<Degisiklik>? Degisti; void Bildir(DegisiklikTuru tur = DegisiklikTuru.Genel, int? id = null); IDisposable WebdenKapsami(); }` (Interlocked artış; Lobi.Web her isteği `WebdenKapsami()` içinde çalıştırır, `Bildir` bu kapsamda `Webden = true` yazar — `AsyncLocal<bool>`);
  `record CanliDurum(int MacId, MacDurumu Durum, int Skor1, int Skor2, IReadOnlyList<MacOlayi> Olaylar)`;
  `CanliMacServisi { CanliBaslat(int macId); MacOlayi HaritaEkle(int macId, string haritaAdi, int skor1, int skor2); MacOlayi GolEkle(int macId, int takimId, int? oyuncuId, int? asistOyuncuId, int? dakika); void SonOlayiGeriAl(int macId); SonucOzeti Bitir(int macId, int? mvpOyuncuId); CanliDurum Durum(int macId); }`.
  `Bitir` olay varsa skoru `CanliSkor`'dan alır, yoksa hata verir; sonucu mevcut `MacServisi.SonucGir(macId, s1, s2, mvp)` ile kaydeder (eleme kuralı, sonraki tur, şampiyon aynen çalışır).

- [ ] **Adım 1: Testleri yaz:** `Bitir_ElemedeBerabereReddedilir`, `Bitir_SonrakiTuruOlusturur`, `HerYazma_SurumuArtirir` (Kaydet, SonucGir, GolEkle sonrası `Surum` büyür), `EsZamanliYazma_KilitHatasiYok` (20 görev paralel `GolEkle`/oy benzeri yazma + bir `TakimServisi.Kaydet` → istisna yok, 20 olay kayıtlı).
- [ ] **Adım 2–4:** başarısız → yaz → geçer.
- [ ] **Adım 5: Commit** — `"Canlı maç servisi ve değişiklik yayını"`

### Görev 7: İstatistik ve krallıklar

**Dosyalar:**
- Oluştur: `src/Lobi.Business/Servisler/IstatistikServisi.cs`
- Değiştir: `src/Lobi.Entities/Branslar/Brans.cs` (+ alt sınıflar), `src/Lobi.Business/Servisler/ProfilServisi.cs`
- Test: `tests/Lobi.Testler/IstatistikTestleri.cs`

**Arayüzler:**
- Tüketir: `MacOlayi`, `OyuncuMacIstatistigi` (Görev 4), `Brans` (Görev 3).
- Üretir: `record IstatistikSatiri(int OyuncuId, int Deger1, int Deger2, int Deger3)`; `record KrallikSatiri(int Sira, int OyuncuId, string Nick, string TakimAdi, decimal Deger, int MacSayisi)`;
  `IstatistikServisi { void IstatistikGir(int macId, IReadOnlyList<IstatistikSatiri> satirlar); List<KrallikSatiri> Krallik(int oyunId, string alanKodu, int? turnuvaId = null, int ilk = 10); OyuncuIstatistikOzeti OyuncuOzeti(int oyuncuId); int? MvpOnerisi(int macId); }`;
  `record OyuncuIstatistikOzeti(int MacSayisi, IReadOnlyDictionary<string, decimal> Toplamlar, IReadOnlyDictionary<string, decimal> MacBasina)`;
  `Brans.Toplamlar(IReadOnlyList<Mac> maclar, IReadOnlyList<OyuncuMacIstatistigi> satirlar) : Dictionary<int, Dictionary<string, decimal>>` (oyuncuId → alan kodu → değer): e-spor değerleri `OyuncuMacIstatistigi`'nden, saha sporu `Gol` ve `Asist` değerleri gol olaylarından hesaplanır; ek alan kodu `KD` (kill/death, death 0 ise kill) yalnızca e-spor;
  `Brans.MvpOner(Mac mac, IReadOnlyList<OyuncuMacIstatistigi> satirlar) : int?`: kazanan takımda e-spor en yüksek (K+A)/max(D,1), saha sporu en yüksek G*2+A; berabere ya da veri yoksa null.
  `OyuncuProfili`'ne `IstatistikOzeti` alanı eklenir.

- [ ] **Adım 1: Testleri yaz:** `IstatistikGir_YalnizcaEsporOynanmisMac`, `IstatistikGir_MacDisiOyuncuReddedilir`, `GolKralligi_OlaylardanHesaplanir` (3 maçta 2+1+0 gol → 3, sıra 1), `KillKralligi_VerisizMaclariSaymaz`, `MvpOnerisi_KazananTakimdanEnIyi`, `MvpOnerisi_VeriYoksaNull`.
- [ ] **Adım 2–4:** başarısız → yaz → geçer.
- [ ] **Adım 5: Commit** — `"Oyuncu istatistikleri, krallıklar ve MVP önerisi"`

### Görev 8: Taraftar servisi

**Dosyalar:** Oluştur `src/Lobi.Business/Servisler/TaraftarServisi.cs`; Test `tests/Lobi.Testler/TaraftarTestleri.cs`

**Arayüzler:**
- Üretir: `record TaraftarTahmini(int Oy1, int Oy2) { int Toplam; int? Yuzde1; }`; `record TaraftarMvp(int OyuncuId, string Nick, int Oy, int Toplam)`; `record KimBildi(bool? Endeks, bool? Ai, bool? Taraftar)`;
  `TaraftarServisi { void KazananOyu(int macId, string cihaz, int takimId); void MvpOyu(int macId, string cihaz, int oyuncuId); void Tepki(int macId, string emoji); TaraftarTahmini Tahmin(int macId); TaraftarMvp? Mvp(int macId); IReadOnlyDictionary<string,int> Tepkiler(int macId); KimBildi KimBildi(int macId); }`.
  Kurallar: kazanan oyu yalnızca `Planlandi` maçta, cihaz oyunu değiştirebilir (son oy geçerli); MVP oyu yalnızca `Oynandi` maçta ve iki takımın oyuncusuna; emoji yalnızca 🔥 😮 😂 👏; cihaz kimliği boş olamaz, en fazla 64 karakter.

- [ ] **Adım 1: Testleri yaz:** `KazananOyu_CanliMactaReddedilir`, `KazananOyu_AyniCihazDegistirir` (önce takım1 sonra takım2 → Oy1=0, Oy2=1), `MvpOyu_OynanmamisMactaReddedilir`, `Tepki_ListeDisiEmojiReddedilir`, `KimBildi_UcKaynagiKarsilastirir` (endeks favorisi kaybetti, AI bildi, taraftar çoğunluğu bildi → (false,true,true)).
- [ ] **Adım 2–4:** başarısız → yaz → geçer.
- [ ] **Adım 5: Commit** — `"Taraftar tahmini, taraftarın MVP'si ve tepkiler"`

### Görev 9: Erişim anahtarları, kayıt ve davet

**Dosyalar:**
- Oluştur: `src/Lobi.Business/Servisler/ErisimServisi.cs`, `src/Lobi.Business/Servisler/KayitServisi.cs`
- Değiştir: `src/Lobi.Business/Servisler/TurnuvaServisi.cs` (fikstür üretimini `FiksturuUret(LobiContext db, Turnuva t, IReadOnlyList<Takim> takimlar, bool kuraCek)` olarak ayır; `KayitliOlustur(TurnuvaIstegi istek) : Turnuva` takımsız, `Durum = Hazirlaniyor`; `TurnuvaIstegi`'ne `int? SeriUzunlugu` eklenir)
- Test: `tests/Lobi.Testler/KayitTestleri.cs`

**Arayüzler:**
- Üretir: `ErisimServisi { string TakipAnahtari(); string TakipAnahtariniYenile(); string HakemAnahtari(int macId); ErisimAnahtari? Coz(string anahtar, ErisimTuru beklenen); void Iptal(string anahtar); }`;
  `record BasvuruIstegi(string TakimAdi, string Kisaltma, string RozetRengi)`; `record BasvuruSonucu(int BasvuruId, string TakimDavetAnahtari)`;
  `KayitServisi { string KayitlariAc(int turnuvaId); BasvuruSonucu BasvuruOlustur(string kayitAnahtari, BasvuruIstegi istek); void OyuncuKatil(string takimDavetAnahtari, string nick, string? rol); void Onayla(int basvuruId); void Reddet(int basvuruId); string TakimDavetEt(int turnuvaId, int takimId); void DaveteKatil(string davetAnahtari); void KayitlariKapatVeFiksturuOlustur(int turnuvaId, bool kuraCek); List<Basvuru> Basvurular(int turnuvaId); }`.
  Kurallar: tasarım dokümanı §5 ve §11 (kontenjan, aynı oyunda aynı ad: başvuruda uyarı-hata, onayda kesin; kadroda aynı nick yok; kadro sınırı; onaydan sonra kadroyu yalnızca organizatör değiştirir; reddedilen/onaylanan başvurunun davet anahtarı pasifleşir).

- [ ] **Adım 1: Testleri yaz:**
  - `KayitliTurnuva_FiksturuOlmadanOlusur`; `KayitKapaliyken_BasvuruReddedilir`.
  - `Basvuru_OyuncularDavetleKatilir_KadroDolunca_Reddedilir`.
  - `Basvuru_AyniNickReddedilir`.
  - `Onay_TakimVeOyunculariOlusturur_TurnuvayaEkler` (ve `Takimlar` listesinde ancak onaydan sonra görünür).
  - `Onay_KontenjanAsilamaz` (4 takımlı elemede 5. onay → hata).
  - `Onay_AyniAdliTakimVarsaReddedilir`.
  - `Davet_KullanilmisAnahtarTekrarKullanilamaz`.
  - `KayitKapat_FiksturUretir` (4 onaylı takım, eleme → 2 maç, `Durum = DevamEdiyor`).
  - `Coz_YanlisTurdeAnahtarNullDoner` (takip anahtarı hakem olarak çözülemez).
- [ ] **Adım 2–4:** başarısız → yaz → geçer (mevcut `Olustur` testleri de geçmeye devam eder).
- [ ] **Adım 5: Commit** — `"Bağlantıyla kayıt, takım daveti ve başvuru onayı"`

### Görev 10: AI duyuru servisi

**Dosyalar:** Oluştur `src/Lobi.Business/Servisler/AiDuyuruServisi.cs`; Değiştir `src/Lobi.Business/Servisler/AiSpikerServisi.cs`; Test `tests/Lobi.Testler/AiDuyuruTestleri.cs`

**Arayüzler:**
- Tüketir: `IYapayZekaServisi.MetinUretAsync(string sistemTalimati, string istem, CancellationToken)` (mevcut).
- Üretir: `enum DuyuruTuru { KayitAcildi, MacGunu, Sonuc }`; `AiDuyuruServisi(IYapayZekaServisi ai) { string IstemOlustur(DuyuruTuru tur, int turnuvaId, DateTime? gun); Task<string> YazAsync(DuyuruTuru tur, int turnuvaId, DateTime? gun, string? baglanti, CancellationToken iptal = default); static string Temizle(string hamMetin, string? baglanti); static string WhatsAppBaglantisi(string metin); }`.
  `Temizle`: markdown işaretlerini (`**`, `#`, kod çitleri) siler, 600 karakterde cümle sonunda keser, bağlantıyı yeni satırda sona ekler. `WhatsAppBaglantisi` = `"https://wa.me/?text=" + Uri.EscapeDataString(metin)`.

- Değiştirir: `AiSpikerServisi.IstemOlustur(int macId)` istemine olay akışı eklenir ("34' Gol – Ahmet (asist: Mehmet)", "Harita 2 – Inferno 11-13").

- [ ] **Adım 1: Testleri yaz:** `Spiker_IstemOlayAkisiniIcerir`, `Istem_KayitAcildi_TurnuvaAdiVeKontenjaniIcerir`, `Istem_MacGunu_OgunkuMaclariIcerir`, `Istem_Sonuc_SampiyonuIcerir`, `Temizle_MarkdownSiler`, `Temizle_600DeCumleSonundaKeser`, `Temizle_BaglantiyiSonaEkler`, `WhatsApp_TurkceKarakterKodlanir`, `YazAsync_SahteServisle` (sahte `IYapayZekaServisi` döndürdüğü metin temizlenmiş gelir).
- [ ] **Adım 2–4:** başarısız → yaz → geçer.
- [ ] **Adım 5: Commit** — `"AI ile duyuru metni, spikere maç akışı"`

### Görev 11: Lobi.Web sunucusu

**Dosyalar:**
- Oluştur: `src/Lobi.Web/Lobi.Web.csproj` (`net10.0`, `<FrameworkReference Include="Microsoft.AspNetCore.App" />`, Business referansı, `wwwroot/**` gömülü kaynak), `src/Lobi.Web/LobiSunucusu.cs`, `src/Lobi.Web/Uclar/TakipUclari.cs`, `KayitUclari.cs`, `HakemUclari.cs`, `src/Lobi.Web/HizSiniri.cs`, `src/Lobi.Web/Modeller/*.cs` (JSON kayıtları)
- Değiştir: `Lobi.slnx`
- Test: `tests/Lobi.Testler/WebTestleri.cs`

**Arayüzler:**
- Tüketir: Görev 6–9 servisleri, `ErisimServisi.Coz`.
- Üretir: `LobiSunucusu { Task BaslatAsync(int tercihPort = 5080, bool yerelAg = false); Task DurdurAsync(); int Port; string YerelAdres; string? AgAdresi; bool Calisiyor; }`.
  Uçlar (hepsi `?k=<anahtar>`; JSON; hata `{ "hata": "<Türkçe mesaj>" }` + 400/403/404/409/429):
  `GET /api/surum` → `{ surum }`; `GET /api/ozet?v=` (takip; `v` güncelse 204) → turnuvalar + canlı/sıradaki maçlar;
  `GET /api/turnuva/{id}` (fikstür, puan tablosu/eleme ağacı, krallıklar); `GET /api/mac/{id}` (takımlar, kadrolar, favori yüzdesi + oran, AI tahmini, taraftar, olaylar, tepkiler, MVP'ler, yayın bağlantısı);
  `POST /api/mac/{id}/oy {takimId}`, `/mvp-oy {oyuncuId}`, `/tepki {emoji}` (başlık `X-Cihaz` zorunlu);
  `GET /api/kayit` (kayıt anahtarı: turnuva bilgisi), `POST /api/kayit {takimAdi, kisaltma, rozetRengi}`, `GET/POST /api/takim-davet` (kadro, `{nick, rol}`), `POST /api/davet/katil`;
  `GET /api/hakem` (maç), `POST /api/hakem/baslat|harita|gol|geri-al`.
  Sayfa: `GET /` → gömülü `index.html` (istemci tarafı yönlendirme `#/turnuva/1`, `#/mac/5`, `#/kayit`, `#/takim`, `#/hakem`).
  Hız sınırı: aynı `X-Cihaz` (yoksa IP) için POST'larda saniyede 5, aşılırsa 429. Oran = `round(1 / olasılık, 2)`, olasılık en az 0.01.
  Sunucu yalnızca `127.0.0.1`'e bağlanır; `yerelAg = true` ise `0.0.0.0`.

- [ ] **Adım 1: Testleri yaz** (gerçek sunucu rastgele portta, `HttpClient`):
  - `AnahtarsizIstek403`; `HakemAnahtariylaTakipOkunamaz403`.
  - `Ozet_SurumAyniyken204`.
  - `Oy_AkisiCalisir` (POST oy → GET mac'te Oy1=1).
  - `Oy_KapanmisOylamada409TurkceMesaj`.
  - `Kayit_ScriptAdiDuzMetinDoner` (JSON'da kaçışlı aynı metin).
  - `Kayit_UzunAd400TurkceMesaj`.
  - `Hakem_BitmisMacta409`.
  - `HizSiniri_6IstekteBiri429`.
  - `Yanit_GeminiAnahtariIcermez` (ayarlar dosyasındaki sahte anahtar hiçbir yanıtta geçmez).
- [ ] **Adım 2–4:** başarısız → yaz → geçer.
- [ ] **Adım 5: Commit** — `"Lobi.Web: gömülü sunucu ve API"`

### Görev 12: Tünel ve QR

**Dosyalar:** Oluştur `src/Lobi.Web/TunelYoneticisi.cs`; UI'da `src/Lobi.UI/Yardimcilar/QrUretici.cs` (QRCoder paketi Lobi.UI'ye); Test `tests/Lobi.Testler/TunelTestleri.cs`

**Arayüzler:**
- Üretir: `record TunelSonucu(bool Basarili, string? Adres, string? Hata)`; `TunelYoneticisi(string araclarKlasoru) { Task<TunelSonucu> BaslatAsync(int port, IProgress<string>? ilerleme, CancellationToken iptal); void Durdur(); string? Adres; event Action<string?>? AdresDegisti; static string? AdresiBul(string satir); }`.
  cloudflared yoksa `https://github.com/cloudflare/cloudflared/releases/latest/download/cloudflared-windows-amd64.exe` adresinden `%LOCALAPPDATA%\Lobi\araclar\cloudflared.exe`'ye indirir; `tunnel --url http://localhost:{port} --no-autoupdate` başlatır; çıktıda `https://[a-z0-9-]+\.trycloudflare\.com` arar; 30 sn'de bulamazsa süreci kapatır, `Basarili=false`. Uygulama kapanırken süreç kapatılır.
  `QrUretici.Uret(string metin, int pikselBoyutu) : Bitmap`.

- [ ] **Adım 1: Testleri yaz:** `AdresiBul_CloudflaredSatirindanAdresAlir`, `AdresiBul_IlgisizSatirdaNull`, `Baslat_ExeCalismazsaHataDonerAsilmaz` (bozuk exe yolu → `Basarili=false`, 35 sn içinde döner).
- [ ] **Adım 2–4:** başarısız → yaz → geçer.
- [ ] **Adım 5: Commit** — `"Cloudflare tüneli ve QR"`

### Görev 13: Mobil takip sayfası

**Dosyalar:** Oluştur `src/Lobi.Web/wwwroot/index.html`, `stil.css`, `uygulama.js`, `yazi/*.woff2` (+ lisans dosyası), `ikonlar/*.svg`

**Arayüzler:** Tüketir Görev 11 uçları. Görev 2 mockuplarına birebir uyar.

- [ ] **Adım 1:** Görünümler: takip ana sayfası, turnuva (fikstür / tablo veya ağaç / krallıklar sekmeleri), maç (önce / canlı / sonra), kayıt formu, takım daveti, hakem paneli; "Takımını takip et" (`localStorage`), cihaz kimliği (`localStorage`, yoksa `crypto.randomUUID()`), 2 sn yoklama (`v` ile; 204'te dokunma), WhatsApp paylaş düğmeleri.
- [ ] **Adım 2:** Kullanıcı verisi yalnızca `textContent` ile basılır (`innerHTML`'e veri yok).
- [ ] **Adım 3: Doğrula:** Lobi'yi çalıştır, tüneli aç, tünel adresini yerleşik tarayıcıda 390×844'te aç; her görünümün ekran görüntüsünü al; `<script>` adlı test başvurusu metin olarak görünür; ağ kesilince sayfa "Bağlantı bekleniyor" gösterir, geri gelince kendini toparlar.
- [ ] **Adım 4: Commit** — `"Mobil takip, kayıt ve hakem sayfası"`

### Görev 14: Fluent kabuk ve isim

**Dosyalar:** Değiştir `src/Lobi.UI/AnaForm.cs`, `AnaForm.Designer.cs`, `Program.cs`, `kurulum/Lobi.iss`, `kurulum/bilgi.txt`, `kurulum/gorseller/*.bmp` (yeniden üret), `README.md`

- [ ] **Adım 1:** `AnaForm` → `FluentDesignForm` + `AccordionControl` (gruplar: Genel / Kayıtlar / Turnuva / Sosyal / Yapay Zekâ / Raporlar); mevcut ekranlar aynı `EkranAc<T>()` ile açılır. Sekmeli belgeler için önce `XtraTabbedMdiManager`'ın Fluent formla çalıştığını doğrula; çalışmazsa `DocumentManager` + `TabbedView`.
- [ ] **Adım 2:** Alt başlık "Turnuva Yönetim Sistemi": açılış ekranı, pencere başlığı, kurulum (`AppName`), bilgi.txt, sihirbaz görselleri, README başlığı. Tasarım dilinin renkleri (WXI koyu paletinin üzerine Lobi ana rengi).
- [ ] **Adım 3: Doğrula:** Uygulamayı aç, her menü öğesi doğru ekranı açar, tema değiştirme çalışır; ekran görüntüsü mockupla karşılaştırılır.
- [ ] **Adım 4: Commit** — `"Fluent kabuk ve yeni alt başlık"`

### Görev 15: Canlı panel ve sonuç ekranı

**Dosyalar:** Oluştur `src/Lobi.UI/Formlar/CanliMacFormu.cs`; Değiştir `FiksturFormu.cs`, `SonucFormu.cs`, `AnaForm.cs` (`DegisiklikYayini.Degisti` → UI iş parçacığında `VeriOlaylari` ile ekranları yenile)

- [ ] **Adım 1:** Fikstürde **Canlı başlat**, **Hakem QR'ı**, **Yayın bağlantısı** eylemleri. Canlı panel: iki rozet, büyük skor, branşa göre harita ya da gol girişi, olay akışı, **Son olayı geri al**, **Bitir** (MVP önerisi seçili gelir).
- [ ] **Adım 2:** Sonuç ekranı: e-spor için harita satırları ve isteğe bağlı K/D/A tablosu; MVP önerisi; taraftarın MVP'si (bilgi olarak).
- [ ] **Adım 3: Doğrula:** Telefon (tünel) ile hakem QR'ından gol gir → masaüstü panel 3 sn içinde güncellenir; ters yönde de.
- [ ] **Adım 4: Commit** — `"Canlı maç paneli, hakem QR'ı ve sonuç ekranı"`

### Görev 16: Sosyal masaüstü ekranları

**Dosyalar:** Oluştur `src/Lobi.UI/Formlar/PaylasimFormu.cs` (takip QR'ı, İnternete aç/kapat, adres, durum), `BasvurularFormu.cs`, `DuyuruFormu.cs`, `src/Lobi.UI/Yardimcilar/Bildirimler.cs` (toast); Değiştir `TurnuvaOlusturFormu.cs` (Kayıtla / Takımları seç, seri uzunluğu), `TakimlarFormu.cs` (**Davet et**), `OyunDuzenleFormu.cs` (branş)

- [ ] **Adım 1:** Ekranları yaz. Paylaşım ekranında **Takip bağlantısını yenile** (eski QR geçersizleşir). Başvurular ekranında **Kayıtları aç** → kayıt bağlantısı + QR + **Duyuru yaz**, **Kayıtları kapat ve fikstürü oluştur**. Duyuru penceresi: tür seç → **AI ile yaz** → düzenlenebilir metin → **Kopyala** / **WhatsApp'ta paylaş** (`Process.Start` ile wa.me bağlantısı).
- [ ] **Adım 2:** Bildirimler `Degisiklik.Tur`'a göre: `Basvuru` → "Yeni başvuru", `OyuncuKatildi` → "<nick> kadroya katıldı", `MacOlayi` → "Gol!" / "Harita bitti"; yalnızca webden gelen değişikliklerde gösterilir.
- [ ] **Adım 3: Doğrula:** Uçtan uca: kayıtla turnuva → telefondan başvuru + 2 oyuncu → masaüstünde bildirim → onay → kayıt kapat → fikstür.
- [ ] **Adım 4: Commit** — `"Paylaşım, başvurular, davet ve AI duyuru ekranları"`

### Görev 17: Krallıklar, profiller, maç önü

**Dosyalar:** Oluştur `src/Lobi.UI/Formlar/KrallikFormu.cs`; Değiştir `OyuncuProfiliFormu.cs`, `TakimProfiliFormu.cs`, `MacOnuFormu.cs`

- [ ] **Adım 1:** Krallık ekranı (oyun + turnuva filtresi, branşa göre sekmeler, ilk 3 vurgulu). Profillere istatistik satırları. Maç önüne taraftar tahmini çubuğu, "endeks / AI / taraftar: kim bildi?" ve oran ("Favori: X · %77 · 1.30").
- [ ] **Adım 2: Doğrula:** Ekran dışı çizimle görüntü al, mockupla karşılaştır.
- [ ] **Adım 3: Commit** — `"Krallıklar, profil istatistikleri ve taraftar tahmini"`

### Görev 18: Ana sayfa ve liste makyajı

**Dosyalar:** Değiştir `AnaSayfaFormu.cs`, `TakimlarFormu.cs`, `OyuncularFormu.cs`, `Yardimcilar/OzetKarti.cs`; Oluştur `src/Lobi.UI/Yardimcilar/BosDurum.cs`

- [ ] **Adım 1:** Ana sayfa: canlı/sıradaki maç kartı, takip QR kartı, son şampiyon vurgusu, her boş alan için açıklama + eylem düğmesi.
- [ ] **Adım 2:** Takımlar kart görünümü (DevExpress HTML/CSS şablonlu görünüm: rozet, ad, oyun, kadro sayısı, endeks); oyuncularda rol etiketi ve baş harf rozeti.
- [ ] **Adım 3: Doğrula:** Boş ve dolu veritabanında ekran görüntüleri; mockupla karşılaştır.
- [ ] **Adım 4: Commit** — `"Ana sayfa ve liste ekranları makyajı"`

### Görev 19: Karşılama ekranı ve örnek paketler

**Dosyalar:** Oluştur `src/Lobi.UI/Formlar/KarsilamaFormu.cs`, `src/Lobi.DataAccess/Tohumlama/EsporPaketi.cs`, `HaliSahaPaketi.cs`, `src/Lobi.Business/Servisler/OrnekVeriServisi.cs`; Değiştir `VeritabaniServisi.cs`, `Program.cs`, `OrnekVeri.cs`; Test `tests/Lobi.Testler/OrnekPaketTestleri.cs`

**Arayüzler:**
- Üretir: `enum OrnekPaket { Bos, Espor, HaliSaha }`; `OrnekVeriServisi { bool VeritabaniBosMu(); void Yukle(OrnekPaket paket); void OrnekleriKaldir(); void DemoHazirla(); }`. Paketler `new Random(2026)` ile deterministik; örnek kayıtlar `Takim.Ornek`/`Turnuva.Ornek` bayrağıyla işaretlenir (migration `OrnekBayragi`).
  E-spor paketi: mevcut 3 oyun/24 takım/120 oyuncu/kariyerler + bitmiş eleme (şampiyonlu), yarısı oynanmış lig (K/D/A dolu), kayıt aşamasında eleme (2 bekleyen başvuru), taraftar oyları. Halı saha: 1 oyun (6+1 kişi), 8 takım × 7 oyuncu, gol olaylı yarı oynanmış lig. `VeritabaniServisi.Hazirla()` artık örnek eklemez; boşsa `VeritabaniOzeti.Bos = true`.

- [ ] **Adım 1: Testleri yaz:** `Espor_PaketiKurallaraUygun` (her takım kadro sınırında, bitmiş turnuvada şampiyon var), `HaliSaha_GolKralligiDolu`, `OrnekleriKaldir_KullaniciVerisineDokunmaz`, `DemoHazirla_IkiKezAyniDurum` (iki çağrıdan sonra sayılar ve skorlar eşit), `Hazirla_BosVeritabanindaOrnekEklemez`.
- [ ] **Adım 2–4:** başarısız → yaz (karşılama ekranı Program.cs'te boşsa gösterilir; ayarlara **Örnek verileri kaldır** / **Demo hazırla**) → geçer.
- [ ] **Adım 5: Commit** — `"Karşılama ekranı ve örnek paketler"`

### Görev 20: Sahne modu (güçlü ek)

**Dosyalar:** Oluştur `src/Lobi.UI/Formlar/SahneModuFormu.cs`

- [ ] **Adım 1:** Tam ekran (F11/Esc), seçilebilir: eleme ağacı / canlı skor + olaylar + taraftar çubuğu / krallık; `DegisiklikYayini` ile kendini yeniler; köşede takip QR'ı.
- [ ] **Adım 2: Doğrula:** İkinci ekransız laptopta tam ekran açılıp kapanır; canlı gol 3 sn içinde görünür.
- [ ] **Adım 3: Commit** — `"Sahne modu"`

### Görev 21: Belgeler ve kurulum

**Dosyalar:** Değiştir `belgeler/diyagramlar/kaynak/*.puml` + PNG'ler, `README.md`, `kurulum/*`, `belgeler/kurulum/*.png`

- [ ] **Adım 1:** Diyagramlar: ER (yeni tablolar), sınıf (Brans stratejisi, MacOlayi, sosyal varlıklar, Lobi.Web katmanı), use-case (Kaptan, Oyuncu, Hakem, Takipçi), yeni sequence (hakemden canlı skor → takipçi yenileme), yeni aktivite (kayıt akışı), GANT güncel.
- [ ] **Adım 2:** README: yeni özellikler, kullanım akışı tablosu, yönerge maddeleri tablosu, OOP ilkeleri tablosu, güvenlik, testler, bilinçli kapsam dışı.
- [ ] **Adım 3:** `kurulum\derle.ps1` ile kurulumu yeniden üret, kur, kurulum ekran görüntülerini yenile.
- [ ] **Adım 4: Commit + push** — `"Belgeler, diyagramlar ve kurulum güncellendi"`

### Görev 22: Prova

- [ ] **Adım 1:** `Demo hazırla` → sunum akışını baştan sona çalıştır: QR → sınıfın oyu → canlı skor → telefonlar güncellenir → kim bildi → AI spiker → AI duyuru → PDF.
- [ ] **Adım 2:** Gerçek iki telefonla (mobil veri) tünel üzerinden; tünel kapalıyken yedek plan (aynı laptop tarayıcısı).
- [ ] **Adım 3:** Bulunan hatalar ayrı commit'lerle düzeltilir; son sürüm push'lanır.

## Vakit kalırsa

Tahmin ligi, AI ile skor tablosu görselinden K/D/A okuma, AI turnuva sonu değerlendirmesi (PDF bölümü), Excel'e aktarma, CSV içe aktarma — her biri ayrı görev olarak bu planın sonuna eklenir.
