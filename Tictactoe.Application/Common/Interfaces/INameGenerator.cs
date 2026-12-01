using Tictactoe.Domain.Games;

namespace Tictactoe.Application.Common.Interfaces;

/// <summary>Produces display names for new players. Swappable, e.g. for fun random names.</summary>
public interface INameGenerator
{
    string Generate(PlayerKind kind);
}
