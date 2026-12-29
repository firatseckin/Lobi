using Lobi.Entities;
using Lobi.UI.Yardimcilar;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraLayout;

namespace Lobi.UI.Formlar;

/// <summary>
/// Ekleme/düzenleme pencerelerinin ortak atası: alanlar LayoutControl'de alt alta dizilir,
/// altta Kaydet ve İptal butonları durur. Kayıt sırasında bir kural ihlal edilirse
/// hata mesajı ilgili alanın yanında gösterilir.
/// </summary>
public class DuzenlemeFormu : XtraForm
{
    private readonly Dictionary<string, BaseEdit> _alanlar = new(StringComparer.OrdinalIgnoreCase);

    public DuzenlemeFormu()
    {
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = LogicalToDeviceUnits(new Size(480, 240));

        Yerlesim = new LayoutControl { Dock = DockStyle.Fill };
        Yerlesim.Root.GroupBordersVisible = false;

        var altPanel = new PanelControl { Dock = DockStyle.Bottom, Height = 56, BorderStyle = BorderStyles.NoBorder };
        var kaydet = new SimpleButton { Text = "Kaydet", Size = new Size(110, 34) };
        kaydet.ImageOptions.SvgImage = Simgeler.Getir(Simgeler.Onayla);
        kaydet.ImageOptions.SvgImageSize = new Size(16, 16);
        var iptal = new SimpleButton { Text = "İptal", Size = new Size(110, 34), DialogResult = DialogResult.Cancel };
        altPanel.Controls.Add(kaydet);
        altPanel.Controls.Add(iptal);
        altPanel.Resize += (_, _) =>
        {
            iptal.Location = new Point(altPanel.Width - iptal.Width - 12, 11);
            kaydet.Location = new Point(iptal.Left - kaydet.Width - 8, 11);
        };

        kaydet.Click += (_, _) => KaydetTiklandi();
        AcceptButton = kaydet;
        CancelButton = iptal;

        Controls.Add(Yerlesim);
        Controls.Add(altPanel);
    }

    protected LayoutControl Yerlesim { get; }

    /// <summary>
    /// Forma etiketli bir alan ekler. hataAnahtarlari, DogrulamaHatasi.Alan değerlerinden
    /// hangilerinin bu alana ait olduğunu söyler (örn. "Ad", "Takım adı").
    /// </summary>
    protected LayoutControlItem AlanEkle(string etiket, BaseEdit editor, params string[] hataAnahtarlari)
    {
        var oge = Yerlesim.Root.AddItem(etiket, editor);
        _alanlar[etiket] = editor;
        foreach (var anahtar in hataAnahtarlari)
            _alanlar[anahtar] = editor;
        return oge;
    }

    /// <summary>Alanları alt alta dizmek yerine yerleşimini kendisi yapan pencereler için: içerik LayoutControl'ün yerini alır.</summary>
    protected void IcerikKoy(Control icerik)
    {
        Yerlesim.Visible = false;
        icerik.Dock = DockStyle.Fill;
        Controls.Add(icerik);
        icerik.BringToFront();
    }

    /// <summary>Kendi yerleşimindeki bir alanı, hangi kural hatalarının onun yanında gösterileceğiyle kaydeder.</summary>
    protected void HataAlani(BaseEdit editor, params string[] hataAnahtarlari)
    {
        foreach (var anahtar in hataAnahtarlari)
            _alanlar[anahtar] = editor;
    }

    /// <summary>
    /// Alanlardan varlığı oluşturup servise kaydeder. Kural ihlalinde DogrulamaHatasi, kullanıcı bir onay
    /// sorusunda vazgeçerse OperationCanceledException fırlatır (pencere açık kalır).
    /// </summary>
    protected virtual void Kaydet()
    {
    }

    private void KaydetTiklandi()
    {
        foreach (var editor in _alanlar.Values)
            editor.ErrorText = string.Empty;

        try
        {
            Kaydet();
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (OperationCanceledException)
        {
            // Kullanıcı kaydetmekten vazgeçti; düzeltmeye devam eder.
        }
        catch (DogrulamaHatasi ex)
        {
            if (ex.Alan is not null && _alanlar.TryGetValue(ex.Alan, out var editor))
            {
                editor.ErrorText = ex.Message;
                editor.Focus();
            }
            else
            {
                XtraMessageBox.Show(this, ex.Message, "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(this, "Kaydedilemedi:\n\n" + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
