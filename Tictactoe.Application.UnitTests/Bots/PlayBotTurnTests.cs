using Tictactoe.Application.Bots;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Application.UnitTests.Mocks;
using Tictactoe.Domain.Games;

namespace Tictactoe.Application.UnitTests.Bots;

/// <summary>docs/acceptance-criteria/PlayBotTurn.md</summary>
public class PlayBotTurnTests
{
    private readonly MockGameRepository _repository = new();
    private readonly MockBotStrategyResolver _bots = new();
    private readonly MockGameNotifier _notifier = new();

    private readonly MockTimeProvider _time = new();

    private IUseCase<PlayBotTurnRequest> PlayBotTurn(int maxAttempts = 3, int baseDelayMs = 500, double jitter = 0.2) =>
        new PlayBotTurn(_repository, _bots, _notifier,
            new BotOptions { MaxAttempts = maxAttempts, RetryBaseDelayMs = baseDelayMs, RetryJitter = jitter }, _time);

    private static void AssertBetween(double minMs, double maxMs, TimeSpan actual) =>
        Assert.InRange(actual.TotalMilliseconds, minMs, maxMs);

    private async Task<Game> Stored(GameId id) => (await _repository.GetAsync(id))!;

    private static BotMoveResult At(int row, int col) => BotMoveResult.Success(new Position(row, col));

    /// <summary>A Hard bot game where X has played (0,0) and it is the bot's turn.</summary>
    private Task<Game> SeedBotToMoveAsync(Difficulty difficulty = Difficulty.Hard) =>
        _repository.SeedAsync(GameSeeds.NewBotGame(difficulty), (0, 0));

    // ---- The bot moves ----

    [Fact]
    public async Task PB1_the_bot_plays_its_move_the_game_is_saved_and_pushed_without_fallback()
    {
        var seeded = await SeedBotToMoveAsync();
        _bots.Hard.Answers(At(1, 1));

        await PlayBotTurn().ExecuteAsync(new PlayBotTurnRequest(seeded.Id));

        var stored = await Stored(seeded.Id);
        Assert.Equal(Marker.O, stored.Board.CellAt(new Position(1, 1)));
        Assert.Equal(Marker.X, stored.CurrentTurn);
        Assert.Equal(seeded.Version + 1, stored.Version);

        var push = Assert.Single(_notifier.Pushes);
        Assert.False(push.UsedFallback);
        Assert.Equal(Marker.O, push.Game.Cells[4]);
        Assert.Equal(stored.Version, push.Game.Version);
        Assert.False(push.Game.IsBotTurn);
    }

    [Fact]
    public async Task PB1_the_strategy_for_the_games_difficulty_is_used()
    {
        var seeded = await SeedBotToMoveAsync(Difficulty.Normal);
        _bots.Normal.Answers(At(1, 1));
        _bots.Hard.Answers(At(2, 2));

        await PlayBotTurn().ExecuteAsync(new PlayBotTurnRequest(seeded.Id));

        Assert.Equal(Marker.O, (await Stored(seeded.Id)).Board.CellAt(new Position(1, 1)));
        Assert.Empty(_bots.Hard.ContextsSeen);
    }

    [Fact]
    public async Task PB1_the_strategy_is_given_the_board_its_marker_and_the_legal_moves()
    {
        var seeded = await SeedBotToMoveAsync();
        _bots.Hard.Answers(At(1, 1));

        await PlayBotTurn().ExecuteAsync(new PlayBotTurnRequest(seeded.Id));

        var context = Assert.Single(_bots.Hard.ContextsSeen);
        Assert.Equal(seeded.Board, context.Board);
        Assert.Equal(Marker.O, context.BotMarker);
        Assert.Equal(seeded.Board.EmptyPositions(), context.LegalMoves);
        Assert.Empty(context.PreviousRejections);
    }

    [Fact]
    public async Task PB2_a_rejected_move_is_retried_with_the_rejections_and_the_first_accepted_move_is_played()
    {
        var seeded = await SeedBotToMoveAsync();
        _bots.Hard.Answers(At(0, 0), At(5, 7), At(2, 2));   // taken, off the board, valid

        await PlayBotTurn().ExecuteAsync(new PlayBotTurnRequest(seeded.Id));

        Assert.Equal(Marker.O, (await Stored(seeded.Id)).Board.CellAt(new Position(2, 2)));
        Assert.False(Assert.Single(_notifier.Pushes).UsedFallback);

        var contexts = _bots.Hard.ContextsSeen;
        Assert.Equal(3, contexts.Count);
        Assert.Equal([new RejectedAttempt(new Position(0, 0), MoveRejection.CellOccupied)], contexts[1].PreviousRejections);
        Assert.Equal(
            [new RejectedAttempt(new Position(0, 0), MoveRejection.CellOccupied),
             new RejectedAttempt(new Position(5, 7), MoveRejection.OutOfBounds)],
            contexts[2].PreviousRejections);
    }

