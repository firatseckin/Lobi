using System.Diagnostics;
using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using DevExpress.XtraSplashScreen;
using Lobi.Business;
using Lobi.UI.Yardimcilar;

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

        // Varsayılan tema: WXI - Darkness (koyu, e-spor havasına uygun).
        // Kullanıcı Ribbon'daki "Görünüm" sekmesinden temayı değiştirebilir.
        UserLookAndFeel.Default.SetSkinStyle(SkinStyle.WXI, SkinSvgPalette.WXI.Darkness);

        var sure = Stopwatch.StartNew();
        AcilisEkraniniGoster();

        VeritabaniOzeti ozet;
        try
        {
            ozet = VeritabaniServisi.Hazirla();
        }
        catch (Exception ex)
        {
            SplashScreenManager.CloseForm(false);
            XtraMessageBox.Show(
                "Veritabanı hazırlanamadı, uygulama kapatılacak.\n\nAyrıntı: " + ex.Message,
                "Lobi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        var anaForm = new AnaForm();
        anaForm.VeritabaniDurumunuGoster(ozet);
        anaForm.Shown += (_, _) =>
        {
            int kalan = AcilisEkraniEnAzMs - (int)sure.ElapsedMilliseconds;
            if (kalan > 0)
                Thread.Sleep(kalan); // açılış ekranı kendi iş parçacığında çalıştığı için animasyon durmaz
            SplashScreenManager.CloseForm(false);
            anaForm.Activate();
        };
        Application.Run(anaForm);
    }

    /// <summary>DevExpress'in Fluent açılış ekranı: logo, ad ve yükleniyor animasyonu.</summary>
    private static void AcilisEkraniniGoster()
    {
        var secenekler = new FluentSplashScreenOptions
        {
            Title = "Lobi",
            Subtitle = "E-Spor Turnuva Yönetim Sistemi",
            LeftFooter = "Fırat Seçkin  •  Nesne Tabanlı Programlama  •  2026",
            RightFooter = "Başlatılıyor...",
            LoadingIndicatorType = FluentLoadingIndicatorType.Dots,
            OpacityColor = Color.FromArgb(28, 22, 58),
            Opacity = 220
        };
        secenekler.AppearanceTitle.Font = new Font("Segoe UI Semibold", 34f);
        secenekler.AppearanceSubtitle.Font = new Font("Segoe UI", 13f);
        secenekler.LogoImageOptions.Image = Gorseller.KucukLogo;

        SplashScreenManager.ShowFluentSplashScreen(secenekler, null, null, true, true);
    }
}
