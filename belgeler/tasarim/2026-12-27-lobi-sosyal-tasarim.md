# Lobi 2.0 – Sosyal turnuva platformu: tasarım dokümanı

27 Aralık 2026 · Sunum: 31 Aralık 2026 (YMH219) · Geliştiren: Fırat SEÇKİN

## 1. Amaç ve gerekçe

Lobi bugün iyi çalışan ama içine kapalı bir masaüstü uygulaması: organizatör her şeyi tek başına girer, kimse görmez.
Bu çalışmanın amacı Lobi'yi **organizatörün masaüstünden yönettiği, herkesin telefonundan katıldığı** bir turnuva
platformuna dönüştürmek. Takım bir bağlantıyla kurulur, maç canlı takip edilir, taraftar oy verir, sezon boyunca
istatistik birikir.

Hedef kullanıcı: yerel ve amatör turnuva düzenleyen herkes (kulüp, okul, internet kafe, Discord topluluğu, halı saha
grubu). Lobi branştan bağımsızdır; e-spor ve halı saha ilk iki branştır. Proje e-spor turnuvalarıyla başladı, geliştirme
sırasında amatör turnuvaların tümüne genişletildi. Uygulamanın alt başlığı **"Turnuva Yönetim Sistemi"** olur
(pencere başlığı, açılış ekranı, kurulum sihirbazı, README ve rapor buna göre güncellenir).

Slogan: **"Turnuvan tek ekranda."**

Başarı ölçütü: sunumda sınıf QR'ı okutup canlı oylamaya katılır, organizatör skoru girer, herkesin telefonu güncellenir;
uygulama baştan sona bitmiş ve tutarlı görünür.

## 2. Hedefler, kapsam dışı, kaçınılacaklar

**Hedefler (öncelik sırasıyla, bkz. bölüm 9):** canlı takip sayfası ve QR, canlı skor, taraftar etkileşimi, kayıt ve davet
akışı, oyuncu istatistikleri ve krallıklar, AI duyuru metni, örnek paketler ve karşılama ekranı, uygulama içi makyaj.

**Kapsam dışı (bilinçli):**
- Kullanıcı hesabı ve şifre. Herkesin kapısı bir bağlantıdır.
- Sohbet ve yorum (moderasyon gerektirir).
- Para, jeton, bahis. Oran yalnızca güç göstergesidir.
- Gerçek profesyonel veri çekmek.
- E-posta, SMS ya da anlık bildirim göndermek. Paylaşım WhatsApp bağlantısı, kopyalama ya da QR ile yapılır.
- E-sporda raund raund canlı skor.

**Kaçınılacaklar (çalışsa bile başarısızlık sayılır):**
- Yarım kalmış özellikler. Her gün sonunda çalışan, commit'lenmiş bir sürüm olmalı.
- Sınıfın telefonunda lisans uyarısı, kırık sayfa ya da masaüstünden kopuk bir görünüm.
- Gemini anahtarının ya da organizatör yetkisinin web tarafına sızması.

## 3. Kısıtlar

- C#, .NET 10, WinForms + DevExpress 26.1 (deneme, 12 Ocak 2027'de bitiyor), EF Core 10 + SQLite (tek dosya).
- Katmanlar korunur: Entities → DataAccess → Business → UI; yeni web katmanı da iş katmanını kullanır, kural iki yerde yazılmaz.
- Kurulum yönetici izni istemez (kullanıcı başına kurulum); yeni özellikler de yönetici izni gerektirmemeli.
- Takım ve oyuncu isimleri kurgusal; gerçek logo yok.
- Gemini anahtarı yalnızca `%APPDATA%\Lobi\ayarlar.json` içinde; repoda ve web sayfasında asla yok.
- Sunum Fırat'ın laptopunda; internet var (lab ya da mobil veri).
- Mevcut veritabanları (arenahub.db / lobi.db) veri kaybı olmadan yeni şemaya geçmeli.

## 4. Yaklaşımlar

### 4.1 Web tarafı

