using System.Runtime.InteropServices;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Sunum sürerken bilgisayarın uyumasını ve ekranın kararmasını önler. Windows isteği çağıran iş parçacığına
/// yazar ve o bitince siler; bu yüzden yalnızca arayüz iş parçacığından çağrılır.
/// </summary>
internal static class UykuEngeli
{
    [Flags]
    private enum Durum : uint
    {
        Sistem = 0x1,
        Ekran = 0x2,
        Surekli = 0x80000000
    }

    private static Durum _son = Durum.Surekli;

    /// <param name="ekran">Ekran açık kalsın (sahne modu).</param>
    /// <param name="sistem">Bilgisayar uyumasın (telefonlar bağlanabiliyor).</param>
    public static void Ayarla(bool ekran, bool sistem)
    {
        var istenen = Durum.Surekli
            | (ekran ? Durum.Ekran | Durum.Sistem : 0)
            | (sistem ? Durum.Sistem : 0);
        if (istenen != _son && SetThreadExecutionState(istenen) != 0)
            _son = istenen;
    }

    public static void Kaldir() => Ayarla(ekran: false, sistem: false);

    [DllImport("kernel32.dll")]
    private static extern Durum SetThreadExecutionState(Durum durum);
}

/// <summary>Lobi ikinci kez açılmak istenince ilk pencereyi öne getirme.</summary>
internal static class PencereOneGetirme
{
    private const int GeriYukle = 9; // SW_RESTORE
    private const int HerhangiBirSurec = -1; // ASFW_ANY

    /// <summary>
    /// Windows yalnızca kullanıcının az önce başlattığı sürece öne geçme hakkı verir; ikinci kopya bu hakkı
    /// haber vermeden önce ilkine devreder.
    /// </summary>
    public static void HakkiDevret() => AllowSetForegroundWindow(HerhangiBirSurec);

    /// <summary>Pencereyi (üstünde açık bir iletişim kutusu ya da sahne varsa onu) öne getirir.</summary>
    public static void OneGetir(Form form)
    {
        if (form.WindowState == FormWindowState.Minimized)
            ShowWindow(form.Handle, GeriYukle);
        IntPtr ust = GetLastActivePopup(form.Handle);
        SetForegroundWindow(IsWindowVisible(ust) ? ust : form.Handle);
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int surec);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr pencere);

    [DllImport("user32.dll")]
    private static extern IntPtr GetLastActivePopup(IntPtr pencere);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr pencere);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr pencere, int komut);
}
