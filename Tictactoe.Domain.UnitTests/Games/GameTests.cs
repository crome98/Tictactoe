using Tictactoe.Domain.Games;

namespace Tictactoe.Domain.UnitTests.Games;

public class GameTests
{
    private static Player Human(Marker marker, string name = "Nova Fox") => Player.Create(name, marker, PlayerKind.Human);
    private static Player Bot() => Player.Create("Unit Kestrel", Marker.O, PlayerKind.Bot);

    private static Game NewFriendGame() =>
        Game.Create(GameSettings.VsFriend(), Human(Marker.X), Human(Marker.O, "Ember Lynx"));

    private static Game NewBotGame(Difficulty difficulty = Difficulty.Hard) =>
        Game.Create(GameSettings.VsBot(difficulty), Human(Marker.X), Bot());

    /// <summary>Plays the given cells in turn order, X first, asserting each move is accepted.</summary>
    private static void Play(Game game, params (int Row, int Col)[] moves)
    {
        foreach (var (row, col) in moves)
        {
            var result = game.MakeMove(game.CurrentPlayer().Id, new Position(row, col));
            Assert.True(result.Accepted, $"Move ({row}, {col}) was rejected: {result.Rejection}");
        }
    }

    // ---- Creating a game ----

    [Fact]
    public void A_new_game_starts_empty_in_progress_with_X_to_move()
    {
        var game = NewFriendGame();

        Assert.Equal(Board.Empty, game.Board);
        Assert.Equal(GameStatus.InProgress, game.Status);
        Assert.Equal(Marker.X, game.CurrentTurn);
        Assert.Equal(game.PlayerX, game.CurrentPlayer());
        Assert.Null(game.Winner);
        Assert.Equal(9, game.LegalMoves().Count);
        Assert.Equal(0, game.Version);
    }

    [Fact]
    public void A_bot_game_keeps_its_settings_and_players()
    {
        var x = Human(Marker.X);
        var o = Bot();

        var game = Game.Create(GameSettings.VsBot(Difficulty.Normal), x, o);

        Assert.Equal(GameSettings.VsBot(Difficulty.Normal), game.Settings);
        Assert.Equal(x, game.PlayerX);
        Assert.Equal(o, game.PlayerO);
    }

    [Fact]
    public void Each_new_game_has_its_own_identity()
    {
        Assert.NotEqual(NewFriendGame().Id, NewFriendGame().Id);
    }

    [Fact]
    public void Player_X_must_play_X()
    {
        Assert.Throws<ArgumentException>(() =>
            Game.Create(GameSettings.VsFriend(), Human(Marker.O), Human(Marker.O)));
    }

    [Fact]
    public void Player_O_must_play_O()
    {
        Assert.Throws<ArgumentException>(() =>
            Game.Create(GameSettings.VsFriend(), Human(Marker.X), Human(Marker.X)));
    }

    [Fact]
    public void In_a_bot_game_the_human_is_X_and_the_bot_is_O()
    {
        var botAsX = Player.Create("Unit Kestrel", Marker.X, PlayerKind.Bot);

        Assert.Throws<ArgumentException>(() =>
            Game.Create(GameSettings.VsBot(Difficulty.Hard), botAsX, Bot()));
        Assert.Throws<ArgumentException>(() =>
            Game.Create(GameSettings.VsBot(Difficulty.Hard), Human(Marker.X), Human(Marker.O)));
    }

    [Fact]
    public void A_friend_game_has_no_bot()
    {
        Assert.Throws<ArgumentException>(() =>
            Game.Create(GameSettings.VsFriend(), Human(Marker.X), Bot()));
    }

    // ---- Making moves ----

    [Fact]
    public void An_accepted_move_places_the_marker_and_passes_the_turn()
    {
        var game = NewFriendGame();

        var result = game.MakeMove(game.PlayerX.Id, new Position(1, 1));

        Assert.True(result.Accepted);
        Assert.Null(result.Rejection);
        Assert.Equal(Marker.X, game.Board.CellAt(new Position(1, 1)));
        Assert.Equal(Marker.O, game.CurrentTurn);
        Assert.Equal(game.PlayerO, game.CurrentPlayer());
        Assert.DoesNotContain(new Position(1, 1), game.LegalMoves());
    }

