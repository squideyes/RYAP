namespace RYAP.Web.Crew;

/// <summary>
/// The crew roster: the only people who can sign in, to edit and approve jokes. There's no
/// sign-up; members are listed in configuration (app secrets in production), each with a
/// password hash from <c>dotnet RYAP.Web.dll crew hash</c>.
/// </summary>
internal sealed class CrewOptions
{
    public const string Section = "Crew";

    public List<CrewMember> Members { get; } = [];
}

internal sealed class CrewMember
{
    public string UserName { get; set; } = "";

    /// <summary>How the crew pages greet them; their user name when left out.</summary>
    public string? DisplayName { get; set; }

    public string PasswordHash { get; set; } = "";

    public string Greeting => string.IsNullOrWhiteSpace(DisplayName) ? UserName : DisplayName;
}
