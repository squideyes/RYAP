using Microsoft.Data.Sqlite;

namespace RYAP.Web;

internal static class DatabasePath
{
    /// <summary>
    /// Anchors a relative SQLite file to the content root (not the working directory)
    /// and makes sure its folder exists.
    /// </summary>
    public static string Resolve(string? connectionString, string contentRoot)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("ConnectionStrings:ryap is not set.");

        var builder = new SqliteConnectionStringBuilder(connectionString);

        if (builder.DataSource is { Length: > 0 } file && file != ":memory:" && builder.Mode != SqliteOpenMode.Memory)
        {
            if (!Path.IsPathRooted(file))
                builder.DataSource = Path.GetFullPath(Path.Combine(contentRoot, file));

            Directory.CreateDirectory(Path.GetDirectoryName(builder.DataSource)!);
        }

        return builder.ToString();
    }
}