    [Fact]
    public void Moving_out_of_turn_is_rejected_and_changes_nothing()
    {
        var game = NewFriendGame();

        var result = game.MakeMove(game.PlayerO.Id, new Position(0, 0));

        Assert.False(result.Accepted);
        Assert.Equal(MoveRejection.NotYourTurn, result.Rejection);
        Assert.Equal(Board.Empty, game.Board);
        Assert.Equal(Marker.X, game.CurrentTurn);
    }

    [Fact]
    public void A_player_cannot_move_twice_in_a_row()
    {
        var game = NewFriendGame();
        Play(game, (0, 0));

        var result = game.MakeMove(game.PlayerX.Id, new Position(1, 1));

        Assert.Equal(MoveRejection.NotYourTurn, result.Rejection);
    }

    [Fact]
    public void Someone_who_is_not_in_the_game_cannot_move()
    {
        var game = NewFriendGame();

        var result = game.MakeMove(PlayerId.New(), new Position(0, 0));

        Assert.Equal(MoveRejection.NotYourTurn, result.Rejection);
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(0, 3)]
    [InlineData(-1, 0)]
    [InlineData(5, 7)]
    public void A_move_off_the_board_is_rejected_and_changes_nothing(int row, int col)
    {
        var game = NewFriendGame();

        var result = game.MakeMove(game.PlayerX.Id, new Position(row, col));

        Assert.Equal(MoveRejection.OutOfBounds, result.Rejection);
        Assert.Equal(Board.Empty, game.Board);
        Assert.Equal(Marker.X, game.CurrentTurn);
    }

    [Fact]
    public void A_move_on_a_taken_cell_is_rejected_and_changes_nothing()
    {
        var game = NewFriendGame();
        Play(game, (1, 1));
        var boardBefore = game.Board;

        var result = game.MakeMove(game.PlayerO.Id, new Position(1, 1));

        Assert.Equal(MoveRejection.CellOccupied, result.Rejection);
        Assert.Equal(boardBefore, game.Board);
        Assert.Equal(Marker.O, game.CurrentTurn);
    }

    [Fact]
    public void Bot_moves_follow_the_same_rules_as_human_moves()
    {
        var game = NewBotGame();
        Play(game, (0, 0));

        var offBoard = game.MakeMove(game.PlayerO.Id, new Position(5, 7));
        var taken = game.MakeMove(game.PlayerO.Id, new Position(0, 0));
        var valid = game.MakeMove(game.PlayerO.Id, new Position(2, 2));

        Assert.Equal(MoveRejection.OutOfBounds, offBoard.Rejection);
        Assert.Equal(MoveRejection.CellOccupied, taken.Rejection);
        Assert.True(valid.Accepted);
    }

    // ---- Winning and drawing ----

    [Fact]
    public void Three_in_a_row_wins_the_game_for_the_mover()
    {
        var game = NewFriendGame();

        // X: (0,0) (0,1) (0,2)   O: (1,0) (1,1)
        Play(game, (0, 0), (1, 0), (0, 1), (1, 1), (0, 2));

        Assert.Equal(GameStatus.Won, game.Status);
        Assert.Equal(game.PlayerX, game.Winner);
        Assert.Empty(game.LegalMoves());
    }

    [Fact]
    public void Player_O_can_win_too()
    {
        var game = NewFriendGame();

        // X: (0,0) (0,1) (2,2)   O: (1,0) (1,1) (1,2)
        Play(game, (0, 0), (1, 0), (0, 1), (1, 1), (2, 2), (1, 2));

        Assert.Equal(GameStatus.Won, game.Status);
        Assert.Equal(game.PlayerO, game.Winner);
    }

    [Fact]
    public void A_full_board_without_a_line_is_a_draw()
    {
        var game = NewFriendGame();

        // Final board:  X O X / X O O / O X X
        Play(game, (0, 0), (0, 1), (0, 2), (1, 1), (1, 0), (1, 2), (2, 1), (2, 0), (2, 2));

        Assert.Equal(GameStatus.Draw, game.Status);
        Assert.Null(game.Winner);
        Assert.Empty(game.LegalMoves());
    }

    [Fact]
    public void A_win_on_the_last_cell_is_a_win_not_a_draw()
    {
        var game = NewFriendGame();

        // Final board:  X O X / O X O / O X X  -> X completes the main diagonal on the 9th move
        Play(game, (0, 0), (0, 1), (0, 2), (1, 0), (1, 1), (1, 2), (2, 1), (2, 0), (2, 2));

        Assert.Equal(GameStatus.Won, game.Status);
        Assert.Equal(game.PlayerX, game.Winner);
    }

