namespace Lobi.Entities;

/// <summary>
/// Tüm varlıkların ortak atası. Kimlik (Id) ve kayıt tarihi burada tutulur;
/// Oyun, Takım, Oyuncu, Turnuva ve Maç bu sınıftan türer (kalıtım).
/// </summary>
public abstract class BaseEntity
{
    public int Id { get; set; }

    public DateTime OlusturmaTarihi { get; set; } = DateTime.Now;
}
