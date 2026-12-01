using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Application.Common.Exceptions;
using Tictactoe.Application.Games;
using Tictactoe.Application.UnitTests.Mocks;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.UnitTests.Games;

/// <summary>docs/acceptance-criteria/MakeMove.md</summary>
public class MakeMoveTests
{
    private readonly MockGameRepository _repository = new();
    private readonly MockBotTurnScheduler _botTurns = new();

    private IUseCase<MakeMoveRequest, MakeMoveResponse> MakeMove() => new MakeMove(_repository, _botTurns);

    private async Task<Game> Stored(GameId id) => (await _repository.GetAsync(id))!;

    // ---- Accepted moves ----

    [Fact]
    public async Task MM1_a_valid_move_is_accepted_the_turn_passes_and_the_game_is_saved()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame());

        var response = await MakeMove().ExecuteAsync(new MakeMoveRequest(seeded.Id, 1, 1));

        Assert.True(response.Accepted);
        Assert.Null(response.Rejection);
        Assert.Equal(Marker.X, response.Game.Cells[4]);
        Assert.Equal(Marker.O, response.Game.CurrentTurn);

        var stored = await Stored(seeded.Id);
        Assert.Equal(Marker.X, stored.Board.CellAt(new Position(1, 1)));
        Assert.Equal(Marker.O, stored.CurrentTurn);
        Assert.Equal(seeded.Version + 1, stored.Version);
    }

    [Fact]
    public async Task MM1_in_a_friend_game_the_second_human_plays_O()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame(), (0, 0));

        var response = await MakeMove().ExecuteAsync(new MakeMoveRequest(seeded.Id, 1, 1));

        Assert.True(response.Accepted);
        Assert.Equal(Marker.O, (await Stored(seeded.Id)).Board.CellAt(new Position(1, 1)));
    }

    [Fact]
    public async Task MM2_a_move_that_completes_a_line_wins_and_is_saved()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame(), (0, 0), (1, 0), (0, 1), (1, 1));

        var response = await MakeMove().ExecuteAsync(new MakeMoveRequest(seeded.Id, 0, 2));

        Assert.True(response.Accepted);
        Assert.Equal(GameStatus.Won, response.Game.Status);
        Assert.Equal(seeded.PlayerX.Id.Value, response.Game.WinnerId);
        Assert.Equal(GameStatus.Won, (await Stored(seeded.Id)).Status);
    }

    [Fact]
    public async Task MM2_a_move_that_fills_the_board_without_a_line_is_a_draw_and_is_saved()
    {
        // Final board:  X O X / X O O / O X X
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame(),
            (0, 0), (0, 1), (0, 2), (1, 1), (1, 0), (1, 2), (2, 1), (2, 0));

        var response = await MakeMove().ExecuteAsync(new MakeMoveRequest(seeded.Id, 2, 2));

        Assert.True(response.Accepted);
        Assert.Equal(GameStatus.Draw, response.Game.Status);
        Assert.Null(response.Game.WinnerId);
        Assert.Equal(GameStatus.Draw, (await Stored(seeded.Id)).Status);
    }

    // ---- Rejected moves ----

    [Fact]
    public async Task MM3_a_move_on_a_taken_cell_is_rejected_and_nothing_is_saved()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame(), (1, 1));

        var response = await MakeMove().ExecuteAsync(new MakeMoveRequest(seeded.Id, 1, 1));

        Assert.False(response.Accepted);
        Assert.Equal(MoveRejection.CellOccupied, response.Rejection);
        Assert.Equal(seeded.Version, (await Stored(seeded.Id)).Version);
    }

    [Fact]
    public async Task MM4_a_move_outside_the_board_is_rejected_and_nothing_is_saved()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame());

        var response = await MakeMove().ExecuteAsync(new MakeMoveRequest(seeded.Id, 5, 7));

        Assert.False(response.Accepted);
        Assert.Equal(MoveRejection.OutOfBounds, response.Rejection);
        Assert.Equal(seeded.Version, (await Stored(seeded.Id)).Version);
    }

    [Fact]
    public async Task MM5_a_move_after_the_game_is_over_is_rejected_and_nothing_is_saved()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame(), (0, 0), (1, 0), (0, 1), (1, 1), (0, 2));

        var response = await MakeMove().ExecuteAsync(new MakeMoveRequest(seeded.Id, 2, 2));

        Assert.False(response.Accepted);
        Assert.Equal(MoveRejection.GameOver, response.Rejection);
        Assert.Equal(seeded.Version, (await Stored(seeded.Id)).Version);
    }

    [Fact]
    public async Task MM6_a_human_move_during_the_bots_turn_is_rejected_and_nothing_is_saved()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame(), (0, 0));

        var response = await MakeMove().ExecuteAsync(new MakeMoveRequest(seeded.Id, 1, 1));

        Assert.False(response.Accepted);
        Assert.Equal(MoveRejection.NotYourTurn, response.Rejection);
        Assert.Equal(seeded.Version, (await Stored(seeded.Id)).Version);
    }

    [Fact]
    public async Task MM7_a_rejected_move_returns_a_result_with_the_unchanged_game_instead_of_an_error()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame(), (1, 1));

        var response = await MakeMove().ExecuteAsync(new MakeMoveRequest(seeded.Id, 1, 1));

        Assert.NotNull(response.Game);
        Assert.Equal(seeded.Id.Value, response.Game.Id);
        Assert.Equal(Marker.O, response.Game.CurrentTurn);
        Assert.Equal(seeded.Version, response.Game.Version);
    }

    // ---- Bot turn ----

    [Fact]
    public async Task MM8_an_accepted_move_in_a_bot_game_still_in_progress_starts_the_bot_turn_once()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame());

        var response = await MakeMove().ExecuteAsync(new MakeMoveRequest(seeded.Id, 1, 1));

        Assert.True(response.Accepted);
        Assert.True(response.Game.IsBotTurn);
        Assert.Equal([seeded.Id], _botTurns.Scheduled);
    }

    [Fact]
    public async Task MM9_no_bot_turn_after_a_rejected_move()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame());

        await MakeMove().ExecuteAsync(new MakeMoveRequest(seeded.Id, 5, 7));

        Assert.Empty(_botTurns.Scheduled);
    }

    [Fact]
    public async Task MM9_no_bot_turn_after_a_move_that_ends_the_game()
    {
        // X has (0,0) and (0,1); the bot has (1,0) and (1,1). X wins with (0,2).
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame(), (0, 0), (1, 0), (0, 1), (1, 1));

        var response = await MakeMove().ExecuteAsync(new MakeMoveRequest(seeded.Id, 0, 2));

        Assert.Equal(GameStatus.Won, response.Game.Status);
        Assert.Empty(_botTurns.Scheduled);
    }

    [Fact]
    public async Task MM9_no_bot_turn_in_a_friend_game()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame());

        await MakeMove().ExecuteAsync(new MakeMoveRequest(seeded.Id, 1, 1));

        Assert.Empty(_botTurns.Scheduled);
    }

    // ---- Errors ----

    [Fact]
    public async Task MM10_an_unknown_game_is_not_found()
    {
        var unknown = GameId.New();

        var error = await Assert.ThrowsAsync<GameNotFoundException>(() => MakeMove().ExecuteAsync(new MakeMoveRequest(unknown, 0, 0)));

        Assert.Equal(unknown, error.GameId);
    }

    [Fact]
    public async Task MM11_a_move_on_a_game_changed_by_someone_else_is_a_conflict_and_starts_no_bot_turn()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame());
        _repository.BeforeNextUpdate = () => _repository.ChangeBehindTheScenes(seeded.Id);

        await Assert.ThrowsAsync<GameConcurrencyException>(() => MakeMove().ExecuteAsync(new MakeMoveRequest(seeded.Id, 1, 1)));

        Assert.False((await Stored(seeded.Id)).Board.IsOccupied(new Position(1, 1)));
        Assert.Empty(_botTurns.Scheduled);
    }
}