| Seçenek | Artı | Eksi |
|---|---|---|
| **A. Lobi'nin içine gömülü küçük web sunucusu + hafif mobil sayfa** (seçildi) | Tek exe, tek veritabanı; aynı iş katmanı; sayfa dosyaları uygulamanın içinde; lisans uyarısı yok | Sayfa saf HTML/CSS/JS ile elde yazılır |
| B. Ayrı Blazor sitesi (Emlak projesi gibi) | Zengin web bileşenleri | İki program; DevExpress Blazor deneme uyarısı sınıfın telefonuna düşer |
| C. Bulut (Firebase vb.) | Gerçek uzak yayın | Hesap, anahtar, senkronizasyon; 4 günde fazla risk |

Seçim A. Telefonların erişimi için masaüstünde **İnternete aç** düğmesi Cloudflare'in hesapsız geçici tünelini
(`cloudflared tunnel --url http://localhost:<port>`) başlatır. Geçici tünel Server-Sent Events desteklemez ve eşzamanlı
istek sınırı vardır; bu yüzden sayfa **iki saniyede bir sürüm numarasıyla yoklama** yapar (değişiklik yoksa boş cevap).
Tünel localhost'a bağlandığı için Windows güvenlik duvarı izni gerekmez. Yedek: aynı Wi-Fi (yerel ağ adresi) ya da aynı
laptopun tarayıcısı.

### 4.2 Görünüm

| Seçenek | Artı | Eksi |
|---|---|---|
| B1. Mevcut Ribbon kabuğunu koruyup içini cilalamak | Az risk | "Office programı" hissi kalır |
| **B2. Yeni kabuk: DevExpress Fluent pencere + solda ikonlu kenar menü + kart tasarımı** (seçildi) | "Uygulama" hissi; yeni ekranlar baştan bu dile göre yapılır | ~yarım gün; erken yapılmalı |

Seçim B2, ilk iş olarak.

## 5. Kullanım akışı ve roller

Lobi'de herkesin kapısı bir bağlantıdır (ya da onun QR'ı). Bağlantıdaki gizli anahtar, sahibinin ne yapabileceğini belirler.

| Rol | Kapı | Yapabildikleri |
|---|---|---|
| Organizatör | Masaüstü Lobi | Her şey |
| Kaptan | Turnuvanın kayıt bağlantısı ya da takıma özel davet bağlantısı | Takım kurar / turnuvaya katılımı kabul eder, kayıt kapanana kadar kadroyu düzenler |
| Oyuncu | Takımın davet bağlantısı | Kendini kadroya ekler (nick, rol) |
| Hakem | Maça özel hakem QR'ı | O maçın canlı skorunu ve olaylarını girer |
| Takipçi | Turnuvanın takip QR'ı | İzler, oy verir, tepki bırakır, takımını takip eder |

**Kayıt akışı ("beyler toplanın"):**
1. Organizatör turnuvayı **kayıtla** oluşturur (durum: Hazırlanıyor/kayıt açık). Lobi kayıt bağlantısı + QR üretir;
   AI duyuru metni yazar; organizatör WhatsApp'ta paylaşır ya da kopyalar.
2. Kaptan bağlantıdan takım adı, kısaltma, renk girer → takım **başvuru** olarak kurulur, kaptana takım davet bağlantısı verilir.
3. Oyuncular davet bağlantısından kendilerini ekler. Kadro sınırı mevcut kuraldır (oyundaki asıl oyuncu + 2 yedek);
   dolunca bağlantı kapanır.
4. Organizatörün "Başvurular" ekranında başvuru görünür; **Onayla** ile takım ve oyuncular gerçek kayıtlara dönüşür ve
   turnuvaya katılır, **Reddet** ile düşer. Onaylanmamış başvurular ana listelerde görünmez.
5. **Kayıtları kapat ve fikstürü oluştur** ile mevcut fikstür üretimi çalışır.

**Davet:** Organizatör önceki turnuvalardan kayıtlı bir takıma **Davet et** der; takıma özel bağlantı ve hazır mesaj
üretilir. Kaptan **Katılıyoruz** der (gerekirse kadroyu günceller); katılım da başvuru gibi onaydan geçer.

Elle giriş ve bugünkü "takımları seçip hemen fikstür üret" akışı da kalır.

