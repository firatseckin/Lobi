using System.Diagnostics;
using Lobi.Business.YapayZeka;

namespace Lobi.Business;

/// <summary>
/// Hiçbir ekranın yakalamadığı hataların yazıldığı dosya; ayar dosyasının yanında durur. Kendisi hata vermez.
/// </summary>
public static class HataGunlugu
{
    /// <summary>Dosya bunu aşınca ".eski" adıyla kenara alınır; yinelenen bir hata diski doldurmaz.</summary>
    private const long BoyutSiniri = 512 * 1024;

    private static readonly object Kilit = new();

    public static string DosyaYolu =>
        Path.Combine(Path.GetDirectoryName(YapayZekaAyarlari.VarsayilanDosyaYolu)!, "hatalar.log");

    /// <summary>Hatayı ekler; yazılamadıysa false döner.</summary>
    public static bool Yaz(string kaynak, object? hata)
    {
        string kayit = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{kaynak}] {hata}{Environment.NewLine}{Environment.NewLine}";
        Trace.TraceError(kayit);
        try
        {
            lock (Kilit)
            {
                string yol = DosyaYolu;
                Directory.CreateDirectory(Path.GetDirectoryName(yol)!);
                if (new FileInfo(yol) is { Exists: true, Length: > BoyutSiniri })
                    File.Move(yol, yol + ".eski", overwrite: true);
                File.AppendAllText(yol, kayit);
            }

            return true;
        }
        catch (Exception yazilamadi) when (yazilamadi is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
