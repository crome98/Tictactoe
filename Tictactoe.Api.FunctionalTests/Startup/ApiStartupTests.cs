using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Api.FunctionalTests.Startup;

/// <summary>docs/acceptance-criteria/ApiStartup.md (only AP-2 is tested; the rest is checked by review)</summary>
public class ApiStartupTests
{
    [Fact]
    public async Task AP2_values_in_the_env_file_are_read_as_configuration()
    {
        using var app = new TestApp().WithEnvFile("Gemini__ApiKey=test-key-0123456789", "Gemini__Model=gemini-from-file");

        Assert.Equal("gemini-from-file", app.Services.GetRequiredService<IConfiguration>()["Gemini:Model"]);
        Assert.True(await app.Services.GetRequiredService<IBotStrategyResolver>().Resolve(Difficulty.Normal).IsAvailableAsync());
    }
}
