using System;
using System.Threading;

namespace Ustanovshchik
{
    // Keep the bootstrapper self-contained. No dependency DLL can be loaded
    // from the installation directory before the installer has unpacked it.
    internal sealed class CancellationTokenSource
    {
        private volatile bool cancelled;
        public bool IsCancellationRequested => cancelled;
        public CancellationToken Token => new(this);
        public void Cancel() => cancelled = true;
    }

    internal struct CancellationToken
    {
        private readonly CancellationTokenSource? source;
        public CancellationToken(CancellationTokenSource source) { this.source = source; }
        public static CancellationToken None => default;
        public void ThrowIfCancellationRequested()
        {
            if (source?.IsCancellationRequested == true) throw new OperationCanceledException();
        }
    }

    internal static class Task
    {
        public static void Run(Action work) => ThreadPool.QueueUserWorkItem(_ => work());
    }
}