## 6. Özellikler

### 6.1 Branşlar ve istatistik

- **Branş** kavramı eklenir; her oyun bir branşa aittir: **E-spor** ve **Saha sporu** (halı saha). Branşlar aynı soyut
  yapıdan türer (çok biçimlilik) ve şunları kendileri belirler: skor birimi (harita / gol), canlı olay türleri,
  istatistik alanları (K/D/A ya da Gol/Asist), krallık tabloları, MVP önerisi kuralı.
- **E-spor:** Turnuvaya seri uzunluğu eklenir (BO1/BO3/BO5). Maçta harita satırları tutulur (sıra, harita adı, harita
  skoru); harita girilmişse maç skoru haritalardan çıkar (2–1). Harita girmeden doğrudan skor girmek de mümkün kalır.
  K/D/A **isteğe bağlıdır**, maç sonunda maç toplamı olarak girilir.
- **Saha sporu:** Canlı olaylar gol olaylarıdır (dakika, golü atan, asist). Gol ve asist istatistikleri bu olaylardan
  hesaplanır; ayrıca girilmez. Eleme maçında beraberlik kuralı bugünkü gibi kalır (son skor uzatma/penaltı dahil girilir).
- **Krallıklar:** branşa göre gol/asist krallığı ya da kill krallığı, K/D sıralaması, harita kazanma oranı, MVP sayısı.
  Yalnızca verisi olan maçlar sayılır.
- **MVP önerisi:** istatistik varsa kazanan takımdan en iyi değere sahip oyuncu önerilir, organizatör onaylar ya da değiştirir.
- Oyuncu profili istatistik satırlarıyla zenginleşir ("Bu sezon 14 gol, 6 asist" / "son 5 maçta 1.24 K/D").

### 6.2 Canlı maç

- Maç durumları: **Planlandı → Canlı → Oynandı**. Organizatör fikstürden **Canlı başlat** der.
- Masaüstü **canlı panel**: takım başına artı düğmeleri; e-sporda harita bitirme (harita adı + skor), istenirse oynanan
  haritanın anlık skoru; saha sporunda gol (atan, asist, dakika). Son olay geri alınabilir.
- **Hakem QR'ı** (güçlü ek): o maça özel bağlantı; telefonda aynı düğmeler.
- **Bitir**: sonuç mevcut `SonucGir` kurallarından geçer (elemede beraberlik yok, sonraki tur kendiliğinden oluşur).
- AI spiker maç akışını (olayları) da girdi olarak alır.

### 6.3 Takip sayfası (telefon)

- Turnuva ana sayfası: canlı ve sıradaki maçlar, fikstür, puan tablosu ya da eleme ağacı, krallıklar.
- Maç sayfası, maçın üç anına göre:
  - **Önce:** favori ve kazanma şansı (Lobi endeksi), AI tahmini, **"Kim kazanır?" taraftar oylaması** (maç canlıya geçince kapanır).
  - **Sırasında:** CANLI etiketi, skor, olay akışı, emoji tepkileri (güçlü ek), yayın bağlantısı varsa "Yayını izle" (güçlü ek).
  - **Sonra:** sonuç, **taraftarın MVP'si oylaması** (maç bitince açılır), resmi MVP, AI spiker özeti, paylaş.
- **Takımını takip et:** seçilen takım sayfada öne çıkar (tarayıcıda saklanır).
- Her cihaz her oylamada bir oy (tarayıcıda saklanan cihaz kimliği). Kusursuz değildir; yerel etkinlik için yeterlidir.
- Taraftar sonuçları masaüstüne geri akar: Maç önü ekranında taraftar tahmini, sonuç ekranında taraftarın MVP'si,
  "endeks / AI / taraftar: kim bildi?" karşılaştırması.

### 6.4 AI duyuru metni (şart)

Türler: kayıt açıldı, maç günü, sonuç / şampiyon. Girdi veritabanından gelir (turnuva, takımlar, tarih, son sonuçlar);
model kısa, emojili, Türkçe bir metin yazar; organizatör düzeltir, **WhatsApp'ta paylaş** ya da kopyalar.
Takip ya da kayıt bağlantısı metnin sonuna eklenir.

