using Soenneker.Utils.CancellationScopes.Abstract;
using System.Threading;
using System.Threading.Tasks;

namespace Soenneker.Utils.CancellationScopes;

public sealed class CancellationScope : ICancellationScope
{
    private static readonly CancellationGeneration _disposed = new(disposed: true);
    private readonly CancellationToken _linkedToken;
    private CancellationGeneration? _current;

    public CancellationScope() : this(CancellationToken.None)
    {
    }

    public CancellationScope(CancellationToken linkedToken)
    {
        _linkedToken = linkedToken;
    }

    public CancellationToken CancellationToken => (Volatile.Read(ref _current) ?? Initialize()).CachedToken;

    private CancellationGeneration Initialize()
    {
        CancellationGeneration created = CreateGeneration();
        CancellationGeneration? existing = Interlocked.CompareExchange(ref _current, created, null);
        if (existing is null)
            return created;

        // This candidate was never exposed. It only needs to release its parent
        // registration; no application can have registered on its token.
        created.Dispose();
        return existing;
    }

    public void Cancel()
    {
        CancellationGeneration? source = Volatile.Read(ref _current);
        if (source is null || ReferenceEquals(source, _disposed) || source.IsCancellationRequested)
            return;

        try
        {
            source.Cancel();
        }
        catch
        {
            // Preserve best-effort cancellation, including concurrent teardown
            // and exceptions from application cancellation callbacks.
        }
    }

    public ValueTask ResetCancellation()
    {
        CancellationGeneration? previous = Volatile.Read(ref _current);
        if (ReferenceEquals(previous, _disposed))
            return ValueTask.CompletedTask;

        CancellationGeneration created = CreateGeneration();
        while (true)
        {
            CancellationGeneration? observed = Interlocked.CompareExchange(ref _current, created, previous);
            if (ReferenceEquals(observed, previous))
                return previous is null ? ValueTask.CompletedTask : CancellationTeardown.Run(previous);

            previous = observed;
            if (ReferenceEquals(previous, _disposed))
            {
                created.Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }

    public ValueTask DisposeAsync()
    {
        CancellationGeneration? previous = Interlocked.Exchange(ref _current, _disposed);
        return previous is null || ReferenceEquals(previous, _disposed) ? ValueTask.CompletedTask : CancellationTeardown.Run(previous);
    }

    private CancellationGeneration CreateGeneration() =>
        _linkedToken.CanBeCanceled ? new LinkedGeneration(_linkedToken) : new CancellationGeneration();
}
