using Microsoft.AspNetCore.Identity;
using RYAP.Web.Crew;

namespace RYAP.Web.Admin;

/// <summary>
/// Makes a password hash for the crew roster, reading the password from standard input so it
/// stays out of the shell's history: <c>dotnet RYAP.Web.dll crew hash</c>.
/// </summary>
internal static class CrewCommand
{
    private const string Verb = "crew";

    public static bool Matches(string[] args) =>
        args.Length > 0 && string.Equals(args[0], Verb, StringComparison.OrdinalIgnoreCase);

    public static async Task<int> RunAsync(string[] args, TextReader input, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);

        if (args.Length != 2 || !string.Equals(args[1], "hash", StringComparison.OrdinalIgnoreCase))
        {
            await output.WriteLineAsync("Usage: RYAP.Web crew hash   (then type the password and press Enter)");
            return 2;
        }

        var password = await input.ReadLineAsync();

        if (string.IsNullOrEmpty(password))
        {
            await output.WriteLineAsync("No password given.");
            return 1;
        }

        await output.WriteLineAsync(new PasswordHasher<CrewMember>().HashPassword(new CrewMember(), password));
        return 0;
    }
}
