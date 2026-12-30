using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Weigh_Chemical_LVL.Cls;

internal static class LatestLoadQueueTests
{
    private static int checks;
    private static void Check(bool ok, string label) { if (!ok) throw new Exception(label); checks++; }
    private static async Task Run()
    {
        var queue = new LatestLoadQueue();
        var release = new TaskCompletionSource<bool>();
        var calls = new List<int>();
        int active = 0, maxActive = 0;
        var first = queue.RunAsync(async request =>
        {
            calls.Add(1); active++; maxActive = Math.Max(active, maxActive);
            await release.Task; active--; return queue.IsCurrent(request);
        });
        Check(!first.IsCompleted && queue.IsBusy, "Active read yields and is busy");
        var second = queue.RunAsync(request => { calls.Add(2); return Task.FromResult(true); });
        var last = queue.RunAsync(request => { calls.Add(3); active++; maxActive = Math.Max(active, maxActive); active--; return Task.FromResult(true); });
        Check(calls.Count == 1, "Queued selections do not start parallel reads");
        release.SetResult(true);
        var results = await Task.WhenAll(first, second, last);
        Check(!results[0] && !results[1] && results[2], "Only newest selection succeeds");
        Check(calls.Count == 2 && calls[0] == 1 && calls[1] == 3, "Intermediate selection skipped");
        Check(maxActive == 1 && !queue.IsBusy, "At most one active load; busy cleared");
        try { await queue.RunAsync(request => { throw new InvalidOperationException("read failed"); }); throw new Exception("Expected failure"); }
        catch (InvalidOperationException) { checks++; }
        Check(await queue.RunAsync(request => Task.FromResult(true)), "Read failure releases queue");
        var stop = new TaskCompletionSource<bool>();
        var old = queue.RunAsync(async request => { await stop.Task; return true; });
        var waiting = queue.RunAsync(request => { throw new Exception("Invalidated request must not execute"); });
        queue.Invalidate(); stop.SetResult(true);
        Check(!await old && !await waiting && !queue.IsBusy, "Day/building change invalidates active and waiting loads");
        Check(await queue.RunAsync(request => Task.FromResult(true)), "New request works after invalidation");
    }
    public static int Main() { Run().GetAwaiter().GetResult(); Console.WriteLine("Latest load queue: " + checks + " checks passed"); return 0; }
}
