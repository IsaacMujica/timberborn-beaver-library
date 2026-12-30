using System;
using System.IO;
using System.Text;
using BeaverLibrary;
static class Program
{
    static int checks;
    static void Check(bool pass, string name) { if (!pass) throw new Exception(name); ++checks; }
    static void Near(double actual, double expected, string name) => Check(Math.Abs(actual - expected) < 1e-7, name + ": " + actual);
    static void LedgerTests()
    {
        KnowledgeData New() { var d = new KnowledgeData { Stats = new BeaverStats() }; d.Start(0); return d; }
        var work = New(); work.Change(0, new Activity { Job = "Mill", Workplace = "1", Employed = true, Working = true, Shift = true });
        work.Settle(16, 10, 16, _ => false); Near(work.Find("Mill").Xp, 15, "event ledger full shift");
        work.Change(16, new Activity { Job = "Mill", Library = "L", Employed = true });
        work.Settle(18, 10, 16, _ => false); Near(work.Find("Mill").Xp, 39, "night study");
        work.Change(18, new Activity { Job = "Mill", Employed = true });
        work.Settle(24, 10, 16, _ => false); Near(work.Find("Mill").Xp, 39, "night idle ignored");
        work.Change(24, new Activity { Job = "Mill", Workplace = "1", Employed = true, Shift = true, Blocked = true });
        work.Settle(40, 10, 16, _ => true); Near(work.Find("Mill").Xp, 39, "paused workplace no gain no loss");
        work.Change(40, new Activity { Job = "Mill", Workplace = "1", Employed = true, Shift = true });
        work.Settle(56, 10, 16, _ => false); Near(work.Find("Mill").Xp, 23, "own idle loses XP");
        var idle = New(); idle.Change(0, new Activity { Job = "Mill", Employed = true, Shift = true });
        idle.Find("Mill").Xp = 40;
        idle.Settle(8, 10, 16, _ => throw new Exception("known idle consulted legacy callback"));
        Near(idle.Find("Mill").Xp, 32, "employed own idle loses one XP per hour without practice");
        var blocked = New(); blocked.Change(0, new Activity { Job = "Mill", Employed = true, Working = true, Shift = true, Blocked = true });
        blocked.Find("Mill").Xp = 40;
        blocked.Settle(8, 10, 16, _ => throw new Exception("known blocked consulted legacy callback"));
        Near(blocked.Find("Mill").Xp, 40, "known blocked has no loss or practice");
        blocked.Change(8, new Activity { Job = "Mill", Employed = true, Shift = true, Blocked = true });
        blocked.Settle(16, 10, 16, _ => throw new Exception("blocked own idle consulted legacy callback"));
        Near(blocked.Find("Mill").Xp, 40, "blocked wins over own idle");
        var split = New(); var activity = new Activity { Job = "Mill", Workplace = "1", Employed = true, Working = true, Shift = true };
        split.Change(0, activity);
        var stopped = activity.Copy(); stopped.Blocked = true;
        Check(!activity.Same(stopped), "activity equality includes blocked");
        split.Change(4, stopped);
        split.Change(12, activity.Copy());
        Check(split.Periods.Count == 2 && split.Periods[1].Blocked, "blocked change splits and copies span");
        var splitReload = KnowledgeData.Decode(split.Encode());
        Check(splitReload.Periods[1].Blocked && splitReload.Periods[1].BlockedKnown
            && !splitReload.Current.Blocked && splitReload.Current.BlockedKnown, "v4 preserves blocked history and current");
        var blockedReload = KnowledgeData.Decode(blocked.Encode());
        Check(blockedReload.Current.Blocked && blockedReload.Current.BlockedKnown, "v4 preserves blocked current");
        split.Settle(16, 10, 16, _ => throw new Exception("split consulted legacy callback"));
        Near(split.Find("Mill").Xp, 7.5, "working blocked working practices working hours only");
        using (var stream = new MemoryStream())
        {
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                void WriteV3Activity(double start, double end)
                {
                    writer.Write(start); writer.Write(end); writer.Write("Mill"); writer.Write("legacy"); writer.Write("");
                    writer.Write(true); writer.Write(true); writer.Write(false); writer.Write(true);
                    writer.Write(false); writer.Write(true); writer.Write(false); writer.Write(true);
                }
                writer.Write(3); writer.Write(false);
                writer.Write(0); writer.Write(1); writer.Write("Mill"); writer.Write(0d); writer.Write(true);
                WriteV3Activity(4, 0); writer.Write(1); WriteV3Activity(0, 4);
                writer.Write(1); writer.Write("Mill"); writer.Write(40d); writer.Write(0d); writer.Write(false);
                writer.Write(new SchoolProgress().Encode());
            }
            string legacySave = Convert.ToBase64String(stream.ToArray());
            var legacy = KnowledgeData.Decode(legacySave);
            Check(!legacy.Current.BlockedKnown && !legacy.Current.Blocked && !legacy.Periods[0].BlockedKnown
                && !legacy.Periods[0].Blocked, "v3 current and periods have unknown blocked state");
            int calls = 0;
            legacy.Settle(8, 10, 16, id => { Check(id == "legacy", "legacy workplace id"); ++calls; return true; });
            Check(calls == 2, "v3 settlement consults callback for each legacy span");
            Near(legacy.Find("Mill").Xp, 40, "legacy callback blocks practice and loss");
            var legacyWorking = KnowledgeData.Decode(legacySave);
            legacyWorking.Settle(8, 10, 16, _ => false);
            Near(legacyWorking.Find("Mill").Xp, 47.5, "legacy unblocked callback permits practice");
            var legacyCurrent = KnowledgeData.Decode(legacySave);
            var known = legacyCurrent.Current.Copy(); known.BlockedKnown = true;
            legacyCurrent.Change(6, known);
            Check(legacyCurrent.Periods.Count == 2 && legacyCurrent.Current.BlockedKnown,
                "known state closes legacy current even when blocked bool matches");
        }
        var zero = New(); var zeroReload = KnowledgeData.Decode(zero.Encode());
        Check(zeroReload.Stats != null && zeroReload.Stats.Total == 0, "zero-point beaver is initialized after reload");
        var childCopy = KnowledgeData.Decode(work.Encode()); childCopy.Stats.Strength = 3;
        Check(work.Stats.Strength == 0, "adult transfer snapshot is independent");
        var save = work.Encode(); var restored = KnowledgeData.Decode(save); Check(save == restored.Encode(), "persistence round trip");
        var mid = New(); mid.Change(0, new Activity { Job = "Mill", Employed = true, Working = true, Shift = true });
        mid.Change(8, new Activity { Library = "L", Shift = true });
        var reload = KnowledgeData.Decode(mid.Encode()); mid.Settle(16, 10, 16, _ => false); reload.Settle(16, 10, 16, _ => false);
        Check(mid.Encode() == reload.Encode(), "midshift reload equivalence"); Near(mid.Find("Mill").Xp, 103.5, "unemployed study most recent job plus partial practice");
        var bank = New(); bank.Change(0, new Activity { Library = "L", Child = true }); bank.Settle(2, 1, 16, _ => false);
        bank.Change(2, new Activity { Job = "Farm", Employed = true }); Near(bank.Find("Farm").Xp, 12, "General bank transferred");
        for (int i = 0; i < 8; ++i) bank.Change(3 + i, new Activity { Job = "Job" + i, Employed = true });
        Check(bank.Jobs.Count == 5 && bank.Find("Job0") == null && bank.Find("Job7") != null, "five most recent jobs");
        var pendingBank = New(); pendingBank.Change(0, new Activity { Library = "L", Child = true });
        pendingBank.Change(2, new Activity { Job = "Farm", Employed = true, Working = true, Shift = true });
        pendingBank.Settle(18, 1, 16, _ => false); Near(pendingBank.Find("Farm").Xp, 27, "unsettled General time carried to first job");
        var oldJob = New(); oldJob.UseJob("Old", 0).Xp = 90;
        oldJob.Change(0, new Activity { Job = "New", Employed = true });
        oldJob.Settle(8, 10, 16, _ => false); Near(oldJob.Find("Old").Xp, 82, "old jobs decay at night");
        var mentor = New(); mentor.Change(0, new Activity { Library = "L", Employed = true });
        mentor.Change(1, new Activity { Library = "L", Employed = true, Mentor = true });
        mentor.Settle(2, 10, 16, _ => false); Near(mentor.Find("General").Xp, 27, "mentor overlapping hour only");
        var toggle = New(); toggle.Change(0, new Activity { Library = "L" });
        toggle.Change(1, new Activity { Library = "L", Tracking = false });
        toggle.Change(3, new Activity { Library = "L" });
        toggle.Settle(4, 10, 16, _ => false); Near(toggle.Find("General").Xp, 24, "toggle preserves earned hours and skips disabled interval");
        var smart = New(); smart.Stats.Intelligence = 3; smart.Change(0, new Activity { Library = "L" });
        var plain = KnowledgeData.Decode(smart.Encode());
        smart.Settle(1, 10, 16, _ => false); plain.Settle(1, 10, 16, _ => false, statBonuses: false);
        Near(smart.Find("General").Xp, 12 * 1.09, "Intelligence 3 adds 9 % study XP with stat bonuses on");
        Near(plain.Find("General").Xp, 12, "stat bonuses off: Intelligence gives stock study XP");
        bool rejected = false; try { KnowledgeData.Decode("invalid"); } catch (FormatException) { rejected = true; }
        Check(rejected, "reject invalid save");
        var disabled = New(); disabled.Change(0, new Activity { Library = "L", Tracking = false });
        disabled.Settle(16, 10, 16, _ => false); Near(disabled.Find("General").Xp, 0, "disabled time does not backfill");
    }
    static void Main(string[] args)
    {
        checks += StudyTests.Run();
        WorkGoalsTests.Run(Check);
        EngineeringLinkTests.Run(Check);
        StatEffectsTests.Run(Check);
        BeaverStatsApiTests.Run(Check);
        LateSchoolTests.Run(Check);
        Near(XpMath.Threshold(3), 417.25, "L3 cumulative cost");
        Near(XpMath.Delta(0, 1, 0, 10), 12, "one hour of reading");
        Near(XpMath.Delta(0, 1, 0, 10, true), 15, "mentor multiplier");
        Near(XpMath.Delta(0, 1, 0, 35), 6, "age 35");
        Near(XpMath.Delta(0, 1, 0, 45), 3, "age 45");
        Near(XpMath.Delta(0, 1, 0, 10, false, 3), 13.08, "intelligence squared");
        Near(XpMath.Delta(0, 2, 3, 10), 21, "study minus idle");
        Near(XpMath.Delta(XpMath.Threshold(7), 0, 16, 10), 0, "Master freeze");
        Near(XpMath.Delta(0, 0, 16, 30), 0, "age freeze");
        Near(XpMath.Apply(105, true, -16, false), 100, "L1 floor");
        Near(XpMath.Practice(0, 16, 16), 15, "whole-shift practice");
        Near(XpMath.Practice(0, 8, 16), 7.5, "partial-shift practice");
        Near(XpMath.Practice(417, 16, 16), .25, "practice cap");
        Near(XpMath.Apply(415, true, 24, true), 417.25, "unemployed study cap");
        Near(XpMath.Apply(500, true, 24, true), 500, "unemployed high level preserves XP");
        Near(XpMath.Delta(0, 1, 0, 1, false, 0, true), 6, "child reading");
        Check(XpMath.Level(1e9) == 10, "max level");
        int four = 0, int3 = 0, both = 0;
        for (int i = 0; i < 1000000; ++i)
        {
            var s = StatRoll.Roll(i.ToString(System.Globalization.CultureInfo.InvariantCulture), "test-world", false);
            if (s.RolledPoints == 4) ++four;
            if (s.Intelligence == 3) { ++int3; if (s.RolledPoints == 4) ++both; }
            Check(s.Total == s.RolledPoints + (s.Intelligence == 3 ? 1 : 0), "birth bonus");
            Check(s.Intelligence <= 3 && s.Strength <= 3 && s.Stamina <= 3, "stat caps");
        }
        Check(Math.Abs(four / 1000000.0 - .10) < .002, "4-point probability");
        Check(Math.Abs(int3 / 1000000.0 - .05) < .002, "Int-3 probability");
        Check(Math.Abs(both / 1000000.0 - .01) < .002, "joint probability");
        Console.WriteLine($"1,000,000 kit rolls: 4-point {four / 10000.0:F4}%; Int-3 {int3 / 10000.0:F4}%; both {both / 10000.0:F4}% (tolerance Â±0.2 percentage points)");
        for (int i = 0; i < 10000; ++i)
        {
            var a = StatRoll.Roll(i.ToString(), "world", true); var b = StatRoll.Roll(i.ToString(), "world", true);
            Check(a.Total <= 6 && a.RolledPoints >= 1, "starting table");
            Check(a.Intelligence == b.Intelligence && a.Strength == b.Strength && a.Stamina == b.Stamina, "determinism");
        }
        var school = new BeaverStats { Intelligence = 3, Strength = 1, Stamina = 1 };
        school.AwardSchoolPoint(5, true); Check(school.Total == 5, "six days required");
        school.AwardSchoolPoint(6, false); Check(school.Total == 5, "adults cannot gain stats");
        school.AwardSchoolPoint(6, true); Check(school.Keystone && school.Strength == 2, "school Keystone");
        school.AwardSchoolPoint(6, true); Check(school.Total == 6, "school point once");
        var schoolInt = new BeaverStats { Intelligence = 2, Strength = 1, Stamina = 1 };
        schoolInt.AwardSchoolPoint(6, true); Check(schoolInt.Intelligence == 3 && schoolInt.Total == 5, "school Int-3 does not trigger birth bonus");
        var startingKit = new BeaverStats { Intelligence = 2, Strength = 2, Stamina = 2, Starting = true };
        startingKit.AwardSchoolPoint(6, true); Check(startingKit.Total == 6, "starting kit cannot exceed six points");
        LedgerTests();
        SchoolsTests.Run(Check);
        KnowledgeStatsTests.Run(Check);
        JobNamesTests.Run(Check);
        SchoolRegistryTests.Run(Check);
        LibraryRosterTests.Run(Check);
        RecipeKeeperTests.Run(Check);
        UnloadContractTests.Run(Check);
        HallRulesTests.Run(Check);
        SpeedScalingTests.Run(Check);
        ClockGuardTests.Run(Check);
        SettleStepTests.Run(Check);
        DevHelperTests.Run(Check);
        DebugDaySummaryTests.Run(Check);
        PartnerSchoolTests.Run(Check);
        PatchGateTests.Run(Check);
        Console.WriteLine($"PASS: {checks:N0} assertions");
        if (args.Length >= 2 && args[0] == "--hooks") HookContracts.Verify(args[1], args.Length >= 3 ? args[2] : null);
    }
}
