using Lobi.Business;
using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;

namespace Lobi.UI;

static class Program
{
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

        VeritabaniOzeti ozet;
        try
        {
            ozet = VeritabaniServisi.Hazirla();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(
                "Veritabanı hazırlanamadı, uygulama kapatılacak.\n\nAyrıntı: " + ex.Message,
                "Lobi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        var anaForm = new AnaForm();
        anaForm.VeritabaniDurumunuGoster(ozet);
        Application.Run(anaForm);
    }
}
