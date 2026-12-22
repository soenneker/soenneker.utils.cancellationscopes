using System.Threading;

namespace Soenneker.Utils.CancellationScopes;

internal sealed class LinkedGeneration : CancellationGeneration
{
    private CancellationTokenRegistration _registration;

    internal LinkedGeneration(CancellationToken parent)
    {
        _registration = parent.UnsafeRegister(static state => ((LinkedGeneration)state!).Cancel(), this);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            // Match linked-source teardown by draining an in-flight parent callback before disposing its target.
            _registration.Dispose();
            _registration = default;
        }

        base.Dispose(disposing);
    }
}
