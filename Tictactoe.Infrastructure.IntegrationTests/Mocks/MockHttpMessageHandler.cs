using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace Tictactoe.Infrastructure.IntegrationTests.Mocks;

/// <summary>Records each request (with its body) and answers with whatever the test set up. Never touches the network.</summary>
public sealed class MockHttpMessageHandler : HttpMessageHandler
{
    public sealed record SentRequest(HttpMethod Method, Uri Uri, IReadOnlyDictionary<string, string> Headers, string Body);

    public ConcurrentQueue<SentRequest> Requests { get; } = new();

    /// <summary>How to answer. Default: 500 with no body.</summary>
    public Func<CancellationToken, Task<HttpResponseMessage>> Respond { get; set; } =
        _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));

    public MockHttpMessageHandler RepliesWith(HttpStatusCode status, string json)
    {
        Respond = _ => Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        });
        return this;
    }

    public MockHttpMessageHandler Throws(Exception error)
    {
        Respond = _ => Task.FromException<HttpResponseMessage>(error);
        return this;
    }

    /// <summary>Never answers; only ends when the request is cancelled.</summary>
    public MockHttpMessageHandler Hangs()
    {
        Respond = async ct => { await Task.Delay(Timeout.Infinite, ct); throw new InvalidOperationException("unreachable"); };
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var headers = request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase);
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Enqueue(new SentRequest(request.Method, request.RequestUri!, headers, body));
        return await Respond(cancellationToken);
    }
}
