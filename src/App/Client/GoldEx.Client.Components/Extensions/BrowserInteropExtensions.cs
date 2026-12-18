using Microsoft.JSInterop;

namespace GoldEx.Client.Components.Extensions;

/// <summary>Contains browser-side failures at the call site without swallowing application exceptions.</summary>
public static class BrowserInteropExtensions
{
    public static async ValueTask<bool> TryInvokeVoidAsync(this IJSRuntime runtime, string identifier, params object?[] args)
    {
        try
        {
            await runtime.InvokeVoidAsync(identifier, args);
            return true;
        }
        catch (Exception error) when (HandleInteropFailure(error, identifier))
        {
            return false;
        }
    }

    public static async ValueTask<bool> TryInvokeVoidAsync(this IJSObjectReference module, string identifier, params object?[] args)
    {
        try
        {
            await module.InvokeVoidAsync(identifier, args);
            return true;
        }
        catch (Exception error) when (HandleInteropFailure(error, identifier))
        {
            return false;
        }
    }

    public static async ValueTask<(bool Succeeded, T Value)> TryInvokeAsync<T>(this IJSRuntime runtime, string identifier, params object?[] args)
    {
        try
        {
            return (true, await runtime.InvokeAsync<T>(identifier, args));
        }
        catch (Exception error) when (HandleInteropFailure(error, identifier))
        {
            return (false, default!);
        }
    }

    public static async ValueTask<(bool Succeeded, T Value)> TryInvokeAsync<T>(this IJSObjectReference module, string identifier, params object?[] args)
    {
        try
        {
            return (true, await module.InvokeAsync<T>(identifier, args));
        }
        catch (Exception error) when (HandleInteropFailure(error, identifier))
        {
            return (false, default!);
        }
    }

    public static async ValueTask<T?> InvokeOrDefaultAsync<T>(this IJSRuntime runtime, string identifier, params object?[] args) where T : class
        => (await runtime.TryInvokeAsync<T>(identifier, args)).Value;

    public static async ValueTask<T?> InvokeOrDefaultAsync<T>(this IJSObjectReference module, string identifier, params object?[] args) where T : class
        => (await module.TryInvokeAsync<T>(identifier, args)).Value;

    public static async ValueTask TryDisposeAsync(this IJSObjectReference module)
    {
        try
        {
            await module.DisposeAsync();
        }
        catch (Exception error) when (HandleInteropFailure(error, "dispose"))
        {
        }
    }

    private static bool HandleInteropFailure(Exception error, string identifier)
    {
        if (error is JSDisconnectedException or OperationCanceledException)
            return true;

        if (error is not JSException)
            return false;

        // Log the operation, not its arguments (which can contain invoice or customer data).
        Console.Error.WriteLine($"Browser operation '{identifier}' failed ({error.GetType().Name}).");
        return true;
    }
}
