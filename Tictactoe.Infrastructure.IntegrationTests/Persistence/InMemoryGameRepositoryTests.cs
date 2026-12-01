using Tictactoe.Application.Common.Exceptions;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;
using Tictactoe.Infrastructure.Persistence;

namespace Tictactoe.Infrastructure.IntegrationTests.Persistence;

/// <summary>docs/acceptance-criteria/InMemoryGameRepository.md</summary>
public class InMemoryGameRepositoryTests
{
    private readonly IGameRepository _repository = new InMemoryGameRepository();

    private async Task<Game> LoadAsync(GameId id) => (await _repository.GetAsync(id))!;

    private static void AssertSameState(Game expected, Game actual)
    {
        var (e, a) = (expected.ToSnapshot(), actual.ToSnapshot());
        Assert.Equal(e.Id, a.Id);
        Assert.Equal(e.Mode, a.Mode);
        Assert.Equal(e.Difficulty, a.Difficulty);
        Assert.Equal(e.PlayerX, a.PlayerX);
        Assert.Equal(e.PlayerO, a.PlayerO);
        Assert.Equal(e.Cells, a.Cells);
        Assert.Equal(e.CurrentTurn, a.CurrentTurn);
        Assert.Equal(e.Status, a.Status);
        Assert.Equal(e.WinnerId, a.WinnerId);
        Assert.Equal(e.Version, a.Version);
    }

    // ---- Storing and loading ----

    [Fact]
    public async Task IR1_a_created_game_loads_back_with_every_detail()
    {
        var game = GameSeeds.NewBotGame().Play((0, 0), (1, 0), (0, 1), (1, 1), (0, 2));   // X has won

        await _repository.CreateAsync(game);
        var loaded = await LoadAsync(game.Id);

        AssertSameState(game, loaded);
        Assert.Equal(GameStatus.Won, loaded.Status);
        Assert.Equal(game.PlayerX.Id, loaded.Winner?.Id);
    }

    [Fact]
    public async Task IR2_an_unknown_id_loads_as_nothing()
    {
        Assert.Null(await _repository.GetAsync(GameId.New()));
    }

    [Fact]
    public async Task IR3_games_are_kept_side_by_side_and_changing_one_leaves_the_other_alone()
    {
        var first = GameSeeds.NewBotGame();
        var second = GameSeeds.NewFriendGame();
        await _repository.CreateAsync(first);
        await _repository.CreateAsync(second);

        var changed = (await LoadAsync(first.Id)).Play((1, 1));
        await _repository.UpdateAsync(changed);

        AssertSameState(second, await LoadAsync(second.Id));
        Assert.Equal(Marker.X, (await LoadAsync(first.Id)).Board.CellAt(new Position(1, 1)));
    }

    [Fact]
    public async Task IR4_creating_a_game_with_an_existing_id_fails_and_keeps_the_stored_game()
    {
        var game = GameSeeds.NewBotGame();
        await _repository.CreateAsync(game);

        game.Play((1, 1));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _repository.CreateAsync(game));

