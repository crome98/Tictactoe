namespace Tictactoe.Application.Common.Interfaces;

/// <summary>
/// A use case that answers. Callers (Api endpoints, the bot-turn scheduler) depend on this interface;
/// the classes are internal and created only by the DI container (docs/acceptance-criteria/ApplicationServices.md).
/// </summary>
public interface IUseCase<in TRequest, TResponse>
{
    Task<TResponse> ExecuteAsync(TRequest request, CancellationToken cancellationToken = default);
}

/// <summary>A use case that returns nothing (its result, if any, is pushed).</summary>
public interface IUseCase<in TRequest>
{
    Task ExecuteAsync(TRequest request, CancellationToken cancellationToken = default);
}
