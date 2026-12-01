using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnit;
using Tictactoe.Application.Common.Interfaces;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace Tictactoe.Application.UnitTests.Setup;

/// <summary>docs/acceptance-criteria/ApplicationServices.md (AS-6)</summary>
public class UseCaseCreationTests
{
    private static readonly System.Reflection.Assembly ApplicationAssembly = typeof(IUseCase<>).Assembly;

    private static readonly Architecture Architecture = new ArchLoader().LoadAssemblies(ApplicationAssembly).Build();

    private static readonly System.Type[] UseCaseTypes = ApplicationAssembly.GetTypes()
        .Where(t => t.IsClass && t.GetInterfaces().Any(i => i.IsGenericType &&
            (i.GetGenericTypeDefinition() == typeof(IUseCase<>) || i.GetGenericTypeDefinition() == typeof(IUseCase<,>))))
        .ToArray();

    [Fact]
    public void AS6_all_seven_use_cases_are_found()
    {
        Assert.Equal(7, UseCaseTypes.Length);   // guards the rules below against checking nothing
    }

    [Fact]
    public void AS6_other_projects_cannot_create_a_use_case_because_it_is_internal()
    {
        Assert.All(UseCaseTypes, t => Assert.False(t.IsPublic, $"{t.Name} should be internal"));
    }

    [Fact]
    public void AS6_inside_application_only_the_di_registration_calls_a_use_case_constructor()
    {
        var useCaseConstructors = MethodMembers().That().AreConstructors()
            .And().AreDeclaredIn(UseCaseTypes);

        Types().That().DoNotHaveFullName(typeof(Tictactoe.Application.DependencyInjection).FullName!)
            .Should().NotCallAny(useCaseConstructors)
            .Check(Architecture);
    }
}
