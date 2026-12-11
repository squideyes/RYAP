using System.ComponentModel.DataAnnotations;

namespace RYAP.Core;

/// <summary>
/// A message to the crew from the Contact sheet. Mutable so an EditForm can bind to it;
/// the same limits are enforced server-side by <see cref="ContactMessageValidator"/>.
/// </summary>
public sealed class ContactMessage
{
    public const int NameMin = 2;
    public const int NameMax = 50;
    public const int EmailMax = 254;
    public const int MessageMin = 10;
    public const int MessageMax = 2000;

    [Required(ErrorMessage = "Who be ye?")]
    [StringLength(NameMax, MinimumLength = NameMin, ErrorMessage = "Yer name should run 2 to 50 characters.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "We'll be needin' an address to write back to.")]
    [EmailAddress(ErrorMessage = "That email address looks shipwrecked.")]
    [StringLength(EmailMax)]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Say somethin', matey.")]
    [StringLength(MessageMax, MinimumLength = MessageMin, ErrorMessage = "Yer message should run 10 to 2,000 characters.")]
    public string Message { get; set; } = "";

    /// <summary>Honeypot: hidden from people, so anything typed here came from a bot.</summary>
    public string? Website { get; set; }
}
