namespace RYAP.Core;

/// <summary>
/// Passes a visitor's message to the crew. The server implements it over the email queue;
/// the WebAssembly client implements it over HTTP.
/// </summary>
public interface IContactService
{
    Task<ContactResult> SendAsync(ContactMessage message, CancellationToken cancellationToken);
}
