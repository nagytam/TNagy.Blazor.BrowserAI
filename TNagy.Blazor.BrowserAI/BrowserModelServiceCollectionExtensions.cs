using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TNagy.Blazor.BrowserAI.Mcp;
using TNagy.Blazor.BrowserAI.Providers;
using TNagy.Blazor.BrowserAI.Runtime;

namespace TNagy.Blazor.BrowserAI;

public static class BrowserModelServiceCollectionExtensions
{
    /// <summary>
    /// Registers the browser model services. The services are scoped: in Blazor Server each circuit has its own loaded model,
    /// and in Blazor WebAssembly the scope is the app. Requires IJSRuntime, which Blazor provides.
    /// </summary>
    public static IServiceCollection AddBrowserModels(this IServiceCollection services, Action<BrowserModelOptions>? configure = null)
    {
        var options = new BrowserModelOptions();
        configure?.Invoke(options);
        // Written as "is valid" rather than "is not invalid", so NaN is refused too: every comparison with NaN is false.
        if (!(options.MemoryBudgetFraction > 0 && options.MemoryBudgetFraction <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(configure), options.MemoryBudgetFraction, "MemoryBudgetFraction must be above 0 and at most 1.");
        }

        if (options.AssumedDeviceMemoryGb is double assumed && !(assumed > 0 && double.IsFinite(assumed)))
        {
            throw new ArgumentOutOfRangeException(nameof(configure), assumed, "AssumedDeviceMemoryGb must be a positive number of GB, or null.");
        }

        services.TryAddSingleton(options);

        // The model service and the endpoint registry list models through HttpClient. Blazor WebAssembly already registers it;
        // Blazor Server does not, so one is added here, scoped like the other services.
        services.TryAddScoped(_ => new HttpClient());

        services.TryAddScoped<IBrowserAiRuntime, BrowserAiRuntime>();
        services.TryAddScoped<IBrowserModelService, BrowserModelService>();
        services.TryAddScoped<IOpenAiEndpoints, OpenAiEndpointRegistry>();
        services.TryAddScoped<IMcpServers, McpServerRegistry>();
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IBrowserRuntimeProvider, PromptApiRuntimeProvider>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IBrowserRuntimeProvider, WebLlmRuntimeProvider>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IBrowserRuntimeProvider, TransformersRuntimeProvider>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IBrowserRuntimeProvider, LiteRtLmRuntimeProvider>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IBrowserRuntimeProvider, WllamaRuntimeProvider>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IBrowserRuntimeProvider, WebNnRuntimeProvider>());
        return services;
    }
}