    [Fact]
    public async Task PB3_a_strategy_failure_counts_as_a_failed_attempt()
    {
        var seeded = await SeedBotToMoveAsync();
        _bots.Hard.Answers(BotMoveResult.Failed("timeout"), At(2, 2));

        await PlayBotTurn().ExecuteAsync(new PlayBotTurnRequest(seeded.Id));

        Assert.Equal(Marker.O, (await Stored(seeded.Id)).Board.CellAt(new Position(2, 2)));
        Assert.False(Assert.Single(_notifier.Pushes).UsedFallback);
        Assert.Equal(2, _bots.Hard.ContextsSeen.Count);
    }

    [Fact]
    public async Task PB4_after_the_maximum_failed_attempts_a_random_legal_move_is_played_with_fallback()
    {
        var seeded = await SeedBotToMoveAsync();
        _bots.Hard.Answers(BotMoveResult.Failed("timeout"), At(0, 0), BotMoveResult.Failed("outage"), At(2, 2));

        await PlayBotTurn(maxAttempts: 3).ExecuteAsync(new PlayBotTurnRequest(seeded.Id));

        Assert.Equal(3, _bots.Hard.ContextsSeen.Count);                 // the 4th answer is never asked for
        var stored = await Stored(seeded.Id);
        var oCells = seeded.Board.EmptyPositions().Where(p => stored.Board.CellAt(p) == Marker.O).ToList();
        Assert.Single(oCells);                                          // exactly one O, on a cell that was empty
        Assert.Equal(Marker.X, stored.CurrentTurn);
        Assert.Equal(seeded.Version + 1, stored.Version);
        Assert.True(Assert.Single(_notifier.Pushes).UsedFallback);
    }

    [Fact]
    public async Task PB4_the_maximum_number_of_attempts_comes_from_the_settings()
    {
        var seeded = await SeedBotToMoveAsync();
        _bots.Hard.Answers(
            BotMoveResult.Failed("1"), BotMoveResult.Failed("2"), BotMoveResult.Failed("3"),
            BotMoveResult.Failed("4"), At(2, 2));

        await PlayBotTurn(maxAttempts: 5).ExecuteAsync(new PlayBotTurnRequest(seeded.Id));

        Assert.Equal(5, _bots.Hard.ContextsSeen.Count);
        Assert.Equal(Marker.O, (await Stored(seeded.Id)).Board.CellAt(new Position(2, 2)));
        Assert.False(Assert.Single(_notifier.Pushes).UsedFallback);
    }

    [Fact]
    public async Task PB5_a_bot_move_can_win_the_game()
    {
        // X: (0,0) (0,1) (2,2)   O: (1,0) (1,1)  -> the bot wins with (1,2)
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame(), (0, 0), (1, 0), (0, 1), (1, 1), (2, 2));
        _bots.Hard.Answers(At(1, 2));

        await PlayBotTurn().ExecuteAsync(new PlayBotTurnRequest(seeded.Id));