    [Fact]
    public void No_move_is_accepted_after_the_game_is_over()
    {
        var game = NewFriendGame();
        Play(game, (0, 0), (1, 0), (0, 1), (1, 1), (0, 2));
        var boardBefore = game.Board;

        var result = game.MakeMove(game.CurrentPlayer().Id, new Position(2, 2));

        Assert.Equal(MoveRejection.GameOver, result.Rejection);
        Assert.Equal(boardBefore, game.Board);
        Assert.Equal(GameStatus.Won, game.Status);
    }

    // ---- Restarting ----

    [Fact]
    public void Restart_after_a_win_starts_a_fresh_round()
    {
        var game = NewFriendGame();
        Play(game, (0, 0), (1, 0), (0, 1), (1, 1), (0, 2));

        game.Restart();

        Assert.Equal(Board.Empty, game.Board);
        Assert.Equal(GameStatus.InProgress, game.Status);
        Assert.Equal(Marker.X, game.CurrentTurn);
        Assert.Null(game.Winner);
        Assert.Equal(9, game.LegalMoves().Count);
    }

    [Fact]
    public void Restart_is_allowed_in_the_middle_of_a_game()
    {
        var game = NewFriendGame();
        Play(game, (0, 0), (1, 1));

        game.Restart();

        Assert.Equal(Board.Empty, game.Board);
        Assert.Equal(Marker.X, game.CurrentTurn);
    }

    [Fact]
    public void Restart_keeps_the_game_players_and_settings()
    {
        var game = NewBotGame(Difficulty.Normal);
        var (id, x, o, settings) = (game.Id, game.PlayerX, game.PlayerO, game.Settings);
        Play(game, (0, 0));

        game.Restart();

        Assert.Equal(id, game.Id);
        Assert.Equal(x, game.PlayerX);
        Assert.Equal(o, game.PlayerO);
        Assert.Equal(settings, game.Settings);
    }

    [Fact]
    public void After_restart_the_human_moves_first_again_in_a_bot_game()
    {
        var game = NewBotGame();
        Play(game, (0, 0), (1, 1));

        game.Restart();

        Assert.Equal(game.PlayerX, game.CurrentPlayer());
        Assert.Equal(PlayerKind.Human, game.CurrentPlayer().Kind);
    }

    // ---- Snapshots ----

    [Fact]
    public void A_game_rebuilt_from_its_snapshot_continues_where_it_left_off()
    {
        var game = NewBotGame(Difficulty.Normal);
        Play(game, (0, 0), (1, 1), (0, 1));

        var restored = Game.FromSnapshot(game.ToSnapshot());

        Assert.Equal(game.Id, restored.Id);
        Assert.Equal(game.Settings, restored.Settings);
        Assert.Equal(game.PlayerX, restored.PlayerX);
        Assert.Equal(game.PlayerO, restored.PlayerO);
        Assert.Equal(game.PlayerO.DisplayName, restored.PlayerO.DisplayName);
        Assert.Equal(game.Board, restored.Board);
        Assert.Equal(game.CurrentTurn, restored.CurrentTurn);
        Assert.Equal(game.Status, restored.Status);

        // It plays on with the same rules: O blocks the top row.
        Assert.True(restored.MakeMove(restored.PlayerO.Id, new Position(0, 2)).Accepted);
    }

    [Fact]
    public void A_finished_game_keeps_its_winner_through_a_snapshot()
    {
        var game = NewFriendGame();
        Play(game, (0, 0), (1, 0), (0, 1), (1, 1), (0, 2));

        var restored = Game.FromSnapshot(game.ToSnapshot());

        Assert.Equal(GameStatus.Won, restored.Status);
        Assert.Equal(restored.PlayerX, restored.Winner);
    }

    [Fact]
    public void A_snapshot_carries_the_version()
    {
        var snapshot = NewFriendGame().ToSnapshot() with { Version = 7 };

        Assert.Equal(7, Game.FromSnapshot(snapshot).Version);
    }

    [Fact]
    public void Changing_a_game_does_not_change_a_snapshot_taken_earlier()
    {
        var game = NewFriendGame();
        var before = game.ToSnapshot();

        Play(game, (1, 1));

        Assert.Equal(Board.Empty, Game.FromSnapshot(before).Board);
    }
}
