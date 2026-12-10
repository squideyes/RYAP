using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace RYAP.Web.Crew;

/// <summary>Checks a name and password against the roster.</summary>
internal sealed class CrewRoster(IOptionsMonitor<CrewOptions> options, IPasswordHasher<CrewMember> hasher)
{
    // Checked against when the name isn't on the roster, so a wrong name takes as long as a
    // wrong password and timing doesn't give names away.
    private static readonly CrewMember Nobody = new() { UserName = "", PasswordHash = DecoyHash() };

    public CrewMember? Verify(string? userName, string? password)
    {
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrEmpty(password))
            return null;

        var member = options.CurrentValue.Members.FirstOrDefault(m =>
            string.Equals(m.UserName, userName.Trim(), StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(m.PasswordHash));

        var candidate = member ?? Nobody;
        var result = hasher.VerifyHashedPassword(candidate, candidate.PasswordHash, password);

        return member is not null && result != PasswordVerificationResult.Failed ? member : null;
    }

    private static string DecoyHash() =>
        new PasswordHasher<CrewMember>().HashPassword(new CrewMember(), Guid.NewGuid().ToString("N"));
}
