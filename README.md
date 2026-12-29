<p align="center"><img src="src/Lobi.UI/Kaynaklar/lobi_256.png" width="110" alt="Lobi logosu"></p>

# Lobi – Turnuva Yönetim Sistemi

**Turnuvan tek ekranda.**

YMH219 Nesne Tabanlı Programlama dersi dönem projesi. Lobi, yerel ve amatör turnuva düzenleyenler için bir masaüstü uygulamasıdır. Organizatör turnuvayı masaüstünden yönetir; takipçiler, kaptanlar, oyuncular ve hakem isterlerse telefonlarından bir bağlantıyla katılır. E-spor ve halı saha turnuvalarını destekler.

**Öğrenci:** Fırat Seçkin — 250541042

![Ana sayfa](belgeler/ekranlar/ana_sayfa.png)

**İçindekiler:** [Özellikler](#özellikler) · [Ekran görüntüleri](#ekran-görüntüleri) · [Kullanım akışı](#kullanım-akışı) · [Yönerge maddeleri](#yönerge-maddeleri-nerede-karşılanıyor) · [Mimari ve OOP](#mimari) · [Kurulum](#kurulum) · [Veritabanı](#veritabanı) · [Telefonlara açma](#telefonlara-açma) · [Güvenlik](#güvenlik) · [Testler](#testler) · [Kapsam dışı](#bilinçli-olarak-kapsam-dışı) · [Diyagramlar](#diyagramlar) · [Yapay zekâ kullanımı](#yapay-zekâ-araçlarının-kullanımı)

## Özellikler

**Turnuva yönetimi**
- Oyun, takım ve oyuncu kayıtları (ekle / listele / güncelle / sil)
- Lig (3–20 takım, istenirse çift devre) ve eleme (4 / 8 / 16 takım) formatı, otomatik fikstür
- Sonuç girişi, puan tablosu, eleme ağacı, sonraki turun ve şampiyonun kendiliğinden belirlenmesi
- Takım ve oyuncu profilleri, kariyer (transfer) geçmişi, maçın oyuncusu (MVP)
- PDF turnuva raporu, takım kadroları raporu ve grafikler

**Branşlar ve canlı maç**
- E-spor: BO1 / BO3 / BO5 seri, harita harita skor, isteğe bağlı kill / death / asist
- Saha sporu: gol, asist ve dakika
- Canlı panel: maçı başlat, olay ekle, son olayı geri al, bitir
- Krallıklar: gol, asist, kill, K/D, MVP ve harita kazanma oranı

**Telefondan katılım**
- QR kodla açılan takip sayfası: canlı skor, fikstür, puan tablosu ya da eleme ağacı, krallıklar
- "Kim kazanır?" ve "maçın MVP'si" oylaması, emoji tepkileri
- Bağlantıyla takım başvurusu, takım daveti ve oyuncuların kadroya kendisinin katılması
- Maça özel hakem bağlantısı: skor hakemin telefonundan girilir
- Sahne modu: projeksiyon için tam ekran eleme ağacı, canlı skor ve krallıklar (F11)

**Yapay zekâ (Google Gemini)**
- Maç özeti (AI Spiker), maç öncesi skor tahmini, oyuncu tanıtımı ve duyuru metni

## Ekran görüntüleri

Görüntüler uygulamanın örnek verileriyle alınmıştır. Takım ve oyuncu isimleri kurgudur. Telefon sayfaları bilgisayardaki tarayıcıda, telefon boyutunda çekilmiştir.

| | |
|---|---|
| ![Karşılama ekranı](belgeler/ekranlar/karsilama.png)<br>Karşılama ekranı (boş veritabanında) | ![Canlı panel](belgeler/ekranlar/canli_panel.png)<br>Canlı panel |
| ![Eleme ağacı](belgeler/ekranlar/eleme_agaci.png)<br>Fikstür ve eleme ağacı | ![Başvurular](belgeler/ekranlar/basvurular.png)<br>Takım başvuruları |
| ![Krallıklar](belgeler/ekranlar/kralliklar.png)<br>Krallıklar | ![Maç önü](belgeler/ekranlar/mac_onu.png)<br>Maç önü ve karşılaştırma |
| ![Takım profili](belgeler/ekranlar/takim_profili.png)<br>Takım profili | ![Sahne modu](belgeler/ekranlar/sahne_modu.png)<br>Sahne modu |

<table>
<tr>
<td align="center"><img src="belgeler/ekranlar/telefon_ana.png" width="170"><br>Takip sayfası</td>
<td align="center"><img src="belgeler/ekranlar/telefon_canli_mac.png" width="170"><br>Canlı maç</td>
<td align="center"><img src="belgeler/ekranlar/telefon_oylama.png" width="170"><br>Kim kazanır?</td>
<td align="center"><img src="belgeler/ekranlar/telefon_kayit.png" width="170"><br>Takım kaydı</td>
<td align="center"><img src="belgeler/ekranlar/telefon_hakem.png" width="170"><br>Hakem</td>
</tr>
</table>

PDF turnuva raporunun ilk sayfası (alttaki kırmızı yazıyı DevExpress deneme sürümü ekler):

<p align="center"><img src="belgeler/ekranlar/pdf_rapor.png" width="480" alt="PDF turnuva raporu"></p>

## Kullanım akışı

| Adım | Kim | Nerede | Ne yapar |
|---|---|---|---|
| 1 | Organizatör | Masaüstü | İlk açılışta boş başlar ya da bir örnek paket yükler; oyun, takım ve oyuncuları ekler |
| 2 | Organizatör | Masaüstü | Turnuva oluşturur: takımları kendisi seçer ya da "Kayıtla topla" ile başvuruya açar |
| 3 | Kaptan | Telefon | Kayıt bağlantısından takımını yazar ya da kendisine gelen daveti kabul eder, davet bağlantısını oyuncularına gönderir |
| 4 | Oyuncu | Telefon | Davet bağlantısından nick ve rolünü yazıp kadroya katılır |
| 5 | Organizatör | Masaüstü | Başvuruları onaylar ya da reddeder, kayıtları kapatıp fikstürü oluşturur |
| 6 | Takipçi | Telefon | Takip QR'ını okutur, maçtan önce "Kim kazanır?" oyu verir |
| 7 | Organizatör ya da hakem | Masaüstü ya da telefon | Maçı canlı başlatır, harita ya da golleri girer |
| 8 | Takipçi | Telefon | Skoru canlı izler, emoji ile tepki verir |
| 9 | Organizatör | Masaüstü | Maçı bitirir, MVP'yi seçer; puan tablosu ya da sonraki tur güncellenir |
| 10 | Organizatör | Masaüstü | AI ile maç özeti ya da duyuru yazdırır, turnuva raporunu PDF olarak kaydeder |

Telefon kısmı isteğe bağlıdır. 3, 4, 6 ve 8. adımlar olmadan da bütün turnuva masaüstünden yönetilebilir.

## Yönerge maddeleri nerede karşılanıyor

| Madde | Karşılığı |
|---|---|
| DevExpress kullanımı | WinForms 26.1.7: `FluentDesignForm`, `AccordionControl`, `GridControl`, `TileView`, `LayoutControl`, `ChartControl`, `XtraReport`, `DocumentViewer`, `AlertControl` |
| Veritabanı | SQLite + Entity Framework Core, 14 ilişkili tablo, migration ile şema yönetimi |
| İlişkili tablolar | Oyun → Takım → Oyuncu, Turnuva ↔ Takım (çoka çok), Turnuva → Maç → Olay / İstatistik / Oy; bkz. [ER diyagramı](belgeler/diyagramlar/08_er.png) |
| CRUD | Oyunlar, Takımlar, Oyuncular ve Turnuvalar ekranları. İlk üçünün ortak akışı `CrudServisi<T>` sınıfındadır; turnuvalarınki ayrı yazılmıştır (`TurnuvaServisi`) |
| Doğrulama | Kurallar varlık sınıflarında ve servislerde; hata ilgili alanın yanında gösterilir |
| Yapay zekâ entegrasyonu | `GeminiServisi`, `HttpClient` ile Gemini REST API'sine istek atar; dört yerde kullanılır |
| OOP ilkeleri | Aşağıdaki [OOP tablosu](#oop-ilkeleri) |
| Katmanlı mimari | Entities, DataAccess, Business, Web, UI projeleri |
| Hata yönetimi | `DogrulamaHatasi` ve `YapayZekaHatasi` özel istisnaları, `try / catch`, beklenmeyen hatalar için günlük |
| .pdf çıktısı | Raporlar ekranı: turnuva raporu ve takım kadroları |
| Kurulum dosyası (.exe) | Inno Setup ile tek dosya; [adımlar ekran görüntüleriyle](#kurulum) |
| UML, ER ve GANT | [Diyagramlar](#diyagramlar): sınıf, use-case, aktivite, sequence, etkileşim, ER, GANT |
| GitHub, düzenli commit, README | Bu repo |
| Gizli bilgilerin repoda olmaması | API anahtarı yalnızca kullanıcının bilgisayarında tutulur; bkz. [Güvenlik](#güvenlik) |
| Yapay zekâ kullanım beyanı | [Yapay Zekâ Araçlarının Kullanımı](#yapay-zekâ-araçlarının-kullanımı) |

## Kullanılan Teknolojiler

| Alan | Teknoloji |
|---|---|
| Dil / ortam | C#, .NET 10, Visual Studio 2026 |
| Masaüstü arayüzü | Windows Forms + DevExpress 26.1.7 |
| Veritabanı | SQLite + Entity Framework Core 10 |
| Telefon tarafı | Uygulamanın içinde ASP.NET Core sunucusu; HTML, CSS ve JavaScript (çatı kullanılmadı) |
| QR kod | QRCoder |
| İnternete açma | Cloudflare geçici tüneli (`cloudflared`) |
| Yapay zekâ | Google Gemini API (`HttpClient`) |
| Test | xUnit |
| Kurulum | Inno Setup 6 |
| Sürüm kontrolü | Git ve GitHub |

## Mimari

```
src/
├── Lobi.Entities     → Varlıklar, branş ve turnuva kuralları
├── Lobi.DataAccess   → EF Core DbContext, tablo ayarları, migration'lar, generic repository, örnek veri
├── Lobi.Business     → Servisler: iş kuralları, istatistik, canlı maç, kayıt, yapay zekâ
├── Lobi.Web          → Gömülü web sunucusu, telefon sayfası, tünel yönetimi
└── Lobi.UI           → DevExpress arayüzü (Lobi.exe)
tests/
└── Lobi.Testler      → xUnit testleri
```

Bağımlılık yönü: `UI → Web → Business → DataAccess → Entities` (UI, Business'ı doğrudan da kullanır). Masaüstü ve telefon aynı servisleri çağırır; bir kural iki yerde yazılmaz.

### OOP ilkeleri

| İlke | Projedeki örnek |
|---|---|
| Kapsülleme | `Mac.Skor1`, `Skor2` ve `Durum` dışarıdan yazılamaz; yalnızca `SonucGir`, `CanliBaslat` gibi metotlarla kurallı değişir. `Takim.Ad`, `Oyuncu.Nick` gibi property'ler değeri doğrulayarak alır |
| Kalıtım | `Oyun`, `Takim`, `Oyuncu`, `Turnuva` ve `Mac` sınıfları `BaseEntity`'den; liste, düzenleme ve profil ekranları `ListeFormu`, `DuzenlemeFormu` ve `ProfilFormu`'ndan türer |
| Soyutlama | `Turnuva`, `Brans` ve `CrudServisi<T>` soyut sınıflardır |
| Çok biçimlilik | `LigTurnuvasi` ve `ElemeTurnuvasi` fikstürü ve sonuç kuralını farklı uygular. `EsporBransi` ve `SahaSporuBransi` skor birimini, istatistikleri ve MVP önerisini belirler |
| Arayüz (interface) | `IYapayZekaServisi`, `IRepository<T>`, `IYenilenebilir`, `IOylariGosteren`, `IYarimIs` |
| Generic | `CrudServisi<T>`, `Repository<T>`, `AnaForm.EkranAc<TForm>()` |
| Hata yakalama | Kural ihlalinde `DogrulamaHatasi`, yapay zekâ sorununda `YapayZekaHatasi` fırlatılır; arayüz yakalayıp Türkçe mesaj gösterir |
| Tasarım kalıpları | Şablon metot (`CrudServisi<T>`), strateji (`Brans`), repository, olayla haberleşme (`DegisiklikYayini`) |

## Kurulum

### Kurulum dosyasıyla (önerilen)

1. Proje teslimiyle verilen `Lobi_Kurulum_2.0.0.exe` dosyasını (yaklaşık 107 MB) alın ya da aşağıdaki betikle kendiniz üretin.
2. Dosyayı çalıştırın. Yönetici izni istemez; uygulama yalnızca o Windows kullanıcısı için `%LOCALAPPDATA%\Programs\Lobi` klasörüne kurulur.
3. Sihirbazı **Sonraki** ile ilerletin. İsterseniz klasörü değiştirebilir, masaüstü simgesini kapatabilirsiniz. **Kur**'a basın.
4. Son sayfada "Lobi uygulamasını çalıştır" işaretliyken **Bitti**'ye basın. İlk açılışta boş `lobi.db` oluşturulur ve karşılama ekranı gelir.

Gereksinim: Windows 10 veya 11 (64 bit). .NET ve telefon sayfasının ihtiyaç duyduğu ASP.NET Core kurulumun içindedir; ayrıca bir şey kurmak gerekmez.

<table>
<tr>
<td align="center"><img src="belgeler/kurulum/01_hosgeldiniz.png" width="200"><br>1. Hoş geldiniz</td>
<td align="center"><img src="belgeler/kurulum/02_bilgiler.png" width="200"><br>2. Bilgiler</td>
<td align="center"><img src="belgeler/kurulum/03_konum.png" width="200"><br>3. Kurulum konumu</td>
<td align="center"><img src="belgeler/kurulum/04_ek_islemler.png" width="200"><br>4. Ek işlemler</td>
</tr>
<tr>
<td align="center"><img src="belgeler/kurulum/05_kurulmaya_hazir.png" width="200"><br>5. Kurulmaya hazır</td>
<td align="center"><img src="belgeler/kurulum/06_kuruluyor.png" width="200"><br>6. Kuruluyor</td>
<td align="center"><img src="belgeler/kurulum/07_tamamlandi.png" width="200"><br>7. Tamamlandı</td>
<td align="center"><img src="belgeler/kurulum/08_uygulama_acildi.png" width="200"><br>8. İlk açılış</td>
</tr>
</table>

**Güncelleme:** Açık olan Lobi'yi kapatıp yeni kurulum dosyasını eski sürümün üstüne çalıştırın. Kurulum `lobi.db` dosyasını değiştirmez. Uygulama eski bir veritabanını ilk açtığında önce yanına `lobi-yedek-<tarih>.db` adıyla yedek alır, sonra şemayı yükseltir.

**Kaldırma:** Ayarlar → Uygulamalar → Lobi. Veritabanı ve yedekleri de silinir. `%APPDATA%\Lobi` (ayarlar, API anahtarı, hata günlüğü) ve `%LOCALAPPDATA%\Lobi` (indirilmişse `cloudflared`) klasörleri kalır; istenirse elle silinir.

### Kurulum dosyasını yeniden üretmek

```
powershell -ExecutionPolicy Bypass -File kurulum\derle.ps1
```

Betik uygulamayı yayınlar (`dotnet publish`, self-contained, win-x64) ve [Inno Setup 6](https://jrsoftware.org/isinfo.php) ile `kurulum\cikti\Lobi_Kurulum_2.0.0.exe` dosyasını derler. Yayın ve çıktı klasörleri repoya eklenmez. Kurulum dosyası DevExpress deneme sürümü kütüphanelerini içerdiği için herkese açık paylaşılmaz.

### Kaynak koddan çalıştırma

1. Visual Studio 2026 ve .NET 10 SDK kurulu olmalıdır.
2. DevExpress WinForms bileşenleri kurulu olmalıdır (30 günlük deneme: https://www.devexpress.com/products/try/).
3. Repoyu klonlayın: `git clone https://github.com/firatseckin/Lobi.git`
4. `Lobi.slnx` dosyasını açın, `Lobi.UI` projesini başlangıç projesi yapıp çalıştırın. Derlenen uygulamanın adı `Lobi.exe`'dir.

DevExpress deneme sürümüyle derlendiği için ilk açılışta bir DevExpress bilgi penceresi çıkabilir; kapatınca uygulama açılır.

## Veritabanı

- `lobi.db` ilk çalıştırmada uygulama klasöründe kendiliğinden oluşur; ayrı bir veritabanı sunucusu gerekmez.
- Tablolar: Oyunlar, Takimlar, Oyuncular, TransferKayitlari, Turnuvalar (lig ve eleme tek tabloda), TurnuvaTakimlari, Maclar, MacOlaylari, OyuncuMacIstatistikleri, TaraftarOylari, TepkiSayaclari, Basvurular, BasvuruOyunculari, ErisimAnahtarlari.
- Bekleyen migration'lar uygulama açılırken uygulanır. Yeni migration eklemek için:
  ```
  dotnet tool restore
  dotnet tool run dotnet-ef migrations add <Ad> --project src/Lobi.DataAccess --startup-project src/Lobi.DataAccess --output-dir Migrations
  ```
- Masaüstü ve telefonlar aynı anda yazabilir: SQLite WAL kipindedir ve yazmalar uygulamanın içinde sıraya girer.

**Örnek paketler:** Boş veritabanında karşılama ekranı üç seçenek sunar.

| Seçenek | İçerik |
|---|---|
| Boş başla | Kayıt yok |
| E-Spor Ligi örneği | 3 oyun, 24 takım, 120 oyuncu; bitmiş bir kupa, süren bir lig, kaydı açık bir eleme |
| Halı Saha Ligi örneği | 1 oyun, 8 takım, 56 oyuncu; bitmiş bir kupa, süren bir lig |

Ayarlar'daki **Demo hazırla** iki örneği de başlangıç durumuna döndürür, **Örnek verileri kaldır** örnekleri siler. Kullanıcının kendi eklediği kayıtlara dokunulmaz.

> Örnek verideki takım ve oyuncu isimleri uydurmadır; bir kısmı gerçek takımlara şaka yollu gönderme yapar. Hiçbir kurumla bağlantıları yoktur, gerçek logo kullanılmaz.

## Ekranlar

- **Ana sayfa:** Canlı maç, yoksa sıradaki ya da son maç büyük bir skor duvarında durur. Altında yaklaşan ve biten maçlar, yanında takip QR'ı, son şampiyon ve turnuvaların ilerlemesi vardır.
- **Oyunlar, Takımlar, Oyuncular:** Takımlar kart, ötekiler tablo olarak listelenir. Takım ve oyuncu aramasında büyük/küçük harf ve Türkçe karakter farkı gözetilmez. Takıma ya da oyuncuya çift tıklayınca profili açılır.
- **Turnuvalar ve fikstür:** Ligde herkes herkesle oynar (çember yöntemi). Elemede güçlüler ancak ileri turlarda karşılaşır (1-8, 4-5, 2-7, 3-6); eşleşmeler istenirse kurayla belirlenir. Eleme turnuvalarında ağaç ayrı sekmededir.
- **Sonuç girişi:** Skor, e-sporda haritalar ve K/D/A, isteğe bağlı MVP. Lobi istatistiklere göre MVP önerir. Elemede beraberlik kabul edilmez; bir tur bitince sonraki tur oluşur. Sonraki turu oynanmış bir maçın kazananı değiştirilemez.
- **Canlı panel:** Harita ya da gol girilir, son olay geri alınabilir. Telefondan girilen skor da buraya düşer. Seri bitmeden maç bitirilmek istenirse uygulama sorar.
- **Puan Tablosu:** Galibiyet 3, beraberlik 1 puan. Sıralama puan, averaj, atılan skor.
- **Krallıklar:** Oyuna ve turnuvaya göre süzülür; tablolar branşa göre değişir.
- **Profiller:** Takımda form, kadro, turnuva sonuçları ve transferler; oyuncuda kariyer dönemleri, istatistikler, MVP sayısı ve kupalar.
- **Maç önü / Karşılaştır:** İki takım yan yana. **Lobi endeksi** Elo yöntemiyle hesaplanır: her takım 1000 puanla başlar, bir maçta en çok 32 puan el değiştirir, kazanma olasılığı P = 1 / (1 + 10^((Rb − Ra) / 400)). Yanındaki oran yalnızca bu olasılığın gösterimidir, bahis yoktur. Maçtan sonra endeksin, AI'ın ve taraftarın kazananı bilip bilmediği görünür.
- **Başvurular, Paylaşım, Duyuru:** Takım başvurularını onaylama, telefonlara açma ve QR, duyuru metni yazma.
- **Raporlar:** A4 önizleme, PDF olarak kaydetme, yazdırma ve grafikler. Turnuva raporunda katılımcılar, puan tablosu ya da eleme ağacı, fikstür ve istenirse AI özetleri yer alır.
- **Sahne modu:** F11 ile açılır, Esc ile kapanır. Telefonlara açıksa takip QR'ı da görünür.
- **Ayarlar:** Koyu / açık tema, Gemini ayarları, örnek veriler.

## Telefonlara açma

Sunucu varsayılan olarak yalnızca bu bilgisayarı dinler. **Paylaşım** ekranında iki seçenek vardır:

| Seçenek | Nasıl çalışır | Gereken |
|---|---|---|
| **İnternete aç** | Cloudflare'in hesapsız geçici tüneli açılır, telefonlar her ağdan girer. `cloudflared.exe` ilk kullanımda Cloudflare'in GitHub sayfasından indirilir | İnternet |
| **Yerel ağdan aç** | Aynı Wi-Fi'deki telefonlar bilgisayarın adresine girer. Windows güvenlik duvarı izin isteyebilir | Ortak ağ |

- Tünelin adresi her açılışta değişir; QR'ın yeniden okutulması gerekir.
- Bazı ağlar tüneli engelleyebilir. Bağlantı kurulamaz ya da koparsa uygulama uyarı gösterir.
- Sayfa iki saniyede bir değişiklik olup olmadığını sorar; skor telefona birkaç saniye içinde düşer.
- Lobi kapanınca telefon sayfası da kapanır.

**İnternet gerektirenler:** Gemini özellikleri, "İnternete aç" ve WhatsApp'ta paylaşma. Geri kalan her şey internetsiz çalışır.

## Yapay zekâ kurulumu (Gemini API)

1. https://aistudio.google.com/apikey adresinden bir Gemini API anahtarı alın.
2. **Ayarlar → Gemini ayarları** penceresine anahtarı yapıştırın ve model seçin (varsayılan `gemini-3.6-flash`; kota hatasında `gemini-3.5-flash-lite` denenebilir).

| Kullanım | Gemini'ye giden | Sonuç |
|---|---|---|
| AI Spiker | Takımlar, kadrolar, skor, maç akışı, turnuvadaki anlamı | Maç özeti |
| AI Tahmin | Endeks, form, istatistikler, aralarındaki maçlar | Skor tahmini ve gerekçe (yalnızca başlamamış maçta) |
| Oyuncu tanıtımı | Kariyer, maç sayısı, MVP, kupalar | Kısa biyografi önerisi |
| Duyuru | Turnuva, takımlar, tarihler, sonuçlar | En fazla 600 karakterlik duyuru |

Metinler kaydedilmeden ya da paylaşılmadan önce düzeltilebilir. Yapay zekâ servisi `IYapayZekaServisi` arayüzünün arkasındadır; testlerde sahte bir servis kullanılır. Yapay zekâ hatalı ya da abartılı yazabilir.

## Güvenlik

- **API anahtarı** yalnızca o bilgisayarda, `%APPDATA%\Lobi\ayarlar.json` dosyasında düz metin olarak durur. Repoya girmez, telefon sayfasına gönderilmez. İstekte adres satırında değil `x-goog-api-key` başlığında gider. Gemini çağrıları yalnızca masaüstünden yapılır.
- **Bağlantı anahtarları** 16 rastgele bayttır. Her anahtar tek bir işe yarar: takip, bir turnuvaya kayıt, bir takımın daveti ya da bir maçın hakemliği. Takip ve hakem bağlantısı yenilenebilir; eskisi o anda geçersiz olur.
- **Hakem** yalnızca kendi maçına skor girer, maçı bitiremez.
- **Telefondan gelen veri** masaüstüyle aynı kurallardan geçer. Takım adı ve nick sayfada metin olarak basılır, HTML olarak çalışmaz.
- **Hız sınırı:** Cihaz başına saniyede 5 yazma, dakikada 3 takım başvurusu; aynı adresten saniyede en çok 100 yazma.
- **Kişisel veri** istenmez: telefon numarası, e-posta ve hesap yoktur. Oy tekrarını önlemek için tarayıcıda rastgele bir cihaz kimliği tutulur. Tarayıcı verisini silen biri yeniden oy verebilir; oylama eğlence amaçlıdır.

## Testler

`tests/Lobi.Testler` projesinde 425 otomatik test vardır:

```
dotnet test tests/Lobi.Testler
```

Kapsam: fikstür ve sonuç kuralları, branşlar, canlı maç, istatistik ve krallıklar, kayıt ve davet akışı, oylama, web uçları ve yetkiler, eşzamanlı yazma, eski veritabanının yükseltilmesi, örnek paketler.

Testler geçici bir veritabanı kullanır; gerçek Gemini servisine, gerçek Cloudflare tüneline ve gerçek telefona bağlanmaz. Windows Forms ekranları da otomatik testlerin dışındadır.

## Bilinçli olarak kapsam dışı

- Kullanıcı hesabı ve şifre: herkesin kapısı bir bağlantıdır.
- Sohbet ve yorum: denetim gerektirir.
- Para, jeton ve bahis.
- Gerçek liglerden veri çekme.
- E-posta, SMS ve telefona anlık bildirim: paylaşım bağlantı, WhatsApp ya da QR iledir.
- E-sporda raunt raunt canlı skor: harita düzeyinde kalır.
- Sürekli açık bir sunucu: telefon sayfası yalnızca Lobi açıkken çalışır.
- Windows dışındaki masaüstü sistemleri.

## Diyagramlar

Kaynakları (PlantUML ve Python) `belgeler/diyagramlar/kaynak` altındadır. Tasarım dokümanı: [belgeler/tasarim](belgeler/tasarim/2026-12-27-lobi-sosyal-tasarim.md).

| Diyagram | Dosya |
|---|---|
| Sınıf 1 – temel varlıklar | [01_sinif_varliklar.png](belgeler/diyagramlar/01_sinif_varliklar.png) |
| Sınıf 2 – katmanlar, servisler ve yapay zekâ | [02_sinif_katmanlar.png](belgeler/diyagramlar/02_sinif_katmanlar.png) |
| Sınıf 3 – branş stratejisi, maç olayları ve sosyal varlıklar | [10_sinif_brans_sosyal.png](belgeler/diyagramlar/10_sinif_brans_sosyal.png) |
| Sınıf 4 – web katmanı | [11_sinif_web.png](belgeler/diyagramlar/11_sinif_web.png) |
| Use-case | [03_usecase.png](belgeler/diyagramlar/03_usecase.png) |
| Aktivite 1 – turnuva oluşturma ve sonuç girme | [04_aktivite.png](belgeler/diyagramlar/04_aktivite.png) |
| Aktivite 2 – bağlantıyla kayıt | [13_aktivite_kayit.png](belgeler/diyagramlar/13_aktivite_kayit.png) |
| Sequence 1 – maç sonucu girme | [05_sequence_sonuc.png](belgeler/diyagramlar/05_sequence_sonuc.png) |
| Sequence 2 – AI ile maç tahmini | [06_sequence_tahmin.png](belgeler/diyagramlar/06_sequence_tahmin.png) |
| Sequence 3 – hakemden canlı skor, takipçinin yenilenmesi | [12_sequence_canli_skor.png](belgeler/diyagramlar/12_sequence_canli_skor.png) |
| Etkileşim (iletişim) – oyuncunun takımını değiştirme | [07_etkilesim.png](belgeler/diyagramlar/07_etkilesim.png) |
| ER | [08_er.png](belgeler/diyagramlar/08_er.png) |
| GANT iş akışı | [09_gant.png](belgeler/diyagramlar/09_gant.png) |

## Lisanslar

Yazı tipi Archivo (SIL OFL) ve simgeler Lucide (ISC) uygulamaya gömülüdür; lisans metinleri dosyaların yanındadır. DevExpress bileşenleri deneme sürümüyle kullanılmıştır.

## Yapay Zekâ Araçlarının Kullanımı

- **Geliştirme:** Bu projede Claude (Anthropic) kullanılmıştır. Claude benim yönlendirmemle kod, testler, ekran tasarımları, diyagramlar ve bu README'yi yazdı. Konuyu, kapsamı ve özellikleri ben belirledim, tasarım seçeneklerine ben karar verdim. Ayrıntılar proje raporundadır.
- **Uygulamanın içinde:** Maç özeti, tahmin, oyuncu tanıtımı ve duyuru metinlerini Google Gemini üretir.
