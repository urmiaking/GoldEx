using GoldEx.Client.Components.Extensions;
using Microsoft.JSInterop;

namespace GoldEx.Tests.Server.Application.Services;

public sealed class BrowserInteropTests
{
    [Test]
    public async Task VoidInteropReturnsFalseOnBrowserFailureAndTrueOnSuccess()
    {
        var runtime = new TestRuntime();
        Assert.That(await ((IJSRuntime)runtime).TryInvokeVoidAsync("print"), Is.True);

        runtime.Failure = new JSException("A browser failure");
        Assert.That(await ((IJSRuntime)runtime).TryInvokeVoidAsync("print"), Is.False);

        runtime.Failure = new JSDisconnectedException("Circuit closed");
        Assert.That(await ((IJSRuntime)runtime).TryInvokeVoidAsync("print"), Is.False);

        runtime.Failure = new TaskCanceledException();
        Assert.That(await ((IJSRuntime)runtime).TryInvokeVoidAsync("print"), Is.False);
    }

    [Test]
    public async Task AFailedModuleCallDoesNotLookLikeAValidFalseResult()
    {
        var module = new TestRuntime();
        Assert.That(await ((IJSObjectReference)module).TryInvokeAsync<bool>("open"), Is.EqualTo((true, false)));

        module.Failure = new JSException("Window could not open");
        Assert.That(await ((IJSObjectReference)module).TryInvokeAsync<bool>("open"), Is.EqualTo((false, false)));
        Assert.That(await ((IJSObjectReference)module).InvokeOrDefaultAsync<string>("lookup"), Is.Null);
    }

    [Test]
    public async Task UnexpectedApplicationErrorsAreNotSwallowed()
    {
        var runtime = new TestRuntime { Failure = new InvalidOperationException("Application logic error") };
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await ((IJSRuntime)runtime).TryInvokeVoidAsync("open"));
    }

    private sealed class TestRuntime : IJSRuntime, IJSObjectReference
    {
        public Exception? Failure { get; set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
            => Failure is null ? ValueTask.FromResult(default(TValue)!) : ValueTask.FromException<TValue>(Failure);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => Failure is null ? ValueTask.FromResult(default(TValue)!) : ValueTask.FromException<TValue>(Failure);

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
