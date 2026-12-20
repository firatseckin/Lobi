using Lobi.Entities;
using DevExpress.XtraEditors;

namespace Lobi.UI.Yardimcilar;

/// <summary>Ekranlardaki işlemleri hata yakalayarak çalıştırır.</summary>
internal static class Islem
{
    /// <summary>
    /// Kural ihlallerini (DogrulamaHatasi) uyarı, beklenmeyen hataları hata mesajı olarak gösterir.
    /// </summary>
    public static void Guvenli(IWin32Window sahip, Action islem)
    {
        try
        {
            islem();
        }
        catch (DogrulamaHatasi ex)
        {
            XtraMessageBox.Show(sahip, ex.Message, "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(sahip, "Beklenmeyen bir hata oluştu:\n\n" + ex.Message, "Hata",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
