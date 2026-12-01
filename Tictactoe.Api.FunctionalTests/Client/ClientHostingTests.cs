using System.Net;

namespace Tictactoe.Api.FunctionalTests.Client;

/// <summary>docs/acceptance-criteria/ClientSetup.md (CS-4, CS-5)</summary>
public class ClientHostingTests
{
    private const string IndexHtml = "<!doctype html><title>Tic-tac-toe</title><app-root>client-build-marker</app-root>";

    // Not Development: there the host would also serve the project's real wwwroot (see TestApp.Environment).
    private static TestApp AppWithClientBuild() => new TestApp { Environment = "Production" }.WithClientBuild(IndexHtml);

    [Fact]
    public async Task CS4_the_root_path_serves_the_client_app()
    {
        using var app = AppWithClientBuild();

        var response = await app.CreateClient().GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("client-build-marker", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("main-ABC123.js", "console.log('client');", "text/javascript")]
    [InlineData("styles-ABC123.css", "body{margin:0}", "text/css")]
    [InlineData("favicon.ico", "icon-bytes", "image/x-icon")]
    public async Task CS4_a_built_file_is_served_as_itself_not_as_index_html(string name, string content, string mediaType)
    {
        using var app = AppWithClientBuild().WithClientFile(name, content);

        var response = await app.CreateClient().GetAsync($"/{name}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(mediaType, response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(content, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task CS4_a_missing_file_with_an_extension_is_a_404_not_the_client_app()
    {
        using var app = AppWithClientBuild();

        var response = await app.CreateClient().GetAsync("/main-MISSING.js");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("client-build-marker", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/game/123")]
    [InlineData("/some/deep/link")]
    public async Task CS4_an_unknown_client_path_serves_the_client_app_so_its_router_can_handle_it(string path)
    {
        using var app = AppWithClientBuild();

        var response = await app.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("client-build-marker", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/api/nope")]
    [InlineData("/api/games/not-a-guid")]
    public async Task CS5_an_unknown_api_path_still_gets_the_apis_404(string path)
    {
        using var app = AppWithClientBuild();

        var response = await app.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("client-build-marker", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task CS5_an_unknown_hub_path_is_not_caught_by_the_client_fallback()
    {
        using var app = AppWithClientBuild();

        var response = await app.CreateClient().GetAsync("/hubs/nope");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("client-build-marker", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task CS5_the_api_keeps_working_when_a_client_build_is_present()
    {
        using var app = AppWithClientBuild();

        var response = await app.CreateClient().GetAsync("/api/bots");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
    }
}
