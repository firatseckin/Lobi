using System.Drawing;
using QRCoder;

namespace Lobi.UI.Yardimcilar;

/// <summary>Telefonla okutulacak bağlantının karekodu.</summary>
public static class QrUretici
{
    /// <summary>
    /// <paramref name="metin"/>in kare QR resmi: beyaz zemin, siyah kareler. Kareler bulanmasın diye tam piksele
    /// oturtulur; artan pay kenar boşluğuna eklenir. Resmi kapatmak (Dispose) çağırana aittir.
    /// </summary>
    public static Bitmap Uret(string metin, int pikselBoyutu)
    {
        using var uretici = new QRCodeGenerator();
        using var veri = uretici.CreateQrCode(metin, QRCodeGenerator.ECCLevel.M);
        // Matris, standardın istediği 4 karelik boş kenarı da içerir.
        var kareler = veri.ModuleMatrix;
        int kare = pikselBoyutu / kareler.Count;
        if (kare < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(pikselBoyutu),
                $"Karekod için en az {kareler.Count} piksel gerekir.");
        }

        var resim = new Bitmap(pikselBoyutu, pikselBoyutu);
        using var cizim = Graphics.FromImage(resim);
        cizim.Clear(Color.White);
        int bosluk = (pikselBoyutu - kare * kareler.Count) / 2;
        for (int satir = 0; satir < kareler.Count; satir++)
        {
            for (int sutun = 0; sutun < kareler.Count; sutun++)
            {
                if (kareler[satir][sutun])
                    cizim.FillRectangle(Brushes.Black, bosluk + sutun * kare, bosluk + satir * kare, kare, kare);
            }
        }

        return resim;
    }
}
