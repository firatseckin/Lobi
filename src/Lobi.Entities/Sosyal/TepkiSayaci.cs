namespace Lobi.Entities;

/// <summary>Bir maçta bir emoji tepkisinin kaç kez gönderildiği.</summary>
public class TepkiSayaci
{
    /// <summary>Emoji metninin en fazla uzunluğu (UTF-16 birimi).</summary>
    public const int EmojiSiniri = 8;

    public int MacId { get; set; }

    public string Emoji { get; set; } = string.Empty;

    public int Adet { get; set; }
}
