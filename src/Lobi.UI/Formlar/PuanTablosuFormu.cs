using Lobi.Business.Servisler;
using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace Lobi.UI.Formlar;

/// <summary>Seçilen lig turnuvasının puan tablosu. Başka bir ekranda sonuç girilince kendini günceller.</summary>
public class PuanTablosuFormu : XtraForm, IYenilenebilir
{
    private readonly TurnuvaServisi _turnuvaServisi = new();
    private readonly MacServisi _macServisi = new();
    private readonly LookUpEdit _lkpTurnuva = new();
    private readonly LabelControl _lblBilgi = new() { AllowHtmlString = true };
    private readonly PuanTablosuIzgarasi _tablo = new(28) { Dock = DockStyle.Fill };
    private bool _yukleniyor;

    public PuanTablosuFormu()
    {
        Text = "Puan Tablosu";
        Size = new Size(900, 600);

        _lkpTurnuva.Properties.DisplayMember = "Ad";
        _lkpTurnuva.Properties.ValueMember = "Id";
        _lkpTurnuva.Properties.Columns.Add(new LookUpColumnInfo("Ad", "Turnuva"));
        _lkpTurnuva.Properties.Columns.Add(new LookUpColumnInfo("Oyun", "Oyun"));
        _lkpTurnuva.Properties.Columns.Add(new LookUpColumnInfo("Durum", "Durum"));
        _lkpTurnuva.Properties.NullText = "Lig turnuvası seçin";
        _lkpTurnuva.Location = new Point(84, 14);
        _lkpTurnuva.Width = 340;
        _lkpTurnuva.EditValueChanged += (_, _) =>
        {
            if (!_yukleniyor)
                Islem.Guvenli(this, TabloyuYukle);
        };

        var etiket = new LabelControl { Text = "Turnuva", Location = new Point(14, 17) };
        _lblBilgi.Location = new Point(440, 17);

        var ust = new PanelControl { Dock = DockStyle.Top, Height = 66, BorderStyle = BorderStyles.NoBorder };
        ust.Controls.Add(etiket);
        ust.Controls.Add(_lkpTurnuva);
        ust.Controls.Add(_lblBilgi);

        Controls.Add(_tablo);
        _tablo.TakimCiftTiklandi += (_, takimId) => TakimProfiliFormu.Ac(ParentForm, takimId);
        Controls.Add(ust);

        Load += (_, _) => Islem.Guvenli(this, VerileriYenile);
    }

    public void VerileriYenile()
    {
        var ligler = _turnuvaServisi.Listele()
            .OfType<LigTurnuvasi>()
            .Select(t => new { t.Id, t.Ad, Oyun = t.Oyun.Ad, Durum = Metinler.Durum(t.Durum) })
            .ToList();

        _yukleniyor = true;
        try
        {
            var secili = _lkpTurnuva.EditValue as int?;
            _lkpTurnuva.Properties.DataSource = ligler;
            _lkpTurnuva.EditValue = ligler.Any(l => l.Id == secili) ? secili : ligler.FirstOrDefault()?.Id;
        }
        finally
        {
            _yukleniyor = false;
        }

        TabloyuYukle();
    }

    private void TabloyuYukle()
    {
        if (_lkpTurnuva.EditValue is not int turnuvaId)
        {
            _tablo.DataSource = null;
            _lblBilgi.Text = "Henüz lig turnuvası yok. Turnuvalar ekranından oluşturabilirsiniz.";
            return;
        }

        var turnuva = _turnuvaServisi.DetayGetir(turnuvaId);
        if (turnuva is null)
        {
            VerileriYenile();
            return;
        }

        var puanDurumu = _macServisi.PuanDurumu(turnuvaId);
        _tablo.Goster(puanDurumu);

        int oynanan = turnuva.Maclar.Count(m => m.Durum == MacDurumu.Oynandi);
        var sampiyon = MacServisi.Sampiyon(turnuva, puanDurumu);
        if (turnuva.Maclar.Count == 0)
        {
            _lblBilgi.Text = $"{turnuva.FormatAdi}  •  Kayıtlar sürüyor, fikstür kayıtlar kapanınca oluşur";
            return;
        }

        _lblBilgi.Text = $"{turnuva.FormatAdi}  •  Oynanan maç: {oynanan} / {turnuva.Maclar.Count}" +
            (sampiyon is null
                ? "  •  " + (puanDurumu.FirstOrDefault(s => s.Oynanan > 0) is { } lider ? $"Lider: <b>{ProfilBilesenleri.Html(lider.TakimAdi)}</b>" : "Henüz maç oynanmadı")
                : $"  •  <color=255,193,7><b>Şampiyon: {ProfilBilesenleri.Html(sampiyon.Ad)}</b></color>");
    }
}
