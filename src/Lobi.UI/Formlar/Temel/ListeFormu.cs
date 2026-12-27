using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using DevExpress.Utils.Svg;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace Lobi.UI.Formlar;

/// <summary>
/// Kayıt listeleyen ekranların ortak atası: üstte Yeni / Düzenle / Sil / Yenile butonları,
/// altında arama panelli DevExpress tablosu. Türeyen formlar yalnızca sütunlarını ve
/// Yukle / YeniKayit / SeciliyiDuzenle / SeciliyiSil metotlarını yazar.
/// </summary>
public class ListeFormu : XtraForm, IYenilenebilir
{
    public ListeFormu()
    {
        Size = new Size(1000, 640);

        Izgara = new GridControl { Dock = DockStyle.Fill };
        Gorunum = new GridView(Izgara);
        Izgara.MainView = Gorunum;

        Gorunum.OptionsBehavior.Editable = false;
        Gorunum.OptionsFind.AlwaysVisible = true;
        Gorunum.OptionsFind.FindNullPrompt = "Ara...";
        Gorunum.OptionsView.ShowGroupPanel = false;
        Gorunum.OptionsView.ShowIndicator = false;
        Gorunum.OptionsDetail.EnableMasterViewMode = false;
        Gorunum.OptionsSelection.EnableAppearanceFocusedCell = false;
        Gorunum.FocusRectStyle = DrawFocusRectStyle.RowFocus;

        Gorunum.DoubleClick += (_, _) =>
        {
            var vurus = Gorunum.CalcHitInfo(Izgara.PointToClient(MousePosition));
            if (vurus.InRow && Gorunum.IsDataRow(vurus.RowHandle))
                Guvenli(SatiraCiftTiklandi);
        };
        Gorunum.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete)
                Guvenli(SeciliyiSil);
            else if (e.KeyCode == Keys.Enter)
                Guvenli(SatiraCiftTiklandi);
        };

        _ustPanel = new PanelControl { Dock = DockStyle.Top, Height = 52, BorderStyle = BorderStyles.NoBorder };
        BtnYeni = ButonEkle("Yeni", Simgeler.Ekle, YeniKayit);
        BtnDuzenle = ButonEkle("Düzenle", Simgeler.Duzenle, SeciliyiDuzenle);
        BtnSil = ButonEkle("Sil", Simgeler.Sil, SeciliyiSil);
        BtnYenile = ButonEkle("Yenile", Simgeler.Yenile, VerileriYenile);

        // Sıra önemli: önce Fill, sonra Top eklenir ki üst panel tablonun üstüne yerleşsin.
        Controls.Add(Izgara);
        Controls.Add(_ustPanel);

        Load += (_, _) => Guvenli(VerileriYenile);
    }

    private readonly PanelControl _ustPanel;
    private int _sonrakiButonX = 8;

    protected GridControl Izgara { get; }

    protected GridView Gorunum { get; }

    protected SimpleButton BtnYeni { get; }

    protected SimpleButton BtnDuzenle { get; }

    protected SimpleButton BtnSil { get; }

    protected SimpleButton BtnYenile { get; }

    /// <summary>Verileri yeniden yükler, seçili kaydı korur.</summary>
    public void VerileriYenile()
    {
        int? seciliId = (Gorunum.GetFocusedRow() as BaseEntity)?.Id;
        int ustSatir = Gorunum.TopRowIndex;

        Yukle();
        Gorunum.ExpandAllGroups();

        if (seciliId is int id)
            KaydaOdaklan(id);
        Gorunum.TopRowIndex = ustSatir; // telefondan gelen değişiklik kullanıcının baktığı yeri kaydırmasın
    }

    protected virtual void Yukle()
    {
    }

    protected virtual void YeniKayit()
    {
    }

    protected virtual void SeciliyiDuzenle()
    {
    }

    protected virtual void SeciliyiSil()
    {
    }

    /// <summary>Satıra çift tıklanınca ya da Enter'a basılınca çalışır; varsayılanı düzenlemedir.</summary>
    protected virtual void SatiraCiftTiklandi() => SeciliyiDuzenle();

    /// <summary>Odaktaki satırın kaydı; grup satırı ya da boş tabloda kullanıcıyı uyarıp null döner.</summary>
    protected T? SeciliKayit<T>() where T : class
    {
        if (Gorunum.GetFocusedRow() is T kayit)
            return kayit;

        XtraMessageBox.Show(this, "Önce listeden bir kayıt seçin.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        return null;
    }

    protected void KaydaOdaklan(int id)
    {
        for (int i = 0; i < Gorunum.DataRowCount; i++)
        {
            if ((Gorunum.GetRow(i) as BaseEntity)?.Id == id)
            {
                Gorunum.FocusedRowHandle = i;
                Gorunum.MakeRowVisible(i);
                return;
            }
        }
    }

    protected bool Onayla(string mesaj) =>
        XtraMessageBox.Show(this, mesaj, "Onay", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

    /// <summary>Ana forma ve açık diğer ekranlara veri değiştiğini haber verir.</summary>
    protected void VeriDegistiBildir() => VeriOlaylari.Bildir(this);

    /// <summary>
    /// Bir işlemi çalıştırır; kural ihlallerini uyarı, beklenmeyen hataları hata mesajı olarak gösterir.
    /// </summary>
    protected void Guvenli(Action islem)
    {
        try
        {
            islem();
        }
        catch (DogrulamaHatasi ex)
        {
            XtraMessageBox.Show(this, ex.Message, "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(this, "Beklenmeyen bir hata oluştu:\n\n" + ex.Message, "Hata",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>Bu ekranda gerekmeyen bir butonu kaldırır, kalanları sola kaydırır.</summary>
    protected void ButonuKaldir(SimpleButton buton)
    {
        _ustPanel.Controls.Remove(buton);
        _sonrakiButonX = 8;
        foreach (var kalan in _ustPanel.Controls.OfType<SimpleButton>().OrderBy(b => b.Left))
        {
            kalan.Left = _sonrakiButonX;
            _sonrakiButonX += kalan.Width + 8;
        }
    }

    /// <summary>Üst panele, öncekilerin sağına bir buton ekler.</summary>
    protected SimpleButton ButonEkle(string yazi, string simge, Action islem) =>
        ButonEkle(yazi, Simgeler.Getir(simge), islem);

    protected SimpleButton ButonEkle(string yazi, SvgImage? simge, Action islem)
    {
        var buton = new SimpleButton
        {
            Text = yazi,
            Location = new Point(_sonrakiButonX, 10),
            Size = new Size(110, 32)
        };
        buton.ImageOptions.SvgImage = simge;
        buton.ImageOptions.SvgImageSize = new Size(16, 16);
        buton.Width = Math.Max(buton.Width, buton.CalcBestSize().Width + 28); // simgesi sonradan verilen düğmeye de yer kalsın
        buton.Click += (_, _) => Guvenli(islem);
        _ustPanel.Controls.Add(buton);
        _sonrakiButonX += buton.Width + 8;
        return buton;
    }
}
