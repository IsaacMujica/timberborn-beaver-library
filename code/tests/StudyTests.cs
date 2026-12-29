using System;
using System.IO;
using System.Text;
using BeaverLibrary;
static class StudyTests
{
    internal static int Run()
    {
        int checks = 0;
        void Check(bool ok, string name) { if (!ok) throw new Exception(name); ++checks; }
        void Near(double actual, double expected, string name) => Check(Math.Abs(actual - expected) < 1e-8, name + ": " + actual);
        KnowledgeData Reader(double xp = 0, bool employed = false, bool enabled = true, bool books = true)
        {
            var d = new KnowledgeData { Stats = new BeaverStats() }; d.Start(0);
            d.Change(0, new Activity { Library = "L", Shift = true, Employed = employed,
                StudyEnabled = enabled, BooksAvailable = books });
            d.Jobs[0].Xp = xp; d.Jobs[0].ReachedOne = xp >= 100; return d;
        }
        for (int intelligence = 0; intelligence <= 3; ++intelligence)
        foreach (int age in new[] { 10, 35, 45 })
        foreach (bool mentor in new[] { false, true })
        {
            var d = Reader(employed: true); d.Stats.Intelligence = intelligence; d.Current.Mentor = mentor;
            d.Settle(2, age, 16, _ => false, (_, xp) => xp);
            Near(d.Jobs[0].Xp, 24 * XpMath.AgeFactor(age) * (mentor ? 1.25 : 1)
                * (1 + intelligence * intelligence / 100.0), "study rate factors");
        }
        foreach (string kind in new[] { "BL_Library", "BL_Schoolhouse", "BL_Academy", "BL_WingReadingRoom" })
        {
            Check(StudyGood.ForTemplate(kind + ".Folktails") == "Book", "FT retains Book: " + kind);
            Check(StudyGood.ForTemplate(kind + ".IronTeeth") == "BL_Manual", "IT consumes manuals: " + kind);
        }
        Check(StudyGood.EmptyLocKey("BL_Manual") == "BL.Study.NoManuals", "IT empty-stock panel");
        Check(StudyGood.EmptyLocKey("Book") == "BL.Study.NoBooks", "FT empty-stock panel");
        var stocks = new System.Collections.Generic.Dictionary<string, int> { ["Book"] = 3, ["BL_Manual"] = 2 };
        foreach (string faction in new[] { "Folktails", "IronTeeth" })
        {
            string good = StudyGood.ForTemplate("BL_Library." + faction);
            var debt = new StudyBooks();
            Near(debt.Credit(150, stocks[good], n => stocks[good] -= n), 150, "per-faction study payment");
        }
        Check(stocks["Book"] == 2 && stocks["BL_Manual"] == 1, "independent FT/IT stock charges");
        var books = new StudyBooks(); int used = 0;
        void Take(int amount) => used += amount;
        Near(books.Credit(60, 3, Take), 60, "partial book XP"); Near(books.Debt, .4, "fractional book debt");
        Check(used == 0, "no premature removal");
        books = StudyBooks.Decode(books.Encode()); Near(books.Debt, .4, "debt round trip");
        Near(books.Credit(120, 3, Take), 120, "carry across settlements");
        Near(books.Debt, .2, "remainder after whole book"); Check(used == 1, "one whole book removed");
        Near(books.Credit(420, 3, Take), 420, "multiple whole books");
        Check(used == 4, "multiple whole removal"); Near(books.Debt, 0, "exact boundary");
        for (int i = 0; i < 150; ++i) books.Credit(1, 1, Take);
        Check(used == 5, "fraction rounding removes exact whole"); Near(books.Debt, 0, "fraction boundary remainder");
        books.Credit(75, 1, Take); string before = books.Encode();
        Near(books.Credit(100, 0, Take), 0, "zero stock zero XP"); Check(before == books.Encode(), "zero stock preserves debt");
        Near(books.Credit(1000, 1, Take), 75, "stock budget accounts for debt");
        Near(books.Debt, 0, "exhausted supply clears paid debt"); Check(used == 6, "never overdraw supply");
        books.Credit(75, 1, Take); before = books.Encode();
        bool rejected = false;
        try { books.Credit(100, 1, _ => throw new Exception("stock failed")); } catch (Exception) { rejected = true; }
        Check(rejected && before == books.Encode(), "stock failure preserves debt");
        foreach (string invalid in new[] { "NaN", "Infinity", "-1", "1", "garbage" })
        {
            rejected = false; try { StudyBooks.Decode(invalid); } catch (InvalidDataException) { rejected = true; }
            Check(rejected, "invalid debt rejected");
        }
        var cap = Reader(415); double charged = 0;
        cap.Settle(2, 10, 16, _ => false, (_, xp) => { charged += xp; return xp; });
        Near(cap.Jobs[0].Xp, XpMath.Threshold(3), "unemployed capped at L3"); Near(charged, 2.25, "charge actual capped XP only");
        cap = Reader(500); cap.Settle(2, 10, 16, _ => false, (_, xp) => { Near(xp, 0, "above cap no book charge"); return xp; });
        Near(cap.Jobs[0].Xp, 500, "unemployed above L3 frozen");
        var empty = Reader(200, books: false);
        empty.Settle(16, 10, 16, _ => false, (_, _) => throw new Exception("empty interval charged"));
        Near(empty.Jobs[0].Xp, 200, "zero books decay frozen");
        var lostStock = Reader(200); lostStock.Settle(16, 10, 16, _ => false, (_, _) => 0);
        Near(lostStock.Jobs[0].Xp, 200, "stock exhausted at settlement freezes decay");
        var refill = Reader(200, books: false);
        refill.Change(2, new Activity { Library = "L", Shift = true, StudyEnabled = true, BooksAvailable = true });
        refill.Settle(4, 10, 16, _ => false, (_, xp) => xp); Near(refill.Jobs[0].Xp, 224, "refill does not backfill empty hours");
        var toggle = Reader(enabled: false); charged = 0;
        toggle.Change(1, new Activity { Library = "L", StudyEnabled = true });
        toggle.Settle(2, 10, 16, _ => false, (_, xp) => { charged += xp; return xp; });
        Near(toggle.Jobs[0].Xp, 24, "off interval remains shadow"); Near(charged, 12, "enable does not back-charge shadow");
        var disabled = Reader(); disabled.Current.Tracking = false;
        disabled.Settle(2, 10, 16, _ => false, (_, _) => throw new Exception("disabled tracking charged"));
        Near(disabled.Jobs[0].Xp, 0, "tracking gates study");
        var legacy = Reader(200, enabled: false, books: false); var shadow = KnowledgeData.Decode(legacy.Encode());
        legacy.Settle(2, 10, 16, _ => false);
        shadow.Settle(2, 10, 16, _ => false, (_, _) => throw new Exception("shadow charged"));
        Check(legacy.Encode() == shadow.Encode(), "checkbox off identical to shadow settlement even without books");
        var mid = Reader(200); mid.Change(1, new Activity { Library = "L", StudyEnabled = true, BooksAvailable = false });
        var reload = KnowledgeData.Decode(mid.Encode()); var a = new StudyBooks(); var b = StudyBooks.Decode(a.Encode());
        mid.Settle(3, 10, 16, _ => false, (_, xp) => a.Credit(xp, 1, _ => { }));
        reload.Settle(3, 10, 16, _ => false, (_, xp) => b.Credit(xp, 1, _ => { }));
        Check(mid.Encode() == reload.Encode() && a.Encode() == b.Encode(), "mid-study save/load preserves debt and availability intervals");
        // Readers share one building budget; separate buildings have independent debt.
        var shared = new StudyBooks(); int stock = 1;
        double first = shared.Credit(100, stock, n => stock -= n);
        double second = shared.Credit(100, stock, n => stock -= n);
        Near(first + second, 150, "shared library budget"); Check(stock == 0, "shared stock cannot overdraw");
        var separate = new StudyBooks(); Near(separate.Debt, 0, "separate library debt");
        var maximum = Reader(XpMath.Threshold(10), employed: true);
        maximum.Settle(2, 10, 16, _ => false, (_, xp) => { Near(xp, 0, "L10 does not consume books"); return xp; });
        Near(maximum.Jobs[0].Xp, XpMath.Threshold(10), "L10 preserved");
        var paused = new KnowledgeData { Stats = new BeaverStats() }; paused.Start(0);
        paused.Change(0, new Activity { Job = "Mill", Workplace = "W", Employed = true, Working = true, Shift = true, StudyEnabled = true, Blocked = true });
        paused.Find("Mill").Xp = 200;
        paused.Settle(16, 10, 16, _ => true, (_, _) => throw new Exception("paused work charged study"));
        Near(paused.Find("Mill").Xp, 200, "paused work freezes decay with study enabled");
        using (var stream = new MemoryStream())
        {
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                // Exact v1 shadow-save layout, without Phase 3 interval flags.
                writer.Write(1); writer.Write(false); writer.Write(0); writer.Write(0); writer.Write("General"); writer.Write(0d); writer.Write(true);
                writer.Write(0d); writer.Write(0d); writer.Write("General"); writer.Write(""); writer.Write("L");
                writer.Write(false); writer.Write(false); writer.Write(false); writer.Write(true); writer.Write(false); writer.Write(true);
                writer.Write(0); writer.Write(1); writer.Write("General"); writer.Write(200d); writer.Write(0d); writer.Write(true);
            }
            var old = KnowledgeData.Decode(Convert.ToBase64String(stream.ToArray()));
            Check(!old.Current.StudyEnabled && old.Current.BooksAvailable, "v1 saves remain shadow intervals");
            old.Settle(2, 10, 16, _ => false, (_, _) => throw new Exception("old shadow interval charged"));
            Near(old.Jobs[0].Xp, 224, "v1 save keeps shadow XP without debt");
        }
        Console.WriteLine($"Study: {checks} assertions (factors, caps, stock, debt, toggles, reload)");
        return checks;
    }
}