        var stored = await Stored(seeded.Id);
        Assert.Equal(GameStatus.Won, stored.Status);
        Assert.Equal(stored.PlayerO, stored.Winner);
        Assert.Equal(GameStatus.Won, Assert.Single(_notifier.Pushes).Game.Status);
    }

    // ---- Waiting between attempts ----

    [Fact]
    public async Task PB10_after_each_failed_attempt_the_wait_doubles_with_a_little_jitter()
    {
        var seeded = await SeedBotToMoveAsync();
        _bots.Hard.Answers(BotMoveResult.Failed("timeout"), BotMoveResult.Failed("outage"), At(2, 2));

        await PlayBotTurn().ExecuteAsync(new PlayBotTurnRequest(seeded.Id));

        Assert.Collection(_time.Delays,
            first => AssertBetween(500, 600, first),
            second => AssertBetween(1000, 1200, second));
        Assert.False(Assert.Single(_notifier.Pushes).UsedFallback);
    }

    [Fact]
    public async Task PB10_the_base_delay_and_jitter_come_from_the_settings()
    {
        var seeded = await SeedBotToMoveAsync();
        _bots.Hard.Answers(BotMoveResult.Failed("1"), BotMoveResult.Failed("2"), BotMoveResult.Failed("3"), At(2, 2));

        await PlayBotTurn(maxAttempts: 4, baseDelayMs: 100, jitter: 0).ExecuteAsync(new PlayBotTurnRequest(seeded.Id));

        Assert.Equal([TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(400)], _time.Delays);
    }

    [Fact]
    public async Task PB11_after_a_rejected_move_the_next_attempt_starts_at_once()
    {
        var seeded = await SeedBotToMoveAsync();
        _bots.Hard.Answers(At(0, 0), At(2, 2));                           // (0,0) is X's

        await PlayBotTurn().ExecuteAsync(new PlayBotTurnRequest(seeded.Id));

        Assert.Empty(_time.Delays);
        Assert.Equal(Marker.O, (await Stored(seeded.Id)).Board.CellAt(new Position(2, 2)));
    }

    [Fact]
    public async Task PB11_only_failed_attempts_count_towards_the_wait()
    {
        var seeded = await SeedBotToMoveAsync();
        _bots.Hard.Answers(BotMoveResult.Failed("timeout"), At(0, 0), At(2, 2));

        await PlayBotTurn().ExecuteAsync(new PlayBotTurnRequest(seeded.Id));

        AssertBetween(500, 600, Assert.Single(_time.Delays));             // before the 2nd attempt only
    }

    [Fact]
    public async Task PB12_after_the_last_attempt_the_random_move_is_played_without_waiting()
    {
        var seeded = await SeedBotToMoveAsync();
        _bots.Hard.Answers(BotMoveResult.Failed("1"), BotMoveResult.Failed("2"), BotMoveResult.Failed("3"));

        await PlayBotTurn(maxAttempts: 3).ExecuteAsync(new PlayBotTurnRequest(seeded.Id));

        Assert.Equal(2, _time.Delays.Count);                              // between attempts 1-2 and 2-3, not after 3
        Assert.True(Assert.Single(_notifier.Pushes).UsedFallback);
    }

    [Fact]
    public async Task PB13_a_do_not_retry_failure_ends_the_attempts_and_plays_the_random_move_at_once()
    {
        var seeded = await SeedBotToMoveAsync();
        _bots.Hard.Answers(BotMoveResult.Failed("Gemini error 401 authentication", canRetry: false), At(2, 2));

        await PlayBotTurn().ExecuteAsync(new PlayBotTurnRequest(seeded.Id));

        Assert.Single(_bots.Hard.ContextsSeen);                           // never asked again
        Assert.Empty(_time.Delays);
        var stored = await Stored(seeded.Id);
        Assert.Single(seeded.Board.EmptyPositions(), p => stored.Board.CellAt(p) == Marker.O);
        Assert.True(Assert.Single(_notifier.Pushes).UsedFallback);
    }

    [Fact]
    public async Task PB14_cancelling_during_a_wait_stops_the_turn_without_saving_or_pushing()
    {
        var seeded = await SeedBotToMoveAsync();
        _bots.Hard.Answers(BotMoveResult.Failed("timeout"), At(2, 2));
        _time.Hold = true;
        using var cancel = new CancellationTokenSource();

        var turn = PlayBotTurn().ExecuteAsync(new PlayBotTurnRequest(seeded.Id), cancel.Token);
        Assert.Single(_time.Delays);                                      // waiting before the 2nd attempt
        cancel.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => turn);
        Assert.Equal(seeded.Version, (await Stored(seeded.Id)).Version);
        Assert.Empty(_notifier.Pushes);
    }

    // ---- Nothing happens ----

    [Fact]
    public async Task PB6_nothing_happens_when_the_human_is_to_move()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame());
        _bots.Hard.Answers(At(1, 1));

        await PlayBotTurn().ExecuteAsync(new PlayBotTurnRequest(seeded.Id));

        Assert.Empty(_bots.Hard.ContextsSeen);
        Assert.Equal(seeded.Version, (await Stored(seeded.Id)).Version);
        Assert.Empty(_notifier.Pushes);
    }

    [Fact]
    public async Task PB6_nothing_happens_when_the_game_is_over()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewBotGame(), (0, 0), (1, 0), (0, 1), (1, 1), (0, 2));
        _bots.Hard.Answers(At(2, 2));

        await PlayBotTurn().ExecuteAsync(new PlayBotTurnRequest(seeded.Id));

        Assert.Empty(_bots.Hard.ContextsSeen);
        Assert.Equal(seeded.Version, (await Stored(seeded.Id)).Version);
        Assert.Empty(_notifier.Pushes);
    }

    [Fact]
    public async Task PB6_nothing_happens_in_a_friend_game()
    {
        var seeded = await _repository.SeedAsync(GameSeeds.NewFriendGame(), (0, 0));   // O (a human) to move

        await PlayBotTurn().ExecuteAsync(new PlayBotTurnRequest(seeded.Id));

        Assert.Empty(_bots.Normal.ContextsSeen);
        Assert.Empty(_bots.Hard.ContextsSeen);
        Assert.Equal(seeded.Version, (await Stored(seeded.Id)).Version);
        Assert.Empty(_notifier.Pushes);
    }

    [Fact]
    public async Task PB7_nothing_happens_when_the_game_does_not_exist()
    {
        await PlayBotTurn().ExecuteAsync(new PlayBotTurnRequest(GameId.New()));

        Assert.Empty(_bots.Hard.ContextsSeen);
        Assert.Empty(_notifier.Pushes);
    }

    // ---- Conflicts ----

    [Fact]
    public async Task PB8_a_move_on_a_game_that_changed_meanwhile_is_discarded_without_saving_or_pushing()
    {
        var seeded = await SeedBotToMoveAsync();
        _bots.Hard.Answers(At(1, 1));
        _repository.BeforeNextUpdate = () => _repository.ChangeBehindTheScenes(seeded.Id);

        await PlayBotTurn().ExecuteAsync(new PlayBotTurnRequest(seeded.Id));

        Assert.False((await Stored(seeded.Id)).Board.IsOccupied(new Position(1, 1)));
        Assert.Empty(_notifier.Pushes);
    }
}
