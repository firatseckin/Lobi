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

    /// <summary>
    ///  Uygulamanın giriş noktası.
    /// </summary>
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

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
            form.ShowDialog();
        }

        var anaForm = new AnaForm();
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
            WebYayini.Ortak.Kapat();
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