### 6.5 Örnek paketler ve karşılama

- Boş veritabanında otomatik örnek veri yerine **karşılama ekranı**: Boş başla / Örnek: E-Spor Ligi (kurgusal) /
  Örnek: Halı Saha Ligi.
- Örnek paketler hazır oynanmış durum içerir: şampiyonu belli bitmiş bir turnuva, sonuçlarının bir kısmı girilmiş bir lig,
  kayıt aşamasında bir eleme; istatistik ve taraftar oyları dolu. Uygulama ilk açılışta dolu ve canlı görünür.
- Ayarlarda **Örnek verileri kaldır** ve sunum için **Demo hazırla** (bilinen başlangıç durumuna dönüş).
- Mevcut kurgusal e-spor verisi (24 takım, 120 oyuncu, kariyerler) e-spor paketinin temeli olur.

### 6.6 Güçlü ekler (şart bittikten sonra)

Hakem QR'ı, emoji tepkileri, **sahne modu** (projeksiyon için tam ekran eleme ağacı / canlı skor / krallık),
**oran gösterimi** ("Favori: T2 · %77 · 1.30", bahis değil), maça yayın bağlantısı.

### 6.7 Vakit kalırsa

Tahmin ligi (takma adla tahmin puanı), AI ile skor tablosu görselinden K/D/A okuma, AI turnuva sonu değerlendirmesi
(PDF raporuna bölüm), Excel'e aktarma, CSV/Google Forms içe aktarma.

## 7. Uygulama içi makyaj

1. **Tasarım dili:** Lobi için bir Design System (renkler: mor ana renk, şampiyonluk için altın, CANLI için kırmızı;
   yazı ölçeği; rozet, kart, düğme, durum etiketi bileşenleri). Masaüstü ve telefon sayfası aynı dili kullanır.
2. **Mockuplar önce:** Design tuvalinde telefon takip sayfası, ana sayfa, canlı panel, takım kartları, karşılama ekranı,
   kayıt formu. Fırat onaylamadan bu ekranlar kodlanmaz.
3. **Masaüstü araçları:** Fluent form + kenar menü, DevExpress HTML/CSS şablonlu kart görünümleri (takım, oyuncu, maç,
   krallık kartları), SVG ikonlar, bildirim baloncukları ("Yeni başvuru geldi", "Gol!"), boş durumlar için açıklama +
   eylem düğmesi, ana sayfada canlı/sıradaki maç kartı ve takip QR kartı.
4. **Telefon sayfası:** saf HTML/CSS/JS, uygulamanın içine gömülü dosyalar, gömülü ücretsiz lisanslı yazı tipi; önce
   telefon boyutu.
5. **Görseller:** boş durum ve karşılama çizimleri SVG olarak elle çizilir. Gerçek oyun/takım logosu yok.
6. **Kontrol:** masaüstü ekranları ekran dışı çizim + gerçek ekran görüntüsü; telefon sayfası telefon boyutunda
   tarayıcı görüntüsü.

## 8. Güvenlik ve veri

- Bağlantı anahtarları rastgele ve tahmin edilemez; her biri kapsamına bağlı (turnuva / takım / maç). Organizatör bir
  anahtarı iptal edebilir.
- Takipçi bağlantısı yalnızca okur ve oy/tepki alır. Hakem bağlantısı yalnızca kendi maçında, maç canlıyken skor girer.
- Webden gelen her veri masaüstüyle aynı doğrulamalardan geçer (varlık sınıfları + iş katmanı).
- Kullanıcı girdisi sayfada metin olarak basılır (HTML enjeksiyonu yok).
- Basit hız sınırı: aynı cihazdan art arda istekler sınırlanır.
- Kişisel veri tutulmaz (telefon, e-posta yok). Gemini çağrıları yalnızca masaüstü sürecinde yapılır.
- SQLite'a masaüstü ve web aynı anda yazar: kısa ömürlü bağlam nesneleri, WAL kipi, meşgul bekleme süresi.

## 9. Öncelik ve takvim

