using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Application.Common.Exceptions;
using Tictactoe.Application.Games;
using Tictactoe.Application.UnitTests.Mocks;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.UnitTests.Games;

/// <summary>docs/acceptance-criteria/RestartGame.md</summary>
public class RestartGameTests
{
    private readonly MockGameRepository _repository = new();

    private IUseCase<RestartGameRequest, GameDto> RestartGame() => new RestartGame(_repository);

    private async Task<Game> Stored(GameId id) => (await _repository.GetAsync(id))!;

    private static void AssertFreshRound(GameDto game)
    {
        Assert.All(game.Cells, cell => Assert.Equal(Marker.None, cell));
        Assert.Equal(GameStatus.InProgress, game.Status);
        Assert.Equal(Marker.X, game.CurrentTurn);
        Assert.Null(game.WinnerId);
    }

    [Fact]
    public async Task RG1_restarting_a_game_in_progress_gives_a_fresh_round_and_is_saved()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame(), (0, 0), (1, 1));

        var game = await RestartGame().ExecuteAsync(new RestartGameRequest(seeded.Id));

        AssertFreshRound(game);
        var stored = await Stored(seeded.Id);
        Assert.Equal(Board.Empty, stored.Board);
        Assert.Equal(seeded.Version + 1, stored.Version);
        Assert.Equal(stored.Version, game.Version);
    }

    [Fact]
    public async Task RG1_restarting_a_won_game_gives_a_fresh_round_without_a_winner()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame(), (0, 0), (1, 0), (0, 1), (1, 1), (0, 2));

        var game = await RestartGame().ExecuteAsync(new RestartGameRequest(seeded.Id));

        AssertFreshRound(game);
        Assert.Null((await Stored(seeded.Id)).Winner);
    }

    [Fact]
    public async Task RG1_restarting_a_drawn_game_gives_a_fresh_round()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame(),
            (0, 0), (0, 1), (0, 2), (1, 1), (1, 0), (1, 2), (2, 1), (2, 0), (2, 2));

        var game = await RestartGame().ExecuteAsync(new RestartGameRequest(seeded.Id));

        AssertFreshRound(game);
    }

    [Fact]
    public async Task RG2_the_game_keeps_its_id_players_and_settings()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame(Difficulty.Normal), (0, 0), (1, 1));

        var game = await RestartGame().ExecuteAsync(new RestartGameRequest(seeded.Id));

        Assert.Equal(seeded.Id.Value, game.Id);
        Assert.Equal(GameMode.VsBot, game.Mode);
        Assert.Equal(Difficulty.Normal, game.Difficulty);
        Assert.Equal(PlayerDto.From(seeded.PlayerX), game.PlayerX);
        Assert.Equal(PlayerDto.From(seeded.PlayerO), game.PlayerO);
    }

    [Fact]
    public async Task RG3_in_a_bot_game_the_human_moves_first_after_a_restart()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame(), (0, 0));   // bot's turn before restart

        var game = await RestartGame().ExecuteAsync(new RestartGameRequest(seeded.Id));

        Assert.Equal(Marker.X, game.CurrentTurn);
        Assert.Equal(PlayerKind.Human, game.PlayerX.Kind);
        Assert.False(game.IsBotTurn);
    }

    [Fact]
    public async Task RG4_a_move_worked_out_before_the_restart_cannot_be_saved_afterwards()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame(), (0, 0));
        var beforeRestart = await Stored(seeded.Id);               // what a bot turn would have loaded

        await RestartGame().ExecuteAsync(new RestartGameRequest(seeded.Id));

        beforeRestart.MakeMove(beforeRestart.PlayerO.Id, new Position(1, 1));
        await Assert.ThrowsAsync<GameConcurrencyException>(() => _repository.UpdateAsync(beforeRestart));
        Assert.Equal(Board.Empty, (await Stored(seeded.Id)).Board);
    }

    [Fact]
    public async Task RG5_an_unknown_game_is_not_found()
    {
        var unknown = GameId.New();

        var error = await Assert.ThrowsAsync<GameNotFoundException>(() => RestartGame().ExecuteAsync(new RestartGameRequest(unknown)));

        Assert.Equal(unknown, error.GameId);
    }

    [Fact]
    public async Task RG6_a_restart_of_a_game_changed_by_someone_else_is_a_conflict_and_is_not_saved()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame(), (0, 0));
        _repository.BeforeNextUpdate = () => _repository.ChangeBehindTheScenes(seeded.Id);

        await Assert.ThrowsAsync<GameConcurrencyException>(() => RestartGame().ExecuteAsync(new RestartGameRequest(seeded.Id)));

        Assert.True((await Stored(seeded.Id)).Board.IsOccupied(new Position(0, 0)));
    }
}
