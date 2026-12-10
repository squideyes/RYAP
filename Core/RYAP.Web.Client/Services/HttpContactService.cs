using System.Net;
using System.Net.Http.Json;
using RYAP.Core;

namespace RYAP.Web.Client.Services;

public sealed class HttpContactService(HttpClient http) : IContactService
{
    public const string MessagesPath = "api/v1/messages";

    public async Task<ContactResult> SendAsync(ContactMessage message, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.PostAsJsonAsync(MessagesPath, message, cancellationToken);

            return response.StatusCode switch
            {
                HttpStatusCode.Accepted => ContactResult.Sent,
                HttpStatusCode.BadRequest => ContactResult.Invalid,
                HttpStatusCode.TooManyRequests => ContactResult.TooMany,
                HttpStatusCode.ServiceUnavailable => ContactResult.Unavailable,
                _ => ContactResult.Failed
            };
        }
        catch (HttpRequestException)
        {
            return ContactResult.Failed;
        }
    }
}
