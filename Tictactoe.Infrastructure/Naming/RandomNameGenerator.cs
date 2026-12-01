using Tictactoe.Application.Common.Interfaces;
using Tictactoe.Domain.Games;

namespace Tictactoe.Infrastructure.Naming;

/// <summary>
/// Random two-word display names: "Descriptor Animal" for humans, "Machine-word Animal" for bots.
/// Stateless and thread-safe (Random.Shared). Acceptance criteria: docs/acceptance-criteria/RandomNameGenerator.md.
/// </summary>
internal sealed class RandomNameGenerator : INameGenerator
{
    private static readonly string[] Descriptors =
        ["Nova", "Ember", "Frost", "Solar", "Lunar", "Comet", "Aurora", "Echo",
         "Drift", "Storm", "Nimbus", "Quartz", "Cinder", "Halo", "Polar", "Zephyr"];

    private static readonly string[] MachineWords =
        ["Unit", "Core", "Byte", "Node", "Servo", "Proto", "Vector", "Cipher"];

    private static readonly string[] Animals =
        ["Fox", "Lynx", "Kestrel", "Otter", "Falcon", "Heron", "Orca", "Raven",
         "Wolf", "Hare", "Owl", "Puma", "Ibis", "Marten", "Stoat", "Panda"];

    public string Generate(PlayerKind kind)
    {
        var first = kind == PlayerKind.Bot ? MachineWords : Descriptors;
        return $"{Pick(first)} {Pick(Animals)}";
    }

    private static string Pick(string[] words) => words[Random.Shared.Next(words.Length)];
}
