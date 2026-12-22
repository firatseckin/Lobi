namespace Lobi.UI.Yardimcilar;

/// <summary>Çizilen bir maç kutusu; çift tıklamada hangi maça tıklandığını bulmak için.</summary>
public sealed record AgacKutusu(Rectangle Alan, int? MacId);