        Assert.Equal(Board.Empty, (await LoadAsync(game.Id)).Board);
    }

    // ---- Copies, not shared objects ----

    [Fact]
    public async Task IR5_changing_the_object_after_create_does_not_change_what_is_stored()
    {
        var game = GameSeeds.NewBotGame();
        await _repository.CreateAsync(game);

        game.Play((1, 1));

        Assert.Equal(Board.Empty, (await LoadAsync(game.Id)).Board);
    }

    [Fact]
    public async Task IR5_changing_the_object_after_update_does_not_change_what_is_stored()
    {
        var game = GameSeeds.NewFriendGame();
        await _repository.CreateAsync(game);
        var loaded = (await LoadAsync(game.Id)).Play((1, 1));
        await _repository.UpdateAsync(loaded);

        loaded.Play((0, 0));

        var stored = await LoadAsync(game.Id);
        Assert.Equal(Marker.None, stored.Board.CellAt(new Position(0, 0)));
        Assert.Equal(Marker.O, stored.CurrentTurn);
    }

    [Fact]
    public async Task IR6_two_loads_give_independent_objects()
    {
        var game = GameSeeds.NewBotGame();
        await _repository.CreateAsync(game);

        var first = await LoadAsync(game.Id);
        var second = await LoadAsync(game.Id);
        first.Play((1, 1));

        Assert.Equal(Board.Empty, second.Board);
        Assert.Equal(Marker.X, second.CurrentTurn);
    }

    // ---- Versions and conflicts ----

    [Fact]
    public async Task IR7_an_update_stores_the_changes_and_raises_the_version_by_one()
    {
        var game = GameSeeds.NewBotGame();
        await _repository.CreateAsync(game);
        var loaded = (await LoadAsync(game.Id)).Play((1, 1));

        await _repository.UpdateAsync(loaded);

        var stored = await LoadAsync(game.Id);
        Assert.Equal(game.Version + 1, stored.Version);
        Assert.Equal(Marker.X, stored.Board.CellAt(new Position(1, 1)));
        Assert.Equal(game.Version, loaded.Version);   // the passed-in object keeps its old version
    }

    [Fact]
    public async Task IR7_each_update_raises_the_version_by_one()
    {
        var game = GameSeeds.NewFriendGame();
        await _repository.CreateAsync(game);

        await _repository.UpdateAsync((await LoadAsync(game.Id)).Play((0, 0)));
        await _repository.UpdateAsync((await LoadAsync(game.Id)).Play((1, 1)));

        Assert.Equal(game.Version + 2, (await LoadAsync(game.Id)).Version);
    }

    [Fact]
    public async Task IR8_saving_a_stale_version_is_a_conflict_and_the_stored_game_stays()
    {
        var game = GameSeeds.NewFriendGame();
        await _repository.CreateAsync(game);
        var mine = await LoadAsync(game.Id);
        var theirs = await LoadAsync(game.Id);
        await _repository.UpdateAsync(theirs.Play((0, 0)));     // someone else saves first

        var error = await Assert.ThrowsAsync<GameConcurrencyException>(
            () => _repository.UpdateAsync(mine.Play((2, 2))));

        Assert.Equal(game.Id, error.GameId);
        var stored = await LoadAsync(game.Id);
        Assert.Equal(Marker.X, stored.Board.CellAt(new Position(0, 0)));
        Assert.Equal(Marker.None, stored.Board.CellAt(new Position(2, 2)));
        Assert.Equal(game.Version + 1, stored.Version);
    }

    [Fact]
    public async Task IR9_of_many_simultaneous_saves_of_one_version_exactly_one_wins()
    {
        // A race only shows up some of the time, so it is run many times over.
        for (var round = 0; round < Rounds; round++)
            await RaceOnceAsync(saves: 16);
    }

    private const int Rounds = 2000;

    private async Task RaceOnceAsync(int saves)
    {
        var game = GameSeeds.NewFriendGame();
        await _repository.CreateAsync(game);
        var copies = new List<Game>();
        for (var i = 0; i < saves; i++)
            copies.Add((await LoadAsync(game.Id)).Play((i % 3, i / 3 % 3)));

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var racing = copies.Select(copy => Task.Run(async () =>
        {
            await start.Task;                                   // all saves are released together
            try { await _repository.UpdateAsync(copy); return true; }
            catch (GameConcurrencyException) { return false; }
        })).ToList();
        start.SetResult();
        var outcomes = await Task.WhenAll(racing);

        Assert.Equal(1, outcomes.Count(won => won));
        Assert.Equal(game.Version + 1, (await LoadAsync(game.Id)).Version);
    }

    [Fact]
    public async Task IR10_updating_a_game_that_is_not_stored_is_not_found_and_does_not_create_it()
    {
        var neverCreated = GameSeeds.NewBotGame();

        var error = await Assert.ThrowsAsync<GameNotFoundException>(() => _repository.UpdateAsync(neverCreated));

        Assert.Equal(neverCreated.Id, error.GameId);
        Assert.Null(await _repository.GetAsync(neverCreated.Id));
    }
}
