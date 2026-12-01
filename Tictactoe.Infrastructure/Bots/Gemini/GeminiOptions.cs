namespace Tictactoe.Infrastructure.Bots.Gemini;

/// <summary>Gemini settings, bound from the "Gemini" section (in practice <c>Gemini__…</c> entries in <c>.env</c>).</summary>
internal sealed class GeminiOptions
{
    public const string SectionName = "Gemini";

    /// <summary>Includes the API version; the Interactions API is generally available in v1.</summary>
    public string BaseUrl { get; init; } = "https://generativelanguage.googleapis.com/v1/";

    public string Model { get; init; } = "gemini-3.5-flash-lite";

    /// <summary>Blank or missing: Normal games are unavailable (R9). Never logged.</summary>
    public string? ApiKey { get; init; }

    public double TimeoutSeconds { get; init; } = 10;
}
