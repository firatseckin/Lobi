namespace Lobi.Entities;

/// <summary>Bir takımın oyuncusu.</summary>
public class Oyuncu : BaseEntity
{
    private string _nick = string.Empty;
    private string? _rol;

    public string Nick
    {
        get => _nick;
        set => _nick = Dogrula.BosOlamaz(value, "Nick", 30);
    }

    /// <summary>Oyundaki rolü (LoL için Üst, Orman, Orta, Nişancı, Destek); boş bırakılabilir.</summary>
    public string? Rol
    {
        get => _rol;
        set => _rol = string.IsNullOrWhiteSpace(value) ? null : Dogrula.BosOlamaz(value, "Rol", 20);
    }

    public int TakimId { get; set; }

    public Takim Takim { get; set; } = null!;

    public override string ToString() => Nick;
}
