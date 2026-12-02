using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Application.Common.Exceptions;
using Tictactoe.Application.Games;
using Tictactoe.Application.UnitTests.Mocks;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.UnitTests.Games;

/// <summary>docs/acceptance-criteria/GetGame.md</summary>
public class GetGameTests
{
    private readonly MockGameRepository _repository = new();

    private IUseCase<GetGameRequest, GameDto> GetGame() => new GetGame(_repository);

    [Fact]
    public async Task GG1_returns_the_current_state_of_an_existing_game()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame(Difficulty.Normal), (1, 1));

        var game = await GetGame().ExecuteAsync(new GetGameRequest(seeded.Id));

        Assert.Equal(seeded.Id.Value, game.Id);
        Assert.Equal(GameMode.VsBot, game.Mode);
        Assert.Equal(Difficulty.Normal, game.Difficulty);
        Assert.Equal(seeded.PlayerX.Id.Value, game.PlayerX.Id);
        Assert.Equal("Nova Fox", game.PlayerX.DisplayName);
        Assert.Equal(Marker.X, game.PlayerX.Marker);
        Assert.Equal(PlayerKind.Human, game.PlayerX.Kind);
        Assert.Equal(seeded.PlayerO.Id.Value, game.PlayerO.Id);
        Assert.Equal("Unit Kestrel", game.PlayerO.DisplayName);
        Assert.Equal(PlayerKind.Bot, game.PlayerO.Kind);
        Assert.Equal(Marker.X, game.Cells[4]);                  // row 1, col 1, row by row
        Assert.Equal(8, game.Cells.Count(c => c == Marker.None));
        Assert.Equal(Marker.O, game.CurrentTurn);
        Assert.Equal(GameStatus.InProgress, game.Status);
        Assert.Null(game.WinnerId);
        Assert.Equal(1, game.Version);
    }

    [Fact]
    public async Task GG1_includes_the_winner_of_a_finished_game()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame(), (0, 0), (1, 0), (0, 1), (1, 1), (0, 2));

        var game = await GetGame().ExecuteAsync(new GetGameRequest(seeded.Id));

        Assert.Equal(GameStatus.Won, game.Status);
        Assert.Equal(seeded.PlayerX.Id.Value, game.WinnerId);
    }

    [Fact]
    public async Task GG2_it_is_the_bots_turn_in_a_bot_game_in_progress_with_O_to_move()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame(), (0, 0));

        var game = await GetGame().ExecuteAsync(new GetGameRequest(seeded.Id));

        Assert.True(game.IsBotTurn);
    }

    [Fact]
    public async Task GG2_it_is_not_the_bots_turn_when_the_human_is_to_move()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame());

        var game = await GetGame().ExecuteAsync(new GetGameRequest(seeded.Id));

        Assert.False(game.IsBotTurn);
    }

    [Fact]
    public async Task GG2_it_is_never_the_bots_turn_in_a_friend_game()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame(), (0, 0));

        var game = await GetGame().ExecuteAsync(new GetGameRequest(seeded.Id));

        Assert.Equal(Marker.O, game.CurrentTurn);
        Assert.False(game.IsBotTurn);
    }

    [Fact]
    public async Task GG2_it_is_not_the_bots_turn_once_the_game_is_over()
    {
        // X wins the top row; the bot's moves are (1,0) and (1,1).
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame(), (0, 0), (1, 0), (0, 1), (1, 1), (0, 2));

        var game = await GetGame().ExecuteAsync(new GetGameRequest(seeded.Id));

        Assert.Equal(GameStatus.Won, game.Status);
        Assert.False(game.IsBotTurn);
    }

    [Fact]
    public async Task GG3_an_unknown_game_is_not_found()
    {
        var unknown = GameId.New();

        var error = await Assert.ThrowsAsync<GameNotFoundException>(() => GetGame().ExecuteAsync(new GetGameRequest(unknown)));

        Assert.Equal(unknown, error.GameId);
    }

    [Fact]
    public async Task GG4_reading_a_game_never_changes_it()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame(), (0, 0));

        var first = await GetGame().ExecuteAsync(new GetGameRequest(seeded.Id));
        var second = await GetGame().ExecuteAsync(new GetGameRequest(seeded.Id));

        Assert.Equal(first.Version, second.Version);
        Assert.Equal(first.Cells, second.Cells);
        Assert.Equal(seeded.Version, (await _repository.GetAsync(seeded.Id))!.Version);
    }

    [Fact]
    public async Task WL2_a_won_game_names_the_three_winning_cells_by_index()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame(), (0, 2), (0, 0), (1, 1), (0, 1), (2, 0));

        var game = await GetGame().ExecuteAsync(new GetGameRequest(seeded.Id));

        Assert.Equal(GameStatus.Won, game.Status);
        Assert.Equal(new[] { 2, 4, 6 }, game.WinningCells);
    }

    [Fact]
    public async Task WL1_a_move_that_completes_two_lines_names_the_cells_of_both()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame(),
            (0, 1), (1, 1), (0, 2), (1, 2), (1, 0), (2, 2), (2, 0), (2, 1), (0, 0));

        var game = await GetGame().ExecuteAsync(new GetGameRequest(seeded.Id));

        Assert.Equal(GameStatus.Won, game.Status);
        Assert.Equal(new[] { 0, 1, 2, 3, 6 }, game.WinningCells);
    }

    [Fact]
    public async Task WL2_a_game_without_a_winner_has_no_winning_cells()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame(), (1, 1));

        var game = await GetGame().ExecuteAsync(new GetGameRequest(seeded.Id));

        Assert.Null(game.WinningCells);
    }
}
