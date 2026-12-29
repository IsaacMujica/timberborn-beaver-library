using System;
using System.Linq;
using System.Threading.Tasks;
using BeaverLibrary;
using BeaverLibrary.Api;
using BeaverStats = BeaverLibrary.BeaverStats; // the record; BeaverLibrary.Api.BeaverStats is the reader
static class KnowledgeStatsTests
{
    internal static void Run(Action<bool, string> check)
    {
        var random = new Random(106); var stats = new KnowledgeStats();
        check(stats.ApiVersion == 1 && stats.ApiMinorVersion == 2 && stats.Revision == 0, "API initial empty snapshot");
        var beavers = Enumerable.Range(0, 350).Select(i => new KnowledgeData { Stats = StatRoll.Roll(i.ToString(), "stats", i % 2 == 0) }).ToArray();
        int Band(int level) => level == 0 ? 0 : level <= 3 ? 1 : level <= 6 ? 2 : level <= 9 ? 3 : 4;
        int[] Bands(LevelBandCounts c) => new[] { c.Novice, c.Apprentice, c.Journeyman, c.Master, c.Grandmaster };
        double Average(int[] levelCounts) { int total = levelCounts.Sum(); return total == 0 ? 0 : Enumerable.Range(0, levelCounts.Length).Sum(l => (double)l * levelCounts[l]) / total; }
        for (int pass = 0; pass < 25; ++pass)
        {
            foreach (var b in beavers)
            {
                b.Jobs.Clear();
                foreach (int j in Enumerable.Range(0, random.Next(0, 6)))
                    b.Jobs.Add(new JobKnowledge { Name = j == 0 ? "General" : "Job" + j + (random.Next(2) == 0 ? ".Folktails" : ".IronTeeth"), Xp = XpMath.Threshold(random.Next(11)) });
            }
            // Current workplace: none, a job the beaver knows, or a job with no knowledge entry (counts at level 0).
            var currentOf = new string[beavers.Length];
            for (int i = 0; i < beavers.Length; ++i)
                currentOf[i] = beavers[i].Jobs.Count == 0 || random.Next(4) == 0 ? null
                    : random.Next(3) == 0 ? "Ghost.Folktails" : beavers[i].Jobs[random.Next(beavers[i].Jobs.Count)].Name;
            stats.BeginRefresh();
            foreach (int i in Enumerable.Range(0, beavers.Length).OrderBy(_ => random.Next())) stats.AddBeaver(i.ToString("D4"), "Kit " + i, beavers[i], currentOf[i]);
            stats.EndRefresh(pass * 24);
            var overall = new int[5];
            foreach (var b in beavers) ++overall[Band(b.Jobs.Select(j => XpMath.Level(j.Xp)).DefaultIfEmpty(0).Max())];
            check(Bands(stats.GetLevelBands()).SequenceEqual(overall), "overall bands match brute force");
            var names = beavers.SelectMany(b => b.Jobs).Select(j => j.Name).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToArray();
            check(stats.JobCount == names.Length, "job enumeration size");
            for (int n = 0; n < names.Length; ++n)
            {
                check(stats.GetJobTemplateName(n) == names[n], "job enumeration ordinal and exact faction template");
                var expected = Enumerable.Range(0, 5).Select(band => beavers.Count(b => b.Jobs.Any(j => j.Name == names[n] && Band(XpMath.Level(j.Xp)) == band))).ToArray();
                check(Bands(stats.GetLevelBands(names[n])).SequenceEqual(expected), "job bands match brute force");
                check(stats.GetJobDisplayName(n) == BeaverLibrary.JobNames.Humanise(names[n]), "no live registry: display name falls back to the humanised template");
            }
            var jobNames = names.Append("Ghost.Folktails").ToArray();
            foreach (string job in jobNames)
            {
                var expectedAll = new int[11]; var expectedCurrent = new int[11]; int expectedWorkers = 0;
                for (int i = 0; i < beavers.Length; ++i)
                {
                    var entry = beavers[i].Jobs.Find(j => j.Name == job);
                    if (entry != null) ++expectedAll[XpMath.Level(entry.Xp)];
                    if (currentOf[i] == job) { ++expectedWorkers; ++expectedCurrent[entry == null ? 0 : XpMath.Level(entry.Xp)]; }
                }
                check(stats.GetJobLevelCounts(job, false).SequenceEqual(expectedAll), "job level counts match brute force");
                check(stats.GetJobLevelCounts(job, true).SequenceEqual(expectedCurrent), "current job level counts match brute force");
                check(stats.GetJobWorkersNow(job) == expectedWorkers, "workers now match brute force");
                check(Math.Abs(stats.GetJobAverageLevel(job, false) - Average(expectedAll)) < 1e-12 && Math.Abs(stats.GetJobAverageLevel(job, true) - Average(expectedCurrent)) < 1e-12, "average level matches brute force");
                var copy = stats.GetJobLevelCounts(job, false); copy[0] = -99;
                check(stats.GetJobLevelCounts(job, false)[0] == expectedAll[0], "level counts are a fresh copy");
            }
            check(stats.JobCount == names.Length && stats.GetJobAverageLevel("missing", true) == 0 && stats.GetJobLevelCounts("missing", false).Sum() == 0, "ghost-only workplace is not a knowledge job; unknown job is empty");
            for (int stat = 0; stat < 3; ++stat) for (int points = 0; points < 4; ++points)
            {
                int Value(BeaverStats b) => stat == 0 ? b.Intelligence : stat == 1 ? b.Strength : b.Stamina;
                check(stats.GetStatCount((KnowledgeStat)stat, points) == beavers.Count(b => Value(b.Stats) == points), "stat spread matches brute force");
            }
            var keys = Enumerable.Range(0, beavers.Length).Where(i => beavers[i].Stats.Keystone).ToArray();
            check(stats.KeystoneCount == keys.Length, "Keystone count matches brute force");
            for (int k = 0; k < keys.Length; ++k)
                check(stats.GetKeystone(k).EntityId == keys[k].ToString("D4") && stats.GetKeystone(k).Name == "Kit " + keys[k], "Keystone identity and name");
        }
        check(Bands(stats.GetLevelBands("missing")).Sum() == 0, "unknown job is empty");
        var expectedDays = new double[8, 5];
        for (int i = 0; i < 3000; ++i)
        {
            int day = random.Next(8), library = random.Next(3), school = random.Next(3), kits = random.Next(2), grads = random.Next(2);
            double xp = random.Next(100) / 8.0;
            stats.Record(day, xp, library, school, kits, grads);
            expectedDays[day, 0] += xp; expectedDays[day, 1] += library; expectedDays[day, 2] += school; expectedDays[day, 3] += kits; expectedDays[day, 4] += grads;
        }
        check(stats.GetDailyTotals(0).StudyXp == 0, "daily values remain cached until refresh");
        stats.EndRefresh(1000);
        for (int day = 0; day < 8; ++day)
        {
            var d = stats.GetDailyTotals(day);
            check(d.Day == day && d.StudyXp == expectedDays[day, 0] && d.LibraryBooksUsed == expectedDays[day, 1] && d.SchoolBooksUsed == expectedDays[day, 2] && d.KitsWithStudyDays == expectedDays[day, 3] && d.BonusKitsGraduated == expectedDays[day, 4], "daily ledger matches brute force");
        }
        var reloaded = new KnowledgeStats(); reloaded.DecodeDays(stats.EncodeDays()); reloaded.EndRefresh(1001);
        check(reloaded.GetDailyTotals(4).StudyXp == stats.GetDailyTotals(4).StudyXp && reloaded.GetDailyTotals(4).SchoolBooksUsed == stats.GetDailyTotals(4).SchoolBooksUsed, "daily ledger survives reload");
        var loaded = new KnowledgeStats(); loaded.DecodeDays(stats.EncodeDays());
        check(loaded.Revision == 0, "load alone leaves no snapshot");
        loaded.BeginRefresh();
        for (int i = 0; i < beavers.Length; ++i) loaded.AddBeaver(i.ToString("D4"), "Kit " + i, beavers[i]);
        loaded.EndRefresh(1001);
        check(loaded.Revision > 0 && Bands(loaded.GetLevelBands()).Sum() == beavers.Length, "refresh after load gives a revision and every beaver");
        var hoursStats = new KnowledgeStats();
        var goal = new ShiftGoal(); goal.Plan("WoodWorkshop.IronTeeth", 6, 16, 10);
        goal = ShiftGoal.Decode(goal.Encode());
        check(goal.SettleFreeHours(6, true, false, false, goal.Job) == 0, "shift start cannot record free hours");
        double hours = goal.SettleFreeHours(22, true, false, false, goal.Job);
        check(Math.Abs(hours - 3.2) < 1e-9, "saved clock-off vs shift end yields actual planned difference");
        hoursStats.Record(0, freeHours: hours);
        check(hoursStats.GetFreeHoursGained(0) == 0, "free hours wait for snapshot refresh");
        check(ShiftGoal.Decode(goal.Encode()).SettleFreeHours(22, true, false, false, goal.Job) == 0, "saved settlement marker prevents duplicate hours");
        goal.Plan("WoodWorkshop.IronTeeth", 6, 16, 5);
        hoursStats.Record(0, freeHours: goal.SettleFreeHours(22, true, false, false, goal.Job));
        hoursStats.EndRefresh(22);
        check(Math.Abs(hoursStats.GetFreeHoursGained(0) - 4.8) < 1e-9 && hoursStats.GetDailyTotals(0).FreeHoursGained == hoursStats.GetFreeHoursGained(0), "hours add across beavers");
        var hoursReload = new KnowledgeStats(); hoursReload.DecodeDays(hoursStats.EncodeDays()); hoursReload.EndRefresh(23);
        check(hoursReload.GetFreeHoursGained(0) == hoursStats.GetFreeHoursGained(0) && hoursReload.GetFreeHoursGained(9) == 0, "free hours survive reload; missing day zero");
        for (int excluded = 0; excluded < 5; ++excluded)
        {
            goal.Plan("Job", 30, 16, excluded == 4 ? 0 : 10);
            check(goal.SettleFreeHours(46, excluded != 0, excluded == 1, excluded == 2, excluded == 3 ? "" : "Job") == 0, "off/full-shift/ignores-hours/unemployed/novice zero");
            check(goal.SettleFreeHours(46, true, false, false, "Job") == 0, "excluded settlement cannot be counted later");
        }
        goal.Plan("Job", 54, 16, 10);
        var fields = goal.Encode().Split('|');
        var legacyGoal = ShiftGoal.Decode(string.Join("|", fields.Take(4)));
        check(legacyGoal.SettleFreeHours(70, true, false, false, "Job") > 0, "legacy four-field goal loads");
        using (var legacy = new System.IO.MemoryStream())
        {
            using (var writer = new System.IO.BinaryWriter(legacy, System.Text.Encoding.UTF8, true))
            { writer.Write(1); writer.Write(1); writer.Write(2); writer.Write(4.5); writer.Write(2); writer.Write(3); writer.Write(4); writer.Write(5); }
            hoursReload.DecodeDays(Convert.ToBase64String(legacy.ToArray())); hoursReload.EndRefresh(71);
            check(hoursReload.GetDailyTotals(2).StudyXp == 4.5 && hoursReload.GetFreeHoursGained(2) == 0, "v1 daily ledger migrates with zero historical hours");
        }
        hoursStats.Clear(); check(hoursStats.GetFreeHoursGained(0) == 0, "clear resets free hours");
        bool rejected = false; try { reloaded.DecodeDays(Convert.ToBase64String(new byte[8])); } catch (System.IO.InvalidDataException) { rejected = true; }
        check(rejected && reloaded.GetDailyTotals(4).StudyXp == stats.GetDailyTotals(4).StudyXp, "bad statistics save does not erase valid counters");
        bool wrongThread = Task.Run(() => { try { _ = stats.ApiVersion; return false; } catch (InvalidOperationException) { return true; } }).GetAwaiter().GetResult();
        check(wrongThread, "API rejects worker thread");
        void ReadAll()
        {
            _ = stats.ApiVersion; _ = stats.ApiMinorVersion; _ = stats.GetFreeHoursGained(4); _ = stats.Revision; _ = stats.SnapshotHour; _ = stats.GetLevelBands(); _ = stats.GetLevelBands("General");
            _ = stats.GetLevelBands("missing"); _ = stats.GetStatCount(KnowledgeStat.Intelligence, 3); _ = stats.GetDailyTotals(4);
            if (stats.JobCount > 0) _ = stats.GetJobTemplateName(0); if (stats.KeystoneCount > 0) _ = stats.GetKeystone(0);
            _ = stats.GetJobAverageLevel("General", false); _ = stats.GetJobWorkersNow("General"); _ = stats.StudyingNow; _ = stats.LibrarySeatsUsed;
            _ = stats.LibrarySeatsTotal; _ = stats.SchoolCount; _ = stats.KitsInSchoolNow; _ = stats.MaxSchoolDays; _ = stats.StatsBonusesOn;
            _ = stats.GetStatEffectPercent(KnowledgeStat.Strength, 3); if (stats.JobCount > 0) _ = stats.GetJobDisplayName(0);
        }
        for (int i = 0; i < 1000; ++i) ReadAll();
        long before = GC.GetAllocatedBytesForCurrentThread(); for (int i = 0; i < 10000; ++i) ReadAll();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        check(allocated == 0, "API reads allocate zero bytes");
        stats.Activate(); check(ReferenceEquals(KnowledgeStats.Current, stats), "reflection singleton entry point");
        stats.Clear(); check(KnowledgeStats.Current == null && stats.JobCount == 0 && stats.KeystoneCount == 0 && stats.Revision == 0 && stats.GetDailyTotals(4).StudyXp == 0, "Unload clears singleton and cached data");
        var bare = new KnowledgeStats();
        check(bare.StudyingNow == 0 && bare.LibrarySeatsUsed == 0 && bare.LibrarySeatsTotal == 0 && bare.SchoolCount == 0 && bare.KitsInSchoolNow == 0
            && bare.MaxSchoolDays == 0 && bare.GetKitSchoolDays(0) == 0, "null live gives zero live values");
        bool badSchool = false; try { _ = bare.GetSchool(0); } catch (ArgumentOutOfRangeException) { badSchool = true; }
        check(badSchool, "null live has no school rows");
        check(bare.GetStatEffectPercent(KnowledgeStat.Intelligence, 0) == 0 && bare.GetStatEffectPercent(KnowledgeStat.Strength, 1) == 1
            && bare.GetStatEffectPercent(KnowledgeStat.Stamina, 2) == 4 && bare.GetStatEffectPercent(KnowledgeStat.Stamina, 3) == 9, "stat effect percents follow StatEffects");
        check(bare.StatsBonusesOn == ShadowSettings.StatsGiveBonuses, "stat bonus switch mirrors ShadowSettings");
        var live = new KnowledgeStats { Live = new FakeLive() };
        check(live.StudyingNow == 4 && live.LibrarySeatsUsed == 4 && live.LibrarySeatsTotal == 9 && live.SchoolCount == 1 && live.KitsInSchoolNow == 2
            && live.MaxSchoolDays == 6 && live.GetKitSchoolDays(2) == 20, "live values come from the adapter");
        var academy = live.GetSchool(0);
        check(academy.Name == "Academy" && academy.FactionTemplate == "BL_Schoolhouse.IronTeeth" && academy.KitsNow == 2 && academy.Seats == 6
            && academy.TeachersPresent == 3 && academy.TeachersNeeded == 4 && academy.WingsGround == 1 && academy.WingsUpper == 2
            && academy.BooksInStock == 7 && academy.Powered == null, "school fields pass through");
        bool badIndex = false; try { _ = live.GetSchool(1); } catch (ArgumentOutOfRangeException) { badIndex = true; }
        bool badDays = false; try { _ = live.GetKitSchoolDays(7); } catch (ArgumentOutOfRangeException) { badDays = true; }
        check(badIndex && badDays, "school index and kit days are bounded");
        var named = new KnowledgeData { Stats = new BeaverStats() };
        named.Jobs.Add(new JobKnowledge { Name = "WoodWorkshop.IronTeeth", Xp = XpMath.Threshold(2) });
        live.BeginRefresh(); live.AddBeaver("named", "Named", named, "WoodWorkshop.IronTeeth"); live.EndRefresh(0);
        int namedLevel = XpMath.Level(named.Jobs[0].Xp);
        check(live.GetJobDisplayName(0) == "Wood Workshop" && live.GetJobWorkersNow("WoodWorkshop.IronTeeth") == 1
            && live.GetJobLevelCounts("WoodWorkshop.IronTeeth", true)[namedLevel] == 1, "display name from live registry; current workers counted");
        check(live.GetJobAverageLevel("WoodWorkshop.IronTeeth", true) == namedLevel, "average of one beaver is its level");
        for (int childhood = 3; childhood <= 12; ++childhood)
        {
            int partial = (int)Math.Round(4 * childhood / 6.0, MidpointRounding.AwayFromZero);
            int full = childhood;
            check(SchoolMath.Bonus(partial - 1, 6, childhood) == 0 && SchoolMath.Bonus(partial, 6, childhood) == 1 && SchoolMath.Bonus(full, 6, childhood) == 2, "childhood scaling boundary");
            var kit = new KnowledgeData { Stats = new BeaverStats(), SchoolDays = full }; kit.Start(0); kit.CompleteSchooling(true, childhood);
            check(kit.Stats.SchoolPoint && kit.UseJob("IT", 1, true, childhood).Xp == XpMath.Threshold(2), "scaled school point and first job");
            check(KnowledgeData.Decode(kit.Encode()).SchoolDays == full, "scaled attendance reload");
        }
        var progress = new SchoolProgress(); int awards = 0; progress.Track(0, "IT");
        check(progress.Settle(6, 6, true, (_, _) => true, _ => ++awards) == 1 && awards == 1, "one kit award callback");
        check(progress.Settle(7, 6, true, (_, _) => true, _ => ++awards) == 0 && awards == 1, "repeat settlement cannot double count daily kits");
        Console.WriteLine("Knowledge statistics: randomized brute-force bands/spreads/Keystones/days, reload, threading, zero-allocation reads and childhood scaling");
    }
    private sealed class FakeLive : IKnowledgeLive
    {
        public int StudyingNow => 4;
        public int LibrarySeatsUsed => 4;
        public int LibrarySeatsTotal => 9;
        public int SchoolCount => 1;
        public KnowledgeSchool GetSchool(int index) => new KnowledgeSchool("Academy", "BL_Schoolhouse.IronTeeth", 2, 6, 3, 4, 1, 2, 7, null);
        public int KitsInSchoolNow => 2;
        public int MaxSchoolDays => 6;
        public int GetKitSchoolDays(int days) => days * 10;
        public string GetDisplayName(string jobTemplateName) => jobTemplateName == "WoodWorkshop.IronTeeth" ? "Wood Workshop" : null;
    }
}
