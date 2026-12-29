using System;
using BeaverLibrary;
static class ClockGuardTests
{
    internal static void Run(Action<bool, string> check)
    {
        const double start = 174709.62890625, now = 174709.6249992;
        KnowledgeData Studying()
        {
            var data = new KnowledgeData { Stats = new BeaverStats() };
            data.Start(start);
            data.Change(start, new Activity { Job = "Mill", Employed = true, Library = "L", StudyEnabled = true });
            return data;
        }
        var study = Studying();
        study.Close(now);
        check(study.Current.Start == start && study.Periods.Count == 0, "clock: rounding gap adds no period");
        study.Change(now, new Activity { Job = "Mill", Employed = true, Library = "L", StudyEnabled = true, Mentor = true });
        check(study.Current.Start == start && study.Periods.Count == 0, "clock: change preserves clamped start");
        study.Settle(now, 10, 16, _ => false);
        check(study.Find("Mill").Xp == 0 && study.Periods.Count == 0, "clock: rounding gap earns no XP");
        study.Settle(start, 10, 16, _ => false);
        check(study.Find("Mill").Xp == 0, "clock: repeated rounding calls add no study time");

        var previousWarning = ClockGuard.ClockWarning;
        int warnings = 0;
        ClockGuard.ClockWarning = _ => ++warnings;
        try
        {
            var rollback = Studying();
            rollback.Close(start - 5);
            check(rollback.Current.Start == start - 5 && rollback.Periods.Count == 0, "clock: large rollback resets start");
            rollback.Change(start - 10, new Activity { Job = "Mill", Employed = true, Library = "L", StudyEnabled = true, Mentor = true });
            rollback.Settle(start - 15, 10, 16, _ => false);
            check(rollback.Current.Start == start - 15 && rollback.Find("Mill").Xp == 0
                && rollback.Periods.Count == 0 && warnings == 1, "clock: repeated resets earn no XP and warn once");

            var school = new SchoolProgress();
            school.Track(start, "A");
            school.Track(now, "A");
            int payments = 0;
            check(school.Settle(now, 6, true, (_, _) => { ++payments; return true; }) == 0
                && payments == 0 && warnings == 1, "clock: school rounding gap earns no days or warning");
            school.Track(start - 5, "A");
            school.Track(start - 10, "A");
            check(school.Settle(start - 10, 6, true, (_, _) => { ++payments; return true; }) == 0
                && payments == 0 && warnings == 2, "clock: school resets earn no days and warn once");
        }
        finally { ClockGuard.ClockWarning = previousWarning; }

        check(ClockGuard.Clamp(10 - 0.0039, 10, out bool smallReset) == 10 && !smallReset,
            "clock: small gap clamps to start");
        check(ClockGuard.Clamp(5, 10, out bool largeReset) == 5 && largeReset,
            "clock: large gap resets to now");
        check(ClockGuard.Clamp(11, 10, out bool forwardReset) == 11 && !forwardReset,
            "clock: forward time unchanged");
    }
}
