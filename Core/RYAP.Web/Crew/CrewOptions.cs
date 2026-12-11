using System.Net.Mail;

namespace RYAP.Web.Crew;

/// <summary>
/// The crew roster: the only people who can sign in, to edit and approve jokes. There's no
/// sign-up; members are listed in configuration (app secrets in production), each signing in
/// with their email address and a password hash from <c>dotnet RYAP.Web.dll crew hash</c>.
/// New jokes and Contact page messages go to every member's address.
/// </summary>
internal sealed class CrewOptions
{
    public const string Section = "Crew";

    public List<CrewMember> Members { get; } = [];

    /// <summary>Where the crew's emails go: each member whose user name is an email address.</summary>
    public IReadOnlyList<string> Addresses() =>
        [.. Members
            .Select(m => m.UserName.Trim())
            .Where(name => MailAddress.TryCreate(name, out var address) && address.Address == name)
            .Distinct(StringComparer.OrdinalIgnoreCase)];
}

internal sealed class CrewMember
{
    /// <summary>The member's email address, which they sign in with.</summary>
    public string UserName { get; set; } = "";

    /// <summary>How the crew pages greet them; their user name when left out.</summary>
    public string? DisplayName { get; set; }

    public string PasswordHash { get; set; } = "";

    public string Greeting => string.IsNullOrWhiteSpace(DisplayName) ? UserName : DisplayName;
}