| Katman | İçerik |
|---|---|
| **Şart** | Yeni kabuk; veri modeli (branş, harita/olay, istatistik, oy, bağlantı anahtarı, başvuru); web sunucusu + takip sayfası + QR + tünel; masaüstünden canlı skor; taraftar tahmini + taraftarın MVP'si; kayıt ve davet akışı; istatistik ve krallıklar; AI duyuru; karşılama + örnek paketler; ana ekranların makyajı |
| **Güçlü ek** | Hakem QR'ı, emoji tepkileri, sahne modu, oran gösterimi, yayın bağlantısı |
| **Vakit kalırsa** | Tahmin ligi, AI skor tablosu okuma, AI turnuva sonu değerlendirmesi, Excel'e aktarma, CSV içe aktarma |

Taslak takvim: 27 Aralık akşam tasarım + plan + tasarım dili; 28 Aralık kabuk, veri modeli, web + takip sayfası, canlı skor;
29 Aralık kayıt/davet, taraftar etkileşimi, istatistik, AI duyuru; 30 Aralık örnek paketler, kalan makyaj, güçlü ekler,
diyagram ve rapor güncellemesi, kurulum dosyası, telefonlarla prova; 31 Aralık sunum.

## 10. Testler, belgeler, teslim

- Repoya test projesi eklenir: önceki 84 test + yeni kurallar (haritalardan skor, branş alanları, oy tekilliği, anahtar
  kapsamı, kadro sınırı, başvuru onayı, kayıttan fikstür, AI duyuru ayrıştırma ve uzunluk).
- Güncellenecek belgeler: ER, sınıf (branş ve olay hiyerarşileri, web katmanı), use-case (Kaptan, Oyuncu, Hakem, Takipçi
  aktörleri), canlı skor sequence diyagramı, kayıt akışı aktivite diyagramı, GANT; README; kurulum dosyası ve ekran görüntüleri.
- Rapor hocanın şablonuyla yazılır; yapay zekâ kullanım beyanı ve "bilinçli olarak kapsam dışı" bölümü içerir.

## 11. Tasarım sırasında verilen kararlar (Claude'un önerisi, Fırat kontrol edecek)

- **Tek takip bağlantısı:** Takip için kurulum başına tek bir anahtar vardır (organizatör yenileyebilir). Sayfa içinden
  turnuvalara ve maçlara geçilir; ana sayfadaki QR her zaman aynıdır. Tünel her açılışta yeni adres aldığı için QR
  adresle birlikte yeniden üretilir.
- **Eski turnuvalar:** Seri uzunluğu tanımlı değilse maç skoru bugünkü gibi doğrudan girilir; harita satırı zorunlu değildir.
- **"Kim kazanır?" oylaması:** maç canlıya geçince kapanır. Canlı başlatılmadan doğrudan sonuç girilirse sonuçla birlikte kapanır.
- **Taraftarın MVP'si oylaması:** maç bitince açılır ve açık kalır. Organizatörün resmi MVP'sinden bağımsızdır, yanında gösterilir.
- **Kontenjan:** Onaylanan takım sayısı turnuva formatının sınırını aşamaz (eleme 4/8/16). Fazlası onaylanamaz, başvuru bekler.
- **İsim kuralı:** Aynı oyunda aynı takım adı kuralı başvuru gönderilirken uyarı olarak, onayda kesin kural olarak uygulanır.
  Kadroda aynı nick iki kez olamaz.
- **Onaydan sonra kadro:** Onaylanan takımın kadrosu artık yalnızca organizatör tarafından değiştirilir.
- **Halı saha örnek paketi** lig formatındadır; beraberlik 1 puan, galibiyet 3 puan (bugünkü kural).

## 12. Geliştiriciye bırakılanlar

Web sunucusu ve QR kütüphanesi seçimi, port, yoklama aralığının tam değeri, anahtar biçimi, tablo ve sınıf adları,
cloudflared'in kurulumla mı gelip ilk kullanımda mı indirileceği, Fluent pencerenin sekmeli belgeleri nasıl taşıyacağı,
ekranların ayrıntıları (mockup onayından sonra).
