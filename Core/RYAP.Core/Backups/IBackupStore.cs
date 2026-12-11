namespace RYAP.Core.Backups;

/// <summary>Somewhere off the server to keep backups: a Spaces bucket in production.</summary>
public interface IBackupStore
{
    Task UploadAsync(string name, Stream content, CancellationToken cancellationToken);

    /// <summary>The names of the backups kept.</summary>
    Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken);

    Task DeleteAsync(string name, CancellationToken cancellationToken);
}
