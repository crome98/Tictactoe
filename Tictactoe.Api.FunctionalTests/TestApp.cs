using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Tictactoe.Api.FunctionalTests;

/// <summary>
/// The real app, with its content root in a fresh temporary folder, so each test decides whether a .env file exists.
/// </summary>
public sealed class TestApp : WebApplicationFactory<Program>
{
    public string ContentRoot { get; } = Directory.CreateTempSubdirectory("tictactoe-api-").FullName;

    /// <summary>Writes a .env file into the content root (lines like "Gemini__ApiKey=abc").</summary>
    public TestApp WithEnvFile(params string[] lines)
    {
        File.WriteAllLines(Path.Combine(ContentRoot, ".env"), lines);
        return this;
    }

    /// <summary>Puts a stand-in client build (just an index.html) into the content root's wwwroot.</summary>
    public TestApp WithClientBuild(string indexHtml)
    {
        var webRoot = Directory.CreateDirectory(Path.Combine(ContentRoot, "wwwroot")).FullName;
        File.WriteAllText(Path.Combine(webRoot, "index.html"), indexHtml);
        return this;
    }

    /// <summary>Adds a file (e.g. "main.js") to the stand-in client build.</summary>
    public TestApp WithClientFile(string name, string content)
    {
        var webRoot = Directory.CreateDirectory(Path.Combine(ContentRoot, "wwwroot")).FullName;
        File.WriteAllText(Path.Combine(webRoot, name), content);
        return this;
    }

    /// <summary>Adds a file next to wwwroot (in the content root), i.e. one that must never be served.</summary>
    public TestApp WithFileOutsideClientBuild(string name, string content)
    {
        File.WriteAllText(Path.Combine(ContentRoot, name), content);
        return this;
    }

    private readonly List<Action<IServiceCollection>> _replacements = new();

    /// <summary>Replaces registrations after the app's own (e.g. a repository that always conflicts).</summary>
    public TestApp WithServices(Action<IServiceCollection> replace)
    {
        _replacements.Add(replace);
        return this;
    }

    /// <summary>
    /// Development by default. In Development the host also serves the project's own wwwroot through the static web
    /// assets manifest, so tests about the client build use another environment and see only their stand-in.
    /// </summary>
    public string Environment { get; init; } = "Development";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseContentRoot(ContentRoot);
        builder.UseWebRoot(Path.Combine(ContentRoot, "wwwroot"));   // never the project's real client build
        builder.UseEnvironment(Environment);
        builder.ConfigureTestServices(services => _replacements.ForEach(replace => replace(services)));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(ContentRoot))
            Directory.Delete(ContentRoot, recursive: true);
    }
}
