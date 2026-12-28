<p align="center"><img src="src/Lobi.UI/Kaynaklar/lobi_256.png" width="110" alt="Lobi logosu"></p>

# Lobi – Turnuva Yönetim Sistemi

**Turnuvan tek ekranda.**

Nesne Tabanlı Programlama dersi dönem projesi. E-spor turnuvalarının lig ve eleme formatında oluşturulup yönetildiği, maç sonuçlarının girildiği ve yapay zekâ ile maç özetleri üretilen bir masaüstü uygulaması.

**Öğrenci:** Fırat Seçkin — 250541042

## Özellikler

- Oyun, takım ve oyuncu yönetimi (ekle / listele / güncelle / sil)
- Lig ve eleme (4 / 8 / 16 takım) formatında turnuva oluşturma
- Otomatik fikstür üretimi
- Maç sonucu girişi, otomatik puan tablosu ve eleme turu ilerletme
- **AI Spiker:** girilen maç sonucundan yapay zekâ ile Türkçe maç özeti
- AI ile maç öncesi tahmin ve iki takım karşılaştırması (Lobi endeksi, Elo yöntemiyle kazanma olasılığı)
- Takım ve oyuncu profilleri: istatistikler, son maçlar formu, turnuva sonuçları, kariyer (transfer) geçmişi, maçın oyuncusu (MVP) ve AI ile yazılabilen biyografi
- Eleme turnuvaları için görsel eleme ağacı
- Ana sayfada özet kartları ve grafikler
- Turnuva raporu ve takım kadroları raporunu PDF olarak kaydetme ya da yazdırma

## Kullanılan Teknolojiler

| Alan | Teknoloji |
|---|---|
| Dil / Ortam | C#, .NET 10, Visual Studio 2026 |
| Arayüz | Windows Forms + DevExpress |
| Veritabanı | SQLite + Entity Framework Core |
| Yapay zekâ | Google Gemini API (HttpClient) |
| Sürüm kontrolü | Git & GitHub |

## Mimari

Proje katmanlı mimari ile geliştirilmektedir:

```
src/
├── Lobi.Entities     → Varlık sınıfları (Oyun, Takım, Oyuncu, Turnuva, Maç…)
├── Lobi.DataAccess   → EF Core DbContext ve generic repository
├── Lobi.Business     → İş kuralları, fikstür üretimi, AI servisi
└── Lobi.UI           → DevExpress arayüzü (Windows Forms)
```

Bağımlılık yönü: `UI → Business → DataAccess → Entities`

## Kurulum

### Kurulum dosyasıyla (önerilen)

1. Proje teslimiyle verilen `Lobi_Kurulum_1.0.0.exe` dosyasını (yaklaşık 99 MB) alın ya da aşağıdaki betikle kendiniz üretin.
2. Dosyayı çalıştırın. Kurulum yönetici izni istemez; uygulama yalnızca o Windows kullanıcısı için `%LOCALAPPDATA%\Programs\Lobi` klasörüne kurulur.
3. Sihirbazı **Sonraki** ile ilerletin. İsterseniz kurulum klasörünü değiştirebilir, masaüstü simgesini kapatabilirsiniz. **Kur**'a basın.
4. Son sayfada "Lobi uygulamasını çalıştır" işaretliyken **Bitti**'ye basın. İlk açılışta boş `lobi.db` oluşturulur ve karşılama ekranı boş mu yoksa bir örnekle mi başlayacağınızı sorar.

Gereksinim: Windows 10 veya 11 (64 bit). .NET çalışma ortamı uygulamayla birlikte paketlendiği için ayrıca bir şey kurmak gerekmez. Kaldırmak için **Ayarlar → Uygulamalar → Lobi** yeterlidir; kaldırma veritabanını da siler.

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

### Kurulum dosyasını yeniden üretmek

