using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Application.Common.Exceptions;
using Tictactoe.Application.Games;
using Tictactoe.Application.UnitTests.Mocks;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.UnitTests.Games;

/// <summary>docs/acceptance-criteria/CreateGame.md</summary>
public class CreateGameTests
{
    private readonly MockGameRepository _repository = new();
    private readonly MockBotStrategyResolver _bots = new();

    private IUseCase<CreateGameRequest, GameDto> CreateGame() => new CreateGame(_repository, new FixedNameGenerator(), _bots);

    [Fact]
    public async Task CG1_VsFriend_creates_a_saved_game_with_two_named_humans_and_X_to_move()
    {
        var game = await CreateGame().ExecuteAsync(new CreateGameRequest(GameMode.VsFriend, Difficulty: null));

        Assert.Equal(GameMode.VsFriend, game.Mode);
        Assert.Null(game.Difficulty);
        Assert.Equal(GameStatus.InProgress, game.Status);
        Assert.Equal(Marker.X, game.CurrentTurn);
        Assert.All(game.Cells, cell => Assert.Equal(Marker.None, cell));
        Assert.Equal(PlayerKind.Human, game.PlayerX.Kind);
        Assert.Equal(PlayerKind.Human, game.PlayerO.Kind);
        Assert.Equal(FixedNameGenerator.HumanNames[0], game.PlayerX.DisplayName);
        Assert.Equal(FixedNameGenerator.HumanNames[1], game.PlayerO.DisplayName);

        var saved = await _repository.GetAsync(new GameId(game.Id));
        Assert.NotNull(saved);
        var reloaded = GameDto.From(saved);
        Assert.Equal(game.PlayerX, reloaded.PlayerX);
        Assert.Equal(game.PlayerO, reloaded.PlayerO);
        Assert.Equal(game.Status, reloaded.Status);
        Assert.Equal(game.CurrentTurn, reloaded.CurrentTurn);
    }

    [Fact]
    public async Task CG2_VsBot_Hard_creates_a_game_with_a_human_X_and_a_bot_O_even_without_Gemini()
    {
        _bots.Normal.Available = false;

        var game = await CreateGame().ExecuteAsync(new CreateGameRequest(GameMode.VsBot, Difficulty.Hard));

        Assert.Equal(GameMode.VsBot, game.Mode);
        Assert.Equal(Difficulty.Hard, game.Difficulty);
        Assert.Equal(PlayerKind.Human, game.PlayerX.Kind);
        Assert.Equal(PlayerKind.Bot, game.PlayerO.Kind);
        Assert.Equal(FixedNameGenerator.HumanNames[0], game.PlayerX.DisplayName);
        Assert.Equal(FixedNameGenerator.BotName, game.PlayerO.DisplayName);
        Assert.Equal(Marker.X, game.CurrentTurn);
        Assert.NotNull(await _repository.GetAsync(new GameId(game.Id)));
    }

    [Fact]
    public async Task CG3_VsBot_Normal_succeeds_when_Gemini_is_available()
    {
        _bots.Normal.Available = true;

        var game = await CreateGame().ExecuteAsync(new CreateGameRequest(GameMode.VsBot, Difficulty.Normal));

        Assert.Equal(Difficulty.Normal, game.Difficulty);
        Assert.Equal(PlayerKind.Bot, game.PlayerO.Kind);
        Assert.NotNull(await _repository.GetAsync(new GameId(game.Id)));
    }

    [Fact]
    public async Task CG4_VsBot_Normal_is_refused_when_Gemini_is_unavailable_and_nothing_is_saved()
    {
        _bots.Normal.Available = false;

        var error = await Assert.ThrowsAsync<BotUnavailableException>(
            () => CreateGame().ExecuteAsync(new CreateGameRequest(GameMode.VsBot, Difficulty.Normal)));

        Assert.Equal(Difficulty.Normal, error.Difficulty);
        Assert.Equal(0, _repository.Count);
    }

    [Fact]
    public async Task CG5_VsBot_without_a_difficulty_is_refused_and_nothing_is_saved()
    {
        await Assert.ThrowsAsync<InvalidRequestException>(
            () => CreateGame().ExecuteAsync(new CreateGameRequest(GameMode.VsBot, Difficulty: null)));

        Assert.Equal(0, _repository.Count);
    }
}
