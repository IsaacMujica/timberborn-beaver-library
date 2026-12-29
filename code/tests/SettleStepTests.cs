using System;
using BeaverLibrary;
static class SettleStepTests
{
    internal static void Run(Action<bool, string> check)
    {
        void Simulate(double step, bool exact)
        {
            var data = new KnowledgeData { Stats = new BeaverStats() };
            var expected = new[] { 15.0, 54.0, 93.0 };
            int shiftEnds = 0;
            void Near(double actual, double wanted, string message) =>
                check(Math.Abs(actual - wanted) <= 1e-6, "settle step: " + step + " h " + message);
            void Settle(double now)
            {
                data.Close(now);
                double end = data.LastCheckpoint, hours = 0;
                foreach (var period in data.Periods)
                {
                    Near(period.Start, end, "contiguous period at " + now);
                    check(period.End > period.Start, "settle step: " + step + " h positive period at " + now);
                    hours += period.End - period.Start; end = period.End;
                }
                Near(end, now, "periods reach settle at " + now);
                Near(hours, now - data.LastCheckpoint, "period hours at " + now);
                data.Settle(now, 10, 18, _ => false);
            }
            void Checkpoint(double now)
            {
                Settle(now);
                double xp = data.Find("Mill").Xp;
                Settle(now);
                Near(data.Find("Mill").Xp, xp, "repeat settle preserves XP at " + now);
            }
            for (int index = 0; ; ++index)
            {
                double now = Math.Round(index * step, 9);
                if (now >= 72) break;
                double hour = now % 24;
                bool shift = hour < 18;
                var activity = new Activity { Job = "Mill", Employed = true, Working = shift, Shift = shift,
                    Library = !shift && hour < 20 ? "L" : "" };
                if (index > 0 && shift != data.Current.Shift)
                {
                    Checkpoint(now);
                    if (!shift)
                    {
                        if (exact && shiftEnds < expected.Length) Near(data.Find("Mill").Xp, expected[shiftEnds], "shift end " + (shiftEnds + 1));
                        ++shiftEnds;
                    }
                    data.Change(now, activity);
                }
                else { data.Change(now, activity); data.Close(now); }
            }
            Checkpoint(72);
            check(shiftEnds == 3, "settle step: " + step + " h three shift ends");
            if (exact) Near(data.Find("Mill").Xp, 117, "XP at 72 h");
        }
        Simulate(1.0, true);
        Simulate(0.05, true);
        Simulate(0.7, false);
    }
}
