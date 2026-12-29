using System;
using BeaverLibrary;
static class DebugDaySummaryTests
{
    internal static void Run(Action<bool, string> check)
    {
        var s = new DebugDaySummary();
        check(s.Roll(4) == null, "summary: first roll has nothing to report");
        // Same key twice: counted twice, one line. A new state of the same workplace is a new key.
        check(s.Note("blocked", "w1", "w1:True"), "summary: first blocked=True line");
        check(!s.Note("blocked", "w1", "w1:True"), "summary: repeat key gives no line");
        check(s.Note("blocked", "w1", "w1:False"), "summary: blocked=False is its own first line");
        check(s.Events("blocked") == 3 && s.Ids("blocked") == 1 && s.Lines("blocked") == 2, "summary: blocked counts 3 events, 1 id, 2 lines");
        // Cap: only FirstLinesPerKind first-occurrence lines per kind, but forced lines always pass.
        int lines = 0;
        for (int i = 0; i < 50; i++) if (s.Note("critical", "b" + i, "b" + i + ":Hunger:True")) lines++;
        check(lines == DebugDaySummary.FirstLinesPerKind, "summary: first-occurrence lines capped per kind");
        check(s.Note("critical", "b7", "b7:Hunger:True", force: true), "summary: forced line passes the cap and the repeat");
        check(s.Events("critical") == 51 && s.Ids("critical") == 50, "summary: capped events are still counted");
        int uncapped = 0;
        for (int i = 0; i < 50; i++) if (s.Note("open", "x" + i, "x" + i, cap: int.MaxValue)) uncapped++;
        check(uncapped == 50, "summary: a kind with no cap logs every first occurrence");
        int details = 0;
        for (int i = 0; i < 10; i++) if (s.SettleDetail(false)) details++;
        check(details == DebugDaySummary.SettleDetailsPerDay && s.SettleDetail(true), "summary: settle details 3 per day, forced always");
        check(s.Roll(4) == null, "summary: same day gives no summary");
        var text = s.Roll(5);
        check(text == "[BeaverLibrary] day summary: day=4, blocked: events=3 ids=1 lines=2, critical: events=51 ids=50 lines=21, open: events=50 ids=50 lines=50", "summary: line text " + text);
        check(s.Events("critical") == 0 && s.SettleDetail(false) && s.Note("blocked", "w1", "w1:True"), "summary: new day resets counts, details and keys");
        check(s.Roll(6) != null && s.Roll(7) == null, "summary: empty day gives no line");

        var t = new SettleTotals();
        t.Add(10, 12.5, 8, 1, 0.5, 0);
        t.Add(20, 19, 2, 0, 3, 4);
        check(t.Beavers == 2 && Math.Abs(t.XpGained - 2.5) < 1e-9 && Math.Abs(t.XpLost - 1) < 1e-9, "settle totals: gained and lost apart");
        check(t.Text() == "logged=2 xpGained=2.50 xpLost=1.00 workH=10.00 blockedH=1.00 ownIdleH=3.50 studyH=4.00", "settle totals: text " + t.Text());
    }
}