`kurulum` klasöründeki betik uygulamayı yayınlar (`dotnet publish`, self-contained, win-x64) ve [Inno Setup 6](https://jrsoftware.org/isinfo.php) ile kurulum dosyasını derler:

```
powershell -ExecutionPolicy Bypass -File kurulum\derle.ps1
```

Çıktı `kurulum\cikti\Lobi_Kurulum_1.0.0.exe` olur. Kurulum betiği `kurulum\Lobi.iss`, sihirbaz görselleri `kurulum\gorseller` klasöründedir. Yayın ve çıktı klasörleri repoya eklenmez; kurulum dosyası DevExpress deneme sürümü kütüphanelerini içerdiği için herkese açık olarak paylaşılmaz.

### Kaynak koddan çalıştırma

1. Visual Studio 2026 ve .NET 10 SDK kurulu olmalıdır.
2. DevExpress WinForms bileşenleri kurulu olmalıdır (30 günlük deneme: https://www.devexpress.com/products/try/).
3. Repoyu klonlayın:
   ```
   git clone https://github.com/firatseckin/Lobi.git
   ```
4. `Lobi.slnx` dosyasını Visual Studio ile açın, `Lobi.UI` projesini başlangıç projesi yapıp çalıştırın. Derlenen uygulamanın adı `Lobi.exe`'dir.

## Veritabanı

- SQLite veritabanı (`lobi.db`) ilk çalıştırmada uygulama klasöründe otomatik oluşturulur; ayrı bir kurulum gerekmez. Boş veritabanında karşılama ekranı gelir: boş başlanır ya da e-spor (3 oyun, 24 takım, 120 oyuncu) veya halı saha (8 takım, 56 oyuncu) örneği yüklenir. Örnekler Ayarlar'dan kaldırılabilir; **Demo hazırla** iki örneği başlangıç durumuna döndürür.
- Şema EF Core migration'larıyla yönetilir (`src/Lobi.DataAccess/Migrations`). Yeni migration eklemek için:
  ```
  dotnet tool restore
  dotnet tool run dotnet-ef migrations add <Ad> --project src/Lobi.DataAccess --startup-project src/Lobi.DataAccess --output-dir Migrations
  ```
- Tablolar: Oyunlar, Takimlar, Oyuncular, Turnuvalar (Lig ve Eleme tek tabloda), TurnuvaTakimlari (çoka-çok), Maclar, TransferKayitlari (oyuncuların takım değişiklikleri).
- Uygulama açılırken bekleyen migration'lar kendiliğinden uygulanır; eski bir `lobi.db` veri kaybı olmadan yeni şemaya geçer.

> Örnek verideki takım ve oyuncu isimleri gerçek takımlara gönderme yapan kurgusal isimlerdir, hiçbir kurumla bağlantısı yoktur. Birkaç oyuncuya eklenen örnek kariyer geçmişleri ve biyografiler de uygulamaya özgü kurgudur.

## AI Spiker kurulumu (Gemini API)

1. https://aistudio.google.com/apikey adresinden ücretsiz bir Gemini API anahtarı alın.
2. Uygulamada **Ayarlar → Gemini ayarları** penceresine (ya da **AI Spiker → Ayarlar**) anahtarı yapıştırın ve bir model seçin (varsayılan `gemini-3.6-flash`; kota hatası alırsanız `gemini-3.5-flash-lite` deneyin).
3. Anahtar yalnızca o bilgisayarda `%APPDATA%\Lobi\ayarlar.json` dosyasında saklanır. Proje klasöründe olmadığı için repoya hiçbir zaman girmez.

İstek `HttpClient` ile Gemini REST API'sine (`generateContent`) atılır; anahtar adres satırında değil `x-goog-api-key` başlığında gider. Yapay zekâ servisi `IYapayZekaServisi` arayüzünün arkasındadır, bu sayede başka bir sağlayıcı ya da testlerde sahte bir servis kullanılabilir.

## Ekranlar

- **Açılış ve ana sayfa:** Uygulama Lobi logolu bir açılış ekranıyla başlar, ardından ana sayfa gelir: devam eden turnuva, oynanan maç, takım ve oyuncu sayılarını gösteren kartlar; oyunlara göre takımlar, en çok kazanan takımlar ve turnuva ilerlemesi grafikleri (DevExpress ChartControl); yaklaşan maçlar, son sonuçlar ve son şampiyonlar listeleri. Kartlara tıklayınca ilgili ekran, listedeki bir maça çift tıklayınca o turnuvanın fikstürü açılır. Başka bir ekranda veri değişince ana sayfa kendini günceller.

- **Ana pencere:** DevExpress Fluent kabuk (`FluentDesignForm`, `AccordionControl`): solda gruplu menü, sağda tek içerik alanı. Açılan ekranlar kaldığı yerden sürer, başlıktaki Geri düğmesi önceki ekrana döner. Renkler WXI görünümü üstüne kurulan "Lobi Koyu" ve "Lobi Açık" paletlerinden gelir; tema Ayarlar'dan değiştirilir.
- **Oyunlar, Takımlar, Oyuncular:** Menüden açılır. DevExpress tablosunda arama paneli, oyun ve takıma göre gruplama, çift tıklayarak düzenleme ve Delete tuşuyla silme var.
- **Takım rozetleri:** Logosu yüklenmemiş takımlar için kısaltma ve rozet renginden otomatik dikdörtgen plaka çizilir; yazı rengi zemine göre WCAG kontrastıyla seçilir. Skor ve kod yazısı uygulamaya gömülü Archivo'dur (SIL OFL), menü simgeleri Lucide'dir (ISC). İsteyen takım düzenleme penceresinden kendi logosunu yükleyebilir.
- **Turnuvalar:** Yeni turnuva penceresinde oyun, format (lig, rövanşlı lig ya da 4/8/16 takımlı eleme), başlangıç tarihi, ödül havuzu ve katılacak takımlar seçilir. Takımların sırası tohum sırasıdır; istenirse eşleşmeler kurayla belirlenir. Kaydedince fikstür otomatik üretilir: ligde herkes herkesle (çember yöntemi), elemede güçlüler ancak ileri turlarda karşılaşacak şekilde (1-8, 4-5, 2-7, 3-6). Her tur bir gün, maçlar 18:00'de.
- **Fikstür:** Turnuvaya çift tıklayınca açılır. Maçlar hafta ya da tur adına göre gruplanır (3. Hafta, Çeyrek Final, Final…), yanda tohum sırasıyla katılımcılar görünür. Başlangıç tarihi değiştirilirse oynanmamış maçlar da kayar. "PDF rapor" düğmesi turnuvanın raporunu açar.
- **Eleme ağacı:** Eleme turnuvalarında fikstürün ikinci sekmesi. Turlar sütun sütun çizilir; kazanan vurgulanır, henüz oluşmamış maçlarda "Kazanan bekleniyor" yazar, final oynanınca şampiyon kutusu altın çerçeveyle dolar. Bir maç kutusuna çift tıklayınca sonuç girilir. Ağaç temaya uyar ve yüksek çözünürlüklü ekranlarda ölçeklenir.
- **Sonuç girişi:** Fikstürde ya da Maçlar ekranında maça çift tıklanınca skor girilir. Ligde puan durumu anında güncellenir (galibiyet 3, beraberlik 1 puan; sıralama puan, averaj, alınan harita). Elemede beraberlik kabul edilmez; bir turun tüm maçları bitince kazananlardan sonraki tur kendiliğinden oluşur, final oynanınca turnuva tamamlanır ve şampiyon gösterilir. Sonraki turu oynanmış bir maçın kazananı değiştirilemez.
- **Maçlar:** Tüm turnuvaların maçları tek listede, turnuvaya göre gruplu.
- **Puan Tablosu:** Lig turnuvası seçilip güncel tablo görülür; başka bir ekranda sonuç girilince kendini yeniler.
- **AI Spiker:** Oynanmış bir maç seçilip "Özet üret"e basılınca Google Gemini o maç için Türkçe, spiker ağzından kısa bir özet yazar. İsteme takımlar, kadrolar, skor, tur ve turnuvadaki anlamı (puan durumu, sonraki tur ya da şampiyonluk) eklenir; model verilmeyen istatistik uydurmaması için yönlendirilir. Özet maça kaydedilir, elle düzeltilebilir; skor değişirse eski özet silinir. Fikstürdeki "AI Spiker" düğmesi seçili maçı doğrudan bu ekranda açar.
- **Takım profili:** Takımlar listesindeki "Profil" düğmesiyle ya da fikstürdeki katılımcılara / puan tablosundaki takıma çift tıklayarak açılır. Rozet ve son beş maçın formu, maç / galibiyet oranı / kupa / sıradaki maç kartları, kadro (oyuncuların MVP sayılarıyla), turnuvalardaki sonuçlar (Şampiyon, Finalist, "Yarı Finalde elendi", "3. sırada"), gelen ve giden transferler ve tüm maçlar. Satırlara çift tıklayınca oyuncu profili ya da fikstür açılır.
- **Oyuncu profili ("kim kimdir"):** Oyuncular listesindeki "Profil" düğmesiyle ya da takım profilindeki kadrodan açılır. Kariyer dönemleri (hangi takımda ne zamandan ne zamana, ne kadar süre), oynadığı maçlar, galibiyet oranı, MVP sayısı, kazandığı kupalar ve son maçları. Kariyer, oyuncunun takımı her değiştiğinde otomatik düşen transfer kayıtlarından çıkarılır; maçlar da oyuncunun o tarihlerde hangi takımda olduğuna göre sayılır. Biyografi elle yazılabilir ya da "AI ile tanıtım yaz" düğmesiyle Gemini'ye yalnızca uygulamadaki bilgilerden (takım, kariyer, maç sayıları, MVP, kupalar) kısa bir tanıtım önerisi yazdırılır; öneri okunup düzeltildikten sonra kaydedilir.
- **MVP:** Sonuç penceresinde iki takımın kadrosundan maçın oyuncusu seçilebilir (isteğe bağlı). MVP'ler oyuncu ve takım profillerinde görünür; sonuç silinirse MVP de silinir.
- **Maç önü / Karşılaştır:** Fikstürdeki "AI Tahmin" düğmesiyle seçili maç için, menüdeki "AI Tahmin" ya da "Karşılaştır" ile sıradaki maç için açılır; üstten başka bir maç ya da aynı oyundan iki takım seçilebilir. İki takım yan yana: rozet, Lobi endeksi ve sırası, son maçlar formu, kazanma olasılığı çubuğu, ölçüt ölçüt karşılaştırma (endeks, galibiyet oranı, maç, galibiyet, skor averajı, kupa, ligdeki puan ve sıra, aralarındaki galibiyetler) ve aralarındaki maçlar. Oynanmış bir maç açıldığında ekran maç öncesi durumu gösterir; maçın kendisi hesaba katılmaz.
- **Lobi endeksi:** Elo yöntemiyle hesaplanan takım gücü. Her takım 1000 puanla başlar, oyundaki tüm oynanmış maçlar tarih sırasıyla işlenir; kazanan, beklenen sonuçla gerçek sonuç arasındaki fark kadar (en çok 32 puan) kaybedenden puan alır. Güçlü takımı yenmek zayıf takımı yenmekten daha çok puan kazandırır. İki takımın puan farkından kazanma olasılığı çıkar: P = 1 / (1 + 10^((Rb − Ra) / 400)).
- **AI tahmini:** Oynanmamış bir maç için "AI ile tahmin et"e basılınca Gemini'ye karşılaştırma verileri (endeks ve olasılık, form, istatistikler, kadrolar, aralarındaki maçlar, lig maçıysa puan durumu, turnuvadaki skor biçimi) gönderilir. Model belirli bir biçimde (kazanan, skor, gerekçe) yanıt verir; yanıt ayrıştırılır ve tahmin, sonuç gibi turnuvanın kuralına göre doğrulanarak (eleme maçında beraberlik olamaz) maça kaydedilir. Maç oynandıktan sonra ekranda tahminin tutup tutmadığı ("Kazananı bildi", "Skoru da tam bildi", "Bilemedi") ve AI'ın genel isabet oranı görünür.
- **Raporlar:** Solda rapor türü (turnuva raporu ya da takım kadroları) ve turnuva seçilir, sağda A4 önizleme anında yenilenir. Turnuva raporunda bilgiler, şampiyon, katılımcılar ve kadroları, lig için puan tablosu ya da eleme için eleme ağacı, tur tur fikstür ve istenirse AI Spiker özetleri (Gemini ile üretildiği belirtilerek) yer alır. Bir turun maçları iki sayfaya bölünmez. "PDF olarak kaydet" ve "Yazdır" düğmeleri vardır. Raporlar DevExpress XtraReports ile kodda oluşturulur.
- **Doğrulama:** Kurallara aykırı bir giriş yapıldığında hata mesajı ilgili alanın yanında gösterilir. Örneğin aynı oyunda aynı takım adı, kadronun dolu olması (asıl oyuncu sayısı + 2 yedek) ya da turnuvadaki bir takımı silmeye çalışmak.

## Diyagramlar

Rapordaki diyagramlar `belgeler/diyagramlar` klasöründedir; kaynakları (PlantUML ve Python) `belgeler/diyagramlar/kaynak` altındadır.

| Diyagram | Dosya |
|---|---|
| Sınıf diyagramı – varlıklar | [01_sinif_varliklar.png](belgeler/diyagramlar/01_sinif_varliklar.png) |
| Sınıf diyagramı – katmanlar ve servisler | [02_sinif_katmanlar.png](belgeler/diyagramlar/02_sinif_katmanlar.png) |
| Use-case diyagramı | [03_usecase.png](belgeler/diyagramlar/03_usecase.png) |
| Aktivite diyagramı – turnuva oluşturma ve sonuç girme | [04_aktivite.png](belgeler/diyagramlar/04_aktivite.png) |
| Sequence diyagramı – maç sonucu girme | [05_sequence_sonuc.png](belgeler/diyagramlar/05_sequence_sonuc.png) |
| Sequence diyagramı – AI ile maç tahmini | [06_sequence_tahmin.png](belgeler/diyagramlar/06_sequence_tahmin.png) |
| Etkileşim (iletişim) diyagramı – oyuncunun takımını değiştirme | [07_etkilesim.png](belgeler/diyagramlar/07_etkilesim.png) |
| ER diyagramı | [08_er.png](belgeler/diyagramlar/08_er.png) |
| GANT iş akış diyagramı | [09_gant.png](belgeler/diyagramlar/09_gant.png) |

## Yol Haritası

- [x] Proje iskeleti ve katmanlı yapı
- [x] Varlık sınıfları ve veritabanı
- [x] Oyun / Takım / Oyuncu ekranları
- [x] Turnuva oluşturma ve fikstür
- [x] Maç sonuçları ve puan tablosu
- [x] AI Spiker
- [x] Ana sayfa paneli ve grafikler
- [x] Eleme ağacı görseli
- [x] PDF rapor
- [x] Takım ve oyuncu profilleri (kariyer geçmişi, MVP, biyografi)
- [x] AI ile maç öncesi tahmin
- [x] İki takım karşılaştırması
- [x] Kurulum dosyası (setup.exe)
- [x] UML, ER ve GANT diyagramları

## Yapay Zekâ Araçlarının Kullanımı

Bu projenin geliştirilmesinde kod yardımı için yapay zekâ araçlarından (Claude) yararlanılmıştır. Ayrıntılar proje raporunda belirtilmiştir.
