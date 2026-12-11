namespace RYAP.Web.Notifications;

/// <summary>Reads the SMTP server out of a connection string like Aspire's <c>Endpoint=smtp://host:port</c>.</summary>
internal static class SmtpConnection
{
    public static Uri? Parse(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            return null;

        var endpoint = connectionString.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => part.Split('=', 2))
            .Where(pair => pair.Length == 2 && pair[0].Equals("Endpoint", StringComparison.OrdinalIgnoreCase))
            .Select(pair => pair[1])
            .FirstOrDefault() ?? connectionString;

        return Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) && uri.Scheme == "smtp" ? uri : null;
    }
}
