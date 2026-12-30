using System;
using System.Threading;
using System.Threading.Tasks;

namespace Weigh_Chemical_LVL.Cls
{
    // Finish the active read, skip superseded requests, then load the latest selection.
    internal sealed class LatestLoadQueue
    {
        private readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);
        private int version;
        private int pending;
        public bool IsBusy { get { return Volatile.Read(ref pending) > 0; } }
        public void Invalidate() { Interlocked.Increment(ref version); }
        public bool IsCurrent(int request) { return request == Volatile.Read(ref version); }

        public async Task<bool> RunAsync(Func<int, Task<bool>> load)
        {
            Interlocked.Increment(ref pending);
            int request = Interlocked.Increment(ref version);
            await gate.WaitAsync();
            try
            {
                if (!IsCurrent(request)) return false;
                bool loaded = await load(request);
                return loaded && IsCurrent(request);
            }
            finally { Interlocked.Decrement(ref pending); gate.Release(); }
        }
    }
}
