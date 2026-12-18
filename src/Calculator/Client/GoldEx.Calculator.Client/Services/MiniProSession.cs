using GoldEx.Calculator.Shared;
using Microsoft.AspNetCore.Components.Authorization;

namespace GoldEx.Calculator.Client.Services;

// One auth-state listener per DI scope, shared by all browser-local stores.
public sealed class MiniProSession : IDisposable
{
    private readonly AuthenticationStateProvider _provider;
    private Task<AuthenticationState>? _authState;

    public MiniProSession(AuthenticationStateProvider provider)
    {
        _provider = provider;
        _provider.AuthenticationStateChanged += OnAuthenticationStateChanged;
        try
        {
            Interlocked.CompareExchange(ref _authState, _provider.GetAuthenticationStateAsync(), null);
        }
        catch
        {
            _provider.AuthenticationStateChanged -= OnAuthenticationStateChanged;
            throw;
        }
    }

    public async Task<bool> HasAccessAsync()
    {
        while (true)
        {
            var current = Volatile.Read(ref _authState)!;
            var state = await current;
            if (ReferenceEquals(current, Volatile.Read(ref _authState)))
                return MiniProAccess.HasAccess(state.User);
        }
    }

    private void OnAuthenticationStateChanged(Task<AuthenticationState> state) =>
        Volatile.Write(ref _authState, state);

    public void Dispose() => _provider.AuthenticationStateChanged -= OnAuthenticationStateChanged;
}
