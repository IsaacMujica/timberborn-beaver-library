using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BeaverLibrary;

static class LibraryRosterTests
{
    sealed class Visitor
    {
        public string Library = "", Job = "General";
        public int Level;
    }

    public static void Run(Action<bool, string> check)
    {
        for (int level = 0; level <= 10; ++level)
        {
            double old = 0;
            for (int i = 0; i < level; ++i) old += 100 * Math.Pow(1.35, i);
            check(BitConverter.DoubleToInt64Bits(XpMath.Threshold(level)) == BitConverter.DoubleToInt64Bits(old), "threshold bitwise formula equivalence");
        }
        foreach (int invalid in new[] { -1, 11 })
        {
            bool rejected = false;
            try { XpMath.Threshold(invalid); } catch (ArgumentOutOfRangeException) { rejected = true; }
            check(rejected, "threshold bounds preserved");
        }

        var roster = new LibraryRoster<int>();
        roster.Update(1, "A", "Mill", 7);
        check(roster.MentorCount("A", "Mill") == 1 && !roster.HasMentor(1, "A", "Mill"), "mentor never mentors itself");
        roster.Update(2, "A", "Mill", 6);
        check(roster.HasMentor(2, "A", "Mill") && roster.Visitors("A").Count() == 2, "enter");
        roster.Update(1, "A", "Farm", 7);
        check(!roster.HasMentor(2, "A", "Mill") && roster.MentorCount("A", "Farm") == 1, "job change removes old contribution");
        roster.Update(2, "A", "Mill", 7);
        check(roster.MentorCount("A", "Mill") == 1, "cross level seven upwards");
        // Sync may update jobs/levels while RefreshLibrary enumerates these visitors.
        foreach (int visitor in roster.Visitors("A")) roster.Update(visitor, "A", "Mill", 8);
        check(roster.MentorCount("A", "Mill") == 2 && roster.HasMentor(1, "A", "Mill"), "in-place refresh and peer mentor");
        roster.Update(2, "A", "Mill", 6);
        check(roster.MentorCount("A", "Mill") == 1, "cross level seven downwards");
        roster.Update(1, "B", "Mill", 7);
        check(roster.MentorCount("A", "Mill") == 0 && roster.MentorCount("B", "Mill") == 1, "move libraries");
        roster.Update(1, "", "Mill", 7);
        check(!roster.Visitors("B").Any() && roster.MentorCount("B", "Mill") == 0, "leave removes empty library");
        roster.Remove(2); roster.Remove(2);
        check(!roster.Visitors("A").Any(), "remove is idempotent");
        roster.Update(1, "A", "Mill", 10); roster.Clear();
        check(!roster.Visitors("A").Any() && roster.MentorCount("A", "Mill") == 0, "unload clears counts");

        foreach (int seed in new[] { 106, 731, 2026 }) Randomized(seed, check);
        Benchmark(check);
    }

    static void Randomized(int seed, Action<bool, string> check)
    {
        var random = new Random(seed);
        var roster = new LibraryRoster<int>();
        var visitors = new Dictionary<int, Visitor>();
        var libraries = new[] { "A", "B", "C" };
        var jobs = new[] { "General", "Mill", "Farm" };
        for (int operation = 0; operation < 10000; ++operation)
        {
            int id = random.Next(40), action = random.Next(7);
            if (action == 4) { visitors.Remove(id); roster.Remove(id); }
            else
            {
                if (!visitors.TryGetValue(id, out var visitor)) visitors.Add(id, visitor = new Visitor());
                switch (action)
                {
                    case 0: visitor.Library = libraries[random.Next(libraries.Length)]; break;
                    case 1: visitor.Library = ""; break;
                    case 2: visitor.Job = jobs[random.Next(jobs.Length)]; break;
                    case 3: visitor.Level = random.Next(11); break;
                    case 5: visitor.Level = visitor.Level >= 7 ? 6 : 7; break;
                }
                roster.Update(id, visitor.Library, visitor.Job, visitor.Level);
            }
            Verify(roster, visitors, libraries, jobs, check);
            if (operation % 97 == 0)
            {
                var rebuilt = new LibraryRoster<int>();
                foreach (var pair in visitors.OrderByDescending(p => p.Key))
                    rebuilt.Update(pair.Key, pair.Value.Library, pair.Value.Job, pair.Value.Level);
                Verify(rebuilt, visitors, libraries, jobs, check);
                foreach (string library in libraries)
                    foreach (string job in jobs)
                        check(rebuilt.MentorCount(library, job) == roster.MentorCount(library, job), "reload matches incremental counts");
                roster = rebuilt;
            }
        }
        Console.WriteLine($"Roster seed {seed}: 10,000 operations match brute-force scans and reload rebuilds");
    }

    static void Verify(LibraryRoster<int> roster, Dictionary<int, Visitor> visitors,
                       string[] libraries, string[] jobs, Action<bool, string> check)
    {
        foreach (string library in libraries)
        {
            check(new HashSet<int>(roster.Visitors(library)).SetEquals(visitors.Where(p => p.Value.Library == library).Select(p => p.Key)), "library visitor isolation");
            foreach (string job in jobs)
                check(roster.MentorCount(library, job) == visitors.Count(p => p.Value.Library == library && p.Value.Job == job && p.Value.Level >= 7), "mentor count matches scan");
        }
        foreach (var pair in visitors)
        {
            var visitor = pair.Value;
            bool expected = visitor.Library.Length != 0 && visitors.Any(p => p.Key != pair.Key
                && p.Value.Library == visitor.Library && p.Value.Job == visitor.Job && p.Value.Level >= 7);
            check(roster.HasMentor(pair.Key, visitor.Library, visitor.Job) == expected, "mentor result matches scan");
        }
    }

    static void Benchmark(Action<bool, string> check)
    {
        var roster = new LibraryRoster<int>();
        var visitors = new Visitor[1000];
        for (int i = 0; i < visitors.Length; ++i)
        {
            visitors[i] = new Visitor { Library = i % 2 == 0 ? "A" : "B", Job = "Mill", Level = 7 };
            roster.Update(i, visitors[i].Library, "Mill", 7);
        }
        const int queries = 20000;
        roster.HasMentor(-1, "A", "Farm"); visitors.Any(v => v.Library == "A" && v.Job == "Farm" && v.Level >= 7);
        int oldResults = 0, newResults = 0;
        var timer = Stopwatch.StartNew();
        for (int i = 0; i < queries; ++i)
            if (visitors.Any(v => v.Library == "A" && v.Job == "Farm" && v.Level >= 7)) ++oldResults;
        double oldMs = timer.Elapsed.TotalMilliseconds;
        timer.Restart();
        for (int i = 0; i < queries; ++i) if (roster.HasMentor(-1, "A", "Farm")) ++newResults;
        timer.Stop();
        check(oldResults == newResults, "benchmark results equivalent");
        Console.WriteLine($"Mentor A/B ({queries:N0} absent-mentor queries, 1,000 tracked): scan {oldMs:F3} ms; roster {timer.Elapsed.TotalMilliseconds:F3} ms (game-free microbenchmark)");
    }
}
