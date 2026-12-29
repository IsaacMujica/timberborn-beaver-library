using System;
using BeaverLibrary;
static class BeaverStatsApiTests
{
    public static void Run(Action<bool, string> check)
    {
        int s, st, i;
        check(!BeaverLibrary.Api.BeaverStats.From(null, out s, out st, out i) && s == 0 && st == 0 && i == 0, "no stats record: false, outs 0");
        var stats = new BeaverStats { Strength = 2, Stamina = 1, Intelligence = 3 };
        check(BeaverLibrary.Api.BeaverStats.From(stats, out s, out st, out i) && s == 2 && st == 1 && i == 3, "record: true, points as stored");
        check(BeaverLibrary.Api.BeaverStats.From(new BeaverStats(), out s, out st, out i) && s + st + i == 0, "record with 0 points: still true");
        var m = typeof(BeaverLibrary.Api.BeaverStats).GetMethod("From", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        check(typeof(BeaverLibrary.Api.BeaverStats).IsAbstract && typeof(BeaverLibrary.Api.BeaverStats).IsSealed && m != null, "public static class BeaverLibrary.Api.BeaverStats");
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int n = 0; n < 1000; ++n) BeaverLibrary.Api.BeaverStats.From(stats, out s, out st, out i);
        check(GC.GetAllocatedBytesForCurrentThread() == before, "read allocates nothing");
    }
}
