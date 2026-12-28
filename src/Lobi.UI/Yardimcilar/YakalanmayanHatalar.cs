using DevExpress.XtraEditors;
using Lobi.Business;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Hiçbir ekranın yakalamadığı hata Windows'un İngilizce hata penceresini açmasın ya da uygulamayı sessizce
/// kapatmasın: günlüğe yazılır, kullanıcıya kısa bir Türkçe mesaj gösterilir.
/// </summary>
internal static class YakalanmayanHatalar
{
    /// <summary>Kendini yineleyen bir hata (zamanlayıcı, çizim) arka arkaya pencere açmasın.</summary>
    private static readonly TimeSpan MesajAraligi = TimeSpan.FromSeconds(10);

    private static bool _gosteriliyor;
    private static DateTime _sonMesaj = DateTime.MinValue;

    /// <summary>İlk pencere oluşmadan önce bir kez çağrılır.</summary>
    /// <param name="sahne">Sahne modu açık mı; projeksiyona hata penceresi çıkmaz, yalnızca günlüğe yazılır.</param>
    public static void Dinle(Func<bool> sahne)
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            bool yazildi = HataGunlugu.Yaz("Arayüz", e.Exception);
            if (!sahne())
                MesajGoster(yazildi);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            HataGunlugu.Yaz("Arka plan", e.ExceptionObject);
            if (e.IsTerminating)
            {
                MessageBox.Show("Beklenmeyen bir hata yüzünden Lobi kapanıyor. Kaydedilmiş veriler duruyor; uygulamayı yeniden aç.",
                    "Lobi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            HataGunlugu.Yaz("Görev", e.Exception);
            e.SetObserved();
        };
    }

    private static void MesajGoster(bool yazildi)
    {
        if (_gosteriliyor || DateTime.UtcNow - _sonMesaj < MesajAraligi)
            return;

        _gosteriliyor = true;
        try
        {
            XtraMessageBox.Show(
                "Beklenmeyen bir hata oluştu. Lobi çalışmayı sürdürüyor; son yaptığın işlemi kontrol et."
                + (yazildi ? $"\n\nAyrıntı: {HataGunlugu.DosyaYolu}" : string.Empty),
                "Lobi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _gosteriliyor = false;
            _sonMesaj = DateTime.UtcNow;
        }
    }
}
