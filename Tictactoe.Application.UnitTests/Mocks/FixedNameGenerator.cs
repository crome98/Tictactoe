using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.UnitTests.Mocks;

/// <summary>Returns names from fixed lists, in order, so tests know which name each player gets.</summary>
public sealed class FixedNameGenerator : INameGenerator
{
    public static readonly string[] HumanNames = ["Nova Fox", "Ember Lynx"];
    public const string BotName = "Unit Kestrel";

    private int _nextHuman;

    public string Generate(PlayerKind kind) =>
        kind == PlayerKind.Bot ? BotName : HumanNames[_nextHuman++ % HumanNames.Length];
}
