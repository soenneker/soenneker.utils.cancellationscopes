using System.Threading;

namespace Soenneker.Utils.CancellationScopes;

internal class CancellationGeneration : CancellationTokenSource
{
    // Cache before publication so concurrent readers never query a disposed source.
    internal readonly CancellationToken CachedToken;

    internal CancellationGeneration(bool disposed = false) => CachedToken = disposed ? CancellationToken.None : Token;
}
