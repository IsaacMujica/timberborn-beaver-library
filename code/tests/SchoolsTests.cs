using System;
using System.Collections.Generic;
using System.Linq;
using BeaverLibrary;
static class SchoolsTests
{
    // The game's GoodConsumingBuilding on load: PostInitializeEntity -> HasSupplies opens one good when none is open.
    private static (int Stock, float Left) Load(bool school, int stock, float left, int loads)
    {
        for (int i = 0; i < loads; ++i)
            if (SchoolMath.GameMayOpenGoods(school, new List<float> { left }) && left <= 0 && stock > 0) { --stock; left = 1; }
        return (stock, left);
    }
    internal static void Run(Action<bool, string> check)
    {
        check(Load(true, 5, 0, 1) == (5, 0) && Load(true, 5, 0, 3) == (5, 0), "load: a school keeps all its goods");
        check(Load(true, 4, 1, 1) == (4, 1) && Load(true, 4, 1, 3) == (4, 1), "load: a school saved with an opened good (1.0.5, 1.1.2) loses no other");
        check(Load(true, 0, 0, 2) == (0, 0) && Load(true, 0, 1, 2) == (0, 1), "load: an empty school stays as it is");
        check(Load(false, 5, 0, 3) == (4, 1), "load: other buildings open one good as in the game");
        check(SchoolMath.GameMayOpenGoods(true, new List<float>()), "load: a wing without goods is left to the game");
        SchoolCell[] Rect(int x, int y, int w, int h, int z = 0) => Enumerable.Range(0, w * h).Select(i => new SchoolCell(x + i % w, y + i / w, z)).ToArray();
        var academy = new SchoolPlot { Id = "A", Kind = "BL_Academy", Finished = true, Cells = Rect(0, 0, 3, 3) };
        check(SchoolMath.Touches(academy.Cells, Rect(3, 0, 2, 2)), "wing edge adjacency");
        check(!SchoolMath.Touches(academy.Cells, Rect(3, 3, 2, 2)), "corner is not adjacent");
        check(!SchoolMath.Touches(academy.Cells, Rect(3, 0, 2, 2, 1)), "upper floor is not adjacent");
        SchoolCell[] Volume(int x, int y, int w, int h, int z = 0) =>
            Rect(x, y, w, h, z).Concat(Rect(x, y, w, h, z + 1)).ToArray();
        var tallAcademy = new SchoolPlot { Id = "A2", Kind = "BL_Academy", Finished = true, Cells = Volume(0, 0, 3, 3) };
        var tallWing = new SchoolPlot { Id = "W2", Kind = "BL_WingClassroom", Finished = true, Cells = Volume(3, 0, 2, 2) };
        check(SchoolMath.Attach(new[] { tallAcademy, tallWing })["W2"] == ("A2", 0), "Z2 footprints attach along shared edge");
        check(!SchoolMath.Touches(tallAcademy.Cells, Volume(3, 3, 2, 2)), "Z2 corner is not adjacent");
        check(SchoolMath.Touches(tallAcademy.Cells, Volume(3, 0, 2, 2, 1)), "Z2 shared layer is adjacent");
        check(!SchoolMath.Touches(tallAcademy.Cells, Volume(3, 0, 2, 2, 2)), "Z2 disjoint elevations are not adjacent");
        check(SchoolMath.Touches(Rect(0, 0, 3, 3), Rect(3, 0, 2, 2)), "Z2 runtime bottom projection remains adjacent");
        var plots = Enumerable.Range(0, 5).Select(i => new SchoolPlot { Id = "W" + i, Kind = "BL_WingClassroom", Finished = true, Cells = Rect(3, i - 2, 2, 2) }).Append(academy).ToArray();
        // All five synthetic wings touch; overlaps between wings are irrelevant to ownership testing.
        plots[0].Cells = Rect(3, 0, 2, 2);
        var attached = SchoolMath.Attach(plots);
        check(attached.Count == 4 && !attached.ContainsKey("W4"), "fifth wing not attached");
        check(SchoolMath.Attach(plots.Reverse()).OrderBy(p => p.Key).SequenceEqual(attached.OrderBy(p => p.Key)), "load order independent");
        plots[1].Finished = false;
        check(!SchoolMath.Attach(plots).ContainsKey("W4"), "an unfinished wing keeps its slot");
        plots[1].Finished = true; academy.Finished = false;
        check(SchoolMath.Attach(plots).Count == 4, "an unfinished Academy still owns its wings");
        academy.Finished = true;
        // 0.9.17 floors: Academy 3x3x2, wings 2x2x2; roofs carry wings up to floor 2.
        SchoolPlot Wing(string id, int x, int y, int z, int order) =>
            new SchoolPlot { Id = id, Kind = "BL_WingClassroom", Order = order, Finished = true, Cells = Volume(x, y, 2, 2, z) };
        var acad = new SchoolPlot { Id = "A", Kind = "BL_Academy", Order = 0, Finished = true, Cells = Volume(0, 0, 3, 3) };
        var floors = SchoolMath.Attach(new[] { acad, Wing("G", 3, 0, 0, 1), Wing("Z", 3, 0, 1, 2), Wing("R", 0, 0, 2, 3),
            Wing("R2", 0, 0, 4, 4), Wing("R3", 0, 0, 6, 5), Wing("S", 2, 0, 2, 6) });
        check(floors["G"] == ("A", 0), "ground wing beside is floor 0");
        check(!floors.ContainsKey("Z"), "wing at another base Z is not attached");
        check(floors["R"] == ("A", 1), "wing on the Academy roof is floor 1");
        check(floors["R2"] == ("A", 2), "wing on a roof wing is floor 2");
        check(!floors.ContainsKey("R3"), "fourth level is over the floor limit");
        check(floors["S"] == ("A", 1), "wing beside a roof wing is floor 1");
        var ground = Enumerable.Range(0, 5).Select(i => Wing("g" + i, i < 3 ? 3 : -2, i < 3 ? (i - 1) * 2 + 1 : (i - 3) * 2, 0, 10 + i)).ToList();
        ground[0].Cells = Volume(3, 0, 2, 2); ground[1].Cells = Volume(-2, 0, 2, 2); ground[2].Cells = Volume(0, 3, 2, 2);
        ground[3].Cells = Volume(0, -2, 2, 2); ground[4].Cells = Volume(3, 2, 2, 2);
        var withRoof = ground.Append(acad).Append(Wing("up", 0, 0, 2, 20)).ToList();
        var groundResult = SchoolMath.Attach(withRoof);
        check(Enumerable.Range(0, 4).All(i => groundResult.ContainsKey("g" + i)) && !groundResult.ContainsKey("g4"), "fifth ground wing refused");
        check(groundResult["up"] == ("A", 1), "a roof wing still attaches when ground is full");
        var upper = new[] { acad, Wing("u0", 0, 0, 2, 1), Wing("u1", 1, 1, 2, 2), Wing("u2", -2, 0, 2, 3), Wing("u3", 0, 0, 4, 4), Wing("u4", 0, 0, 6, 5) };
        upper[2].Cells = Volume(2, 0, 2, 2, 2); upper[4].Cells = Volume(2, 0, 2, 2, 4);
        var upperResult = SchoolMath.Attach(upper);
        check(upperResult.Count(p => p.Value.Floor > 0) == SchoolMath.WingRules.MaxUpper && !upperResult.ContainsKey("u4"), "at most four upper wings");
        var full = ground.Take(4).Concat(Enumerable.Range(0, 5).Select(i => Wing("t" + i, 0, 0, 2 + 2 * i, 30 + i))).Append(acad).ToList();
        check(SchoolMath.Attach(full).Count <= SchoolMath.WingRules.MaxTotal, "at most eight wings in total");
        check(SchoolMath.Attach(new[] { Wing("L", 3, 0, 0, 1) }).Count == 0, "lone wing is not attached");
        var house = new SchoolPlot { Id = "H", Kind = "BL_Schoolhouse", Order = 1, Finished = true, Cells = Volume(3, 0, 2, 2) };
        check(SchoolMath.Attach(new[] { acad, house }).Count == 0, "Schoolhouse plots are ignored");
        var existing = new List<SchoolPlot> { acad };
        check(SchoolMath.CanPlace(existing, SchoolMath.Attach(existing), Wing("preview", 3, 0, 0, int.MaxValue)), "CanPlace beside the Academy");
        check(!SchoolMath.CanPlace(existing, SchoolMath.Attach(existing), Wing("preview", 8, 8, 0, int.MaxValue)), "CanPlace refuses a lone wing");
        var fourGround = ground.Take(4).Append(acad).ToList();
        check(!SchoolMath.CanPlace(fourGround, SchoolMath.Attach(fourGround), Wing("preview", 3, 2, 0, int.MaxValue)), "CanPlace refuses a fifth ground wing");
        check(SchoolMath.Attach(withRoof.AsEnumerable().Reverse()).OrderBy(p => p.Key).SequenceEqual(groundResult.OrderBy(p => p.Key)), "floor attach is input-order independent");
        check(SchoolMath.Kits(false, 4) == 6 && SchoolMath.Teachers(false, 4) == 1, "schoolhouse fixed slots");
        for (int c = 0; c <= 4; ++c)
        {
            check(SchoolMath.Kits(true, c) == 12 + c * 6 && SchoolMath.Teachers(true, c) == 2 + c, "classroom slots " + c);
            for (int t = 0; t <= 7; ++t) check(SchoolMath.StudyingCapacity(12 + c * 6, t) == Math.Min(12 + c * 6, t * 6), "six kits per present teacher");
        }
        check(SchoolMath.RequiredDays(0) == 6 && SchoolMath.RequiredDays(10) == 5, "teacher day reduction");
        check(SchoolMath.Bonus(4, 6) == 1 && SchoolMath.Bonus(5, 6) == 1 && SchoolMath.Bonus(6, 6) == 2 && SchoolMath.Bonus(5, 5) == 2, "4/6 days and teacher threshold");
        var books = new StudyBooks(); var otherBooks = new StudyBooks(); int stock = 10, used = 0;
        bool Pay(string id, double units)
        {
            var debt = id == "A" ? books : otherBooks;
            return debt.Credit(units, stock, n => { used += n; stock -= n; }) + 1e-9 >= units;
        }
        var p = new SchoolProgress(); p.Track(0, "A", 10, true);
        check(p.Settle(5.99, 6, true, Pay) == 0, "short day rejected");
        p.Track(24, "A", 10, true);
        check(p.Settle(30, 6, true, Pay) == 1 && p.RequiredDays == 5 && p.BonusJobs == 4, "six hours reduced threshold and trade");
        check(p.Settle(31, 6, true, Pay) == 0, "one award per calendar day");
        p.Track(48, "A"); p.Track(51, ""); p.Track(53, "A"); p.Track(56, "");
        p = SchoolProgress.Decode(p.Encode());
        check(p.Settle(60, 6, true, Pay) == 1, "split visits and reload count");
        p.Track(72, "A"); p.Track(78, "");
        check(p.Settle(80, 6, false, Pay) == 0, "schools off no award or debt");
        p.Track(96, "A"); p.Track(102, "");
        check(p.Settle(104, 6, true, (_, _) => false) == 0, "empty stock no study day");
        p.Track(120, "A"); p.Track(123, "B"); p.Track(126, "");
        check(p.Settle(128, 6, true, Pay) == 1, "school transfer combines attendance");
        check(Math.Abs(books.Debt - .75) < 1e-8 && otherBooks.Debt == 0 && used == 0, "school debts independent");
        p.Track(144, "A"); p.Track(150, ""); p.Settle(152, 6, true, Pay);
        check(used == 1 && books.Debt == 0, "four study days consume one book");
        var reading = new StudyBooks(); int readingUsed = 0;
        for (int i = 0; i < 5; ++i) reading.Credit(SchoolMath.BookUnits(true), 2, n => readingUsed += n);
        check(readingUsed == 1 && reading.Debt < 1e-8, "reading room lasts five days");
        var child = new KnowledgeData { Stats = new BeaverStats { Intelligence = 2 }, SchoolDays = 5, School = p };
        child.Start(0); child.CompleteSchooling(true);
        check(child.Stats.Intelligence == 3 && child.Stats.Total == 3, "school point without birth Int3 bonus");
        var grown = KnowledgeData.Decode(child.Encode());
        for (int i = 0; i < 5; ++i) check(XpMath.Level(grown.UseJob("Job" + i, i).Xp) == (i < 4 ? 2 : 0), "trade first four jobs " + i);
        var standard = new KnowledgeData { SchoolDays = 4 }; standard.Start(0);
        for (int i = 0; i < 4; ++i) check(XpMath.Level(standard.UseJob("Job" + i, i).Xp) == (i < 3 ? 1 : 0), "standard first three jobs " + i);
        var disabled = new KnowledgeData { SchoolDays = 6 }; disabled.Start(0);
        check(disabled.UseJob("Job", 1, false).Xp == 0, "schools off no banked bonus");
        foreach (int days in new[] { 4, 5, 6 })
        {
            var graduate = new KnowledgeData { Stats = new BeaverStats(), SchoolDays = days }; graduate.Start(0);
            graduate.CompleteSchooling(true);
            check(graduate.Stats.Total == (days == 6 ? 1 : 0), "grow-up school point days=" + days);
            check(XpMath.Level(graduate.UseJob("Teacher", 1).Xp) == (days == 6 ? 2 : 1), "grow-up bonus days=" + days);
            graduate.CompleteSchooling(true);
            check(graduate.Stats.Total <= 1, "school point cannot repeat");
        }
        disabled.Stats = new BeaverStats(); disabled.CompleteSchooling(false);
        check(disabled.Stats.Total == 0, "schools off grow-up no stat point");
        plots[0].Order = 99;
        check(!SchoolMath.Attach(plots).ContainsKey("W0"), "fifth built wing excluded regardless of GUID");
        var capped = new KnowledgeData { SchoolDays = 6 }; capped.Start(0); capped.Find("General").Xp = XpMath.Threshold(4);
        check(XpMath.Level(capped.UseJob("Job", 1).Xp) == 3, "school starting bonus capped at L3");
        Console.WriteLine("Schools: synthetic adjacency/max-four, staffing, daily ledger/reload, grow-up banking and independent book debts");
    }
}
