using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;
using Tictactoe.Infrastructure.Naming;

namespace Tictactoe.Infrastructure.IntegrationTests.Naming;

/// <summary>docs/acceptance-criteria/RandomNameGenerator.md</summary>
public partial class RandomNameGeneratorTests
{
    private const int Samples = 500;

    private readonly INameGenerator _names = new RandomNameGenerator();

    [GeneratedRegex("^[A-Z][a-z]+ [A-Z][a-z]+$")]
    private static partial Regex TwoCapitalisedWords();

    private List<string> Many(PlayerKind kind, int count = Samples) =>
        Enumerable.Range(0, count).Select(_ => _names.Generate(kind)).ToList();

    private static string FirstWord(string name) => name.Split(' ')[0];

    [Fact]
    public void NG1_a_human_gets_two_capitalised_words()
    {
        Assert.All(Many(PlayerKind.Human), name => Assert.Matches(TwoCapitalisedWords(), name));
    }

    [Fact]
    public void NG2_a_bot_gets_two_capitalised_words()
    {
        Assert.All(Many(PlayerKind.Bot), name => Assert.Matches(TwoCapitalisedWords(), name));
    }

    [Fact]
    public void NG2_a_bot_name_starts_with_a_word_no_human_name_starts_with()
    {
        var humanFirstWords = Many(PlayerKind.Human).Select(FirstWord).ToHashSet();
        var botFirstWords = Many(PlayerKind.Bot).Select(FirstWord).ToHashSet();

        Assert.Empty(humanFirstWords.Intersect(botFirstWords));
    }

    [Theory]
    [InlineData(PlayerKind.Human)]
    [InlineData(PlayerKind.Bot)]
    public void NG3_every_name_is_at_most_20_characters(PlayerKind kind)
    {
        Assert.All(Many(kind), name => Assert.True(name.Length <= 20, $"\"{name}\" is {name.Length} characters"));
    }

    [Theory]
    [InlineData(PlayerKind.Human)]
    [InlineData(PlayerKind.Bot)]
    public void NG4_names_vary(PlayerKind kind)
    {
        Assert.True(Many(kind, 100).Distinct().Count() >= 10);
    }

    [Fact]
    public void NG6_simultaneous_calls_all_give_valid_names()
    {
        var names = new ConcurrentBag<string>();

        Parallel.For(0, 2000, i => names.Add(_names.Generate(i % 2 == 0 ? PlayerKind.Human : PlayerKind.Bot)));

        Assert.Equal(2000, names.Count);
        Assert.All(names, name => Assert.Matches(TwoCapitalisedWords(), name));
    }
}
