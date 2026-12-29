using System;
using BeaverLibrary;
static class WorkGoalsTests
{
    internal static void Run(Action<bool, string> check)
    {
        double[] hours = {16, 15.68, 15.36, 15.04, 14.72, 14.4, 14.08, 13.76, 13.44, 13.12, 12.8};
        double[] speed = {1, 1.0204081632653061, 1.0416666666666667, 1.0638297872340425,
            1.0869565217391304, 1.1111111111111112, 1.1363636363636365, 1.1627906976744187,
            1.1904761904761905, 1.2195121951219512, 1.25};
        for (int l = 0; l <= 10; ++l)
        {
            check(Math.Abs(WorkGoals.Hours(16, l) - hours[l]) < 1e-10, "linear shift L" + l);
            check(Math.Abs(WorkGoals.Speed(l) - speed[l]) < 1e-10, "linear speed L" + l);
            check(Math.Abs(WorkGoals.Hours(16, l) * WorkGoals.Speed(l) - 16) < 1e-10, "base output L" + l);
        }
        var goal = new ShiftGoal(); goal.Plan("Mill", 244, 16, 10);
        check(Math.Abs(goal.ClockOff - 256.8) < 1e-10, "absolute deadline");
        var restored = ShiftGoal.Decode(goal.Encode());
        check(restored.Encode() == goal.Encode(), "midshift save preserves goal");
        foreach (bool enabled in new[] {false, true})
        foreach (bool full in new[] {false, true})
        foreach (bool bot in new[] {false, true})
        foreach (double now in new[] {243, 244, 256.79, 256.8, 259.99, 260, 280.8})
            check(restored.Due(now, enabled, full, bot) == (enabled && !full && !bot && now >= 256.8 && now < 260), "clock decision");
        check(!new ShiftGoal().Due(0, true, false, false), "no plan is full shift");
        foreach (string bad in new[] {"invalid", "TWlsbA==|NaN|260|256.8", "TWlsbA==|244|270|256.8", "TWlsbA==|244|260|243"})
        {
            bool rejected = false; try { ShiftGoal.Decode(bad); } catch { rejected = true; }
            check(rejected, "reject malformed clock save");
        }
        float total = 0; int adds = 0, removes = 0;
        Action<float> add = d => { total += d; ++adds; };
        Action<float> remove = d => { total -= d; ++removes; };
        var ledger = new AppliedWorkSpeed();
        ledger.Set(.25f, add, remove); ledger.Set(.25f, add, remove);
        check(total == .25f && adds == 1 && removes == 0, "bonus never applied twice");
        ledger.Set(.125f, add, remove);
        check(total == .125f && adds == 2 && removes == 1, "change removes exact old delta");
        ledger.Set(0, add, remove); ledger.Set(0, add, remove);
        check(total == 0 && removes == 2, "disable/unemployment removes once");
        ledger.Set(.25f, add, remove);
        // Game starts with no bonuses after reload; the ledger must also start empty.
        total = 0; ledger = new AppliedWorkSpeed(); ledger.Set(.25f, add, remove); ledger.Set(.25f, add, remove);
        check(total == .25f && adds == 4, "reload applies current bonus exactly once");
        ledger.Set(0, add, remove); ledger.Set(.25f, add, remove);
        check(total == .25f && removes == 3, "job replacement removes and reapplies");
        bool failed = false; try { ledger.Set(.1f, add, _ => throw new Exception("stock failure")); } catch { failed = true; }
        check(failed && ledger.Delta == .25f, "failed removal retains bookkeeping");
        ledger.Set(0, add, remove);
        try { ledger.Set(.1f, _ => throw new Exception("stock failure"), remove); } catch { }
        check(ledger.Delta == 0 && total == 0, "failed add remains unapplied");
        Console.WriteLine("Goals: linear L0–10 table, output identity, saved deadlines, setting/full-shift/bot decisions, bonus lifecycle");
    }
}
