using System.Diagnostics;
using DevExpress.XtraBars.Alerter;
using Lobi.Business;
using Lobi.Business.Servisler;
using Lobi.UI.Formlar;

namespace Lobi.UI.Yardimcilar;

/// <summary>
/// Telefonlardan gelen başvuru, oyuncu ve maç olaylarını ekranın sağ altında kısa süre gösterir. Baloncuk odağı
/// almaz, yazılmakta olanı bölmez; tıklanınca ilgili ekran açılır.
/// </summary>
internal sealed class Bildirimler : IDisposable
{
    private readonly AnaForm _anaForm;
    private readonly BildirimServisi _servis = new();
    private readonly AlertControl _baloncuk = new()
    {
        AllowHtmlText = false, // takım adları ve nickler telefondan yazılır
        AutoFormDelay = 6000,
        FormMaxCount = 3,
        FormLocation = AlertFormLocation.BottomRight,
        ShowPinButton = false
    };

    public Bildirimler(AnaForm anaForm)
    {
        _anaForm = anaForm;
        _baloncuk.AlertClick += (_, e) =>
        {
            e.AlertForm.Close();
            if (e.Info.Tag is Bildirim bildirim)
                Islem.Guvenli(_anaForm, () => Ac(bildirim));
        };
    }

    /// <summary>Sahne modu açıkken true: baloncuklar projeksiyonun üstüne çıkmaz, açık olanlar kapanır.</summary>
    public bool Sessiz
    {
        get;
        set
        {
            field = value;
            if (!value)
                return;
            foreach (var form in _baloncuk.AlertFormList.ToList())
                form.Close();
        }
    }

    /// <summary>
    /// Değişikliği işler; arayüz iş parçacığında çağrılır. Bildirim gösterilememesi hiçbir işi durdurmaz.
    /// </summary>
    public void Isle(Degisiklik degisiklik)
    {
        try
        {
            // Sessizken de işlenir: sonradan aynı olay yeni sanılmasın.
            if (_servis.Isle(degisiklik) is { } bildirim && !Sessiz)
                _baloncuk.Show(_anaForm, new AlertInfo(bildirim.Baslik, bildirim.Metin) { Tag = bildirim });
        }
        catch (Exception hata)
        {
            Trace.TraceError($"Bildirim gösterilemedi: {hata}");
        }
    }

    public void Dispose() => _baloncuk.Dispose();

    private void Ac(Bildirim bildirim)
    {
        // Açık bir pencere (sonuç, turnuva) varken arkadaki ekran değiştirilmez.
        if (!_anaForm.CanFocus)
            return;
        if (bildirim.Hedef == BildirimHedefi.Mac)
            CanliMacFormu.Ac(_anaForm, bildirim.HedefId);
        else
            BasvurularFormu.Ac(_anaForm, bildirim.HedefId);
    }
}
