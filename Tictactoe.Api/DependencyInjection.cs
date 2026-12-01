using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Routing;
using Tictactoe.Api.Errors;
using Tictactoe.Api.Realtime;
using Tictactoe.Application.Common.Interfaces;

namespace Tictactoe.Api;

/// <summary>Registers what the web layer owns: JSON shape, error handling, OpenAPI, and the SignalR push channel.</summary>
public static class DependencyInjection
{
    public static IServiceCollection AddWebServices(this IServiceCollection services)
    {
        // GA-1: camelCase (default) and enums as strings only; a number or unknown name is a 400 (GA-8).
        services.ConfigureHttpJsonOptions(json =>
            json.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));

        // Bad input always goes through the exception handler, so it gets problem details like every other error.
        services.Configure<RouteHandlerOptions>(routes => routes.ThrowOnBadRequest = true);
        services.AddProblemDetails();
        services.AddExceptionHandler<ApiExceptionHandler>();

        // Our DTOs have exactly the listed properties; saying so keeps the generated TypeScript client free of
        // "[key: string]: any" index signatures (ClientSetup.md CS-1b, CS-7).
        // No "servers" entry either: the generated client calls relative URLs (same origin, through the dev proxy).
        services.AddOpenApi(options =>
        {
            options.AddSchemaTransformer((schema, _, _) =>
            {
                if (schema.Properties is { Count: > 0 })
                    schema.AdditionalPropertiesAllowed = false;
                return Task.CompletedTask;
            });
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Servers?.Clear();
                return Task.CompletedTask;
            });
        });

        // Push channel: same JSON shape as the REST API (camelCase is the default; enums as strings).
        services.AddSignalR().AddJsonProtocol(json =>
            json.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
        services.AddSingleton<IGameNotifier, SignalRGameNotifier>();
        return services;
    }
}
