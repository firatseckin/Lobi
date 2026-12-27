using Lobi.Business.YapayZeka;

namespace Lobi.Testler;

public class AyarTestleri
{
    [Fact]
    public void GeciciAyarYolu_KaydetVeYukle_GeciciDosyayiKullanir()
    {
        var klasor = Directory.CreateTempSubdirectory("lobi-test-").FullName;
        var yol = Path.Combine(klasor, "ayarlar.json");
        var oncekiYol = YapayZekaAyarlari.VarsayilanDosyaYolu;
        try
        {
            using (YapayZekaAyarlari.Gecici(yol))
            {
                // Geçersiz kılma çalışmıyorsa gerçek ayar dosyasının üzerine yazmadan dur.
                Assert.Equal(yol, YapayZekaAyarlari.VarsayilanDosyaYolu);

                new YapayZekaAyarlari { ApiAnahtari = "sahte-anahtar", Model = "sahte-model" }.Kaydet();

                Assert.True(File.Exists(yol));
                var okunan = YapayZekaAyarlari.Yukle();
                Assert.Equal("sahte-anahtar", okunan.ApiAnahtari);
                Assert.Equal("sahte-model", okunan.Model);
            }

            Assert.Equal(oncekiYol, YapayZekaAyarlari.VarsayilanDosyaYolu);
        }
        finally
        {
            Directory.Delete(klasor, recursive: true);
        }
    }
}
