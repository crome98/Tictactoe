namespace Tictactoe.Infrastructure.IntegrationTests.Mocks;

/// <summary>Hands out clients that send through the given handler (which is never disposed by them).</summary>
public sealed class MockHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
}
