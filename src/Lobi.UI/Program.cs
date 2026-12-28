using System.Diagnostics;
using DevExpress.XtraEditors;
using DevExpress.XtraSplashScreen;
using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.UI.Formlar;
using Lobi.UI.Yardimcilar;
using Lobi.Web;

namespace Lobi.UI;

static class Program
{
    /// <summary>Açılış ekranının en az görünme süresi; çok hızlı açılışta ekran göz kırpar gibi kaybolmasın.</summary>
    private const int AcilisEkraniEnAzMs = 1200;

    /// <summary>Şu an açık olan ana pencere (karşılama ekranı ya da kabuk).</summary>
    private static volatile Form? _pencere;

    /// <summary>
    ///  Uygulamanın giriş noktası.
    /// </summary>
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        YakalanmayanHatalar.Dinle(sahne: () => _pencere is AnaForm { SahneAcik: true });

        // Aynı veritabanıyla ikinci bir Lobi açılmaz; açık olan öne gelir.
        PencereOneGetirme.HakkiDevret();
        using var kopya = TekKopya.Al();
        if (kopya is null)
            return;
        kopya.CagrilincaYap(PencereyiOneGetir);

        // Koyu tema birincildir; kullanıcı Ayarlar ekranından değiştirebilir.
        Tema.Hazirla();

        var sure = Stopwatch.StartNew();
        AcilisEkraniniGoster();

        void AcilisEkraniniKapat()
        {
            int kalan = AcilisEkraniEnAzMs - (int)sure.ElapsedMilliseconds;
            if (kalan > 0)
                Thread.Sleep(kalan); // açılış ekranı kendi iş parçacığında çalıştığı için animasyon durmaz
            SplashScreenManager.CloseForm(false);
        }

        bool karsilama;
        try
        {
            VeritabaniServisi.Hazirla();
            karsilama = new OrnekVeriServisi().KarsilamaGerekliMi();
        }
        catch (Exception ex)
        {
            SplashScreenManager.CloseForm(false);
            XtraMessageBox.Show(
                "Veritabanı hazırlanamadı, uygulama kapatılacak.\n\nAyrıntı: " + ex.Message,
                "Lobi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        // Ana pencere seçimden sonra kurulur; böylece ana sayfa doğrudan yüklenen örnekle açılır.
        if (karsilama)
        {
            AcilisEkraniniKapat();
            using var form = new KarsilamaFormu();
            _pencere = form;
            form.ShowDialog();
        }

        var anaForm = new AnaForm();
        _pencere = anaForm;
        anaForm.Shown += (_, _) =>
        {
            AcilisEkraniniKapat();
            anaForm.Activate();
        };
        try
        {
            Application.Run(anaForm);
        }
        finally
        {
            UykuEngeli.Kaldir();
            // Sunucu birkaç saniye kapanabilir; o sırada yeniden açılan Lobi "zaten açık" sayılmasın.
            kopya.Dispose();
            WebYayini.Ortak.Kapat();
        }
    }

    /// <summary>Lobi ikinci kez açılmak istenince arka plandan çağrılır.</summary>
    private static void PencereyiOneGetir()
    {
        try
        {
            if (_pencere is { IsHandleCreated: true } pencere)
                pencere.BeginInvoke(() => PencereOneGetirme.OneGetir(pencere));
        }
        catch (InvalidOperationException)
        {
            // Pencere bu arada kapandı.
        }
    }

    /// <summary>DevExpress'in Fluent açılış ekranı: logo, ad ve yükleniyor animasyonu.</summary>
    private static void AcilisEkraniniGoster()
    {
        var secenekler = new FluentSplashScreenOptions
        {
            Title = "Lobi",
            Subtitle = "Turnuva Yönetim Sistemi",
            LeftFooter = "Fırat Seçkin  •  Nesne Tabanlı Programlama  •  2026",
            RightFooter = "Başlatılıyor...",
            LoadingIndicatorType = FluentLoadingIndicatorType.Dots,
            OpacityColor = TasarimRenkleri.Koyu.Zemin,
            Opacity = 230
        };
        secenekler.AppearanceTitle.Font = Tema.BaslikYazisi(34f);
        secenekler.AppearanceSubtitle.Font = new Font("Segoe UI", 13f);
        secenekler.LogoImageOptions.Image = Gorseller.KucukLogo;

        SplashScreenManager.ShowFluentSplashScreen(secenekler, null, null, true, true);
    }
}
