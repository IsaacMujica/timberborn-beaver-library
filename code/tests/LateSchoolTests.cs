using System;
using System.IO;
using System.Linq;
using BeaverLibrary;
static class LateSchoolTests
{
    private static KnowledgeData New() { var d = new KnowledgeData { Stats = new BeaverStats() }; d.Start(0); return d; }
    // A beaver with one old job at this level.
    private static KnowledgeData Skilled(int level)
    {
        var d = New(); d.UseJob("Mill", 1).Xp = XpMath.Threshold(level); return d;
    }
    // Adults who finish a lesson at the same refresh, group by group, paid like SchoolRuntime.Pay. Taking a book refreshes the
    // school again at once, like the game's stock event; guarded = with SettleLate's re-entry guard.
    private static void Together(Action<bool, string> check, bool guarded, params int[] groups)
    {
        var books = new StudyBooks(); int stock = 100, lessons = 0; bool settling = false, debtOk = true;
        string name = (guarded ? "guarded " : "unguarded ") + string.Join("+", groups);
        foreach (int size in groups)
        {
            var due = Enumerable.Range(0, size).Select(_ => New()).ToDictionary(d => d, _ => (double)LateSchool.LessonHours);
            void Settle()
            {
                if (guarded && settling) return;
                bool outer = settling; settling = true;
                foreach (var d in due.Keys.ToArray())
                {
                    double hours = due[d]; due[d] = 0;
                    int done = LateSchool.AddHours(d, hours, true, Pay); lessons += done; // not +=: Pay settles others first
                }
                settling = outer;
            }
            bool Pay(double units)
            {
                if ((stock - books.Debt) * StudyBooks.XpPerBook + 1e-9 < units) return false;
                bool paid = books.Credit(units, stock, n => { stock -= n; debtOk &= books.Debt >= 0 && books.Debt < 1; Settle(); }) + 1e-9 >= units;
                debtOk &= books.Debt >= 0 && books.Debt < 1;
                return paid;
            }
            Settle();
            check(100 - stock == lessons / 2, $"late: {name} together: {lessons} lessons used {100 - stock} books, {lessons / 2} expected");
        }
        check(lessons == groups.Sum() && debtOk && Math.Abs(books.Debt - lessons % 2 * .5) < 1e-9, $"late: {name} together: every lesson paid, debt {books.Debt}");
    }
    internal static void Run(Action<bool, string> check)
    {
        foreach (bool guarded in new[] { false, true })
        {
            foreach (int n in new[] { 1, 2, 3, 4, 5, 6, 12 }) Together(check, guarded, n);
            Together(check, guarded, 1, 3); Together(check, guarded, 3, 1, 2); Together(check, guarded, 5, 7, 1, 1, 4); Together(check, guarded, 12, 3, 3, 12);
        }
        int paid = 0; double units = 0;
        Func<double, bool> pay = u => { ++paid; units += u; return true; };

        var d = New();
        check(LateSchool.AddHours(d, 3.5, true, pay) == 0 && d.LateLessons == 0 && d.LateHours == 3.5 && paid == 0, "late: 3.5 h is no lesson and costs nothing");
        check(LateSchool.AddHours(d, .5, true, pay) == 1 && d.LateLessons == 1 && d.LateHours == 0 && paid == 1, "late: 4 h over two visits = 1 lesson");
        check(units == StudyBooks.XpPerBook / 2, "late: one pupil-lesson costs half a book");
        check(LateSchool.AddHours(d, 19, true, pay) == 4 && !d.RetrainCredit && LateSchool.AddHours(d, 1, true, pay) == 1
            && d.LateLessons == 6 && d.RetrainCredit && paid == 6, "late: 24 h = 6 lessons = credit");
        check(LateSchool.AddHours(d, 40, true, pay) == 0 && d.LateLessons == 6 && d.LateHours == 0 && paid == 6, "late: a holder earns and pays nothing");
        d = New(); paid = 0;
        check(LateSchool.AddHours(d, 100, true, pay) == 6 && paid == 6 && d.LateHours == 0, "late: one long stay stops at the credit");

        d = New(); paid = 0;
        check(LateSchool.AddHours(d, 24, false, pay) == 0 && d.LateLessons == 0 && d.LateHours == 0 && !d.RetrainCredit && paid == 0, "late: levels off = no lessons, no credit, no books");
        check(LateSchool.AddHours(d, 9, true, _ => false) == 0 && d.LateLessons == 0 && Math.Abs(d.LateHours - 1) < 1e-9, "late: unpaid lessons do not count");
        LateSchool.AddHours(d, -5, true, pay); LateSchool.AddHours(d, double.NaN, true, pay);
        check(Math.Abs(d.LateHours - 1) < 1e-9, "late: bad hours are ignored");

        foreach (var (best, level) in new[] { (0, 0), (1, 0), (3, 1), (7, 3), (9, 4), (10, 4) })
        {
            check(LateSchool.CreditLevel(best) == level, "late: credit level for best " + best);
            d = Skilled(best); d.RetrainCredit = true; d.LateLessons = 6;
            check(XpMath.Level(d.UseJob("Farm", 2).Xp) == level, "late: new job starts at the credit level, best " + best);
        }

        d = Skilled(8); d.RetrainCredit = true; d.LateLessons = 6; d.LateHours = 1;
        check(XpMath.Level(d.UseJob("Mill", 2).Xp) == 8 && d.RetrainCredit, "late: returning to a kept job keeps the credit");
        d.UseJob("General", 2); check(d.RetrainCredit, "late: General keeps the credit");
        var farm = d.UseJob("Farm", 3);
        check(farm.Xp == XpMath.Threshold(4) && farm.ReachedOne, "late: credit applied");
        check(!d.RetrainCredit && d.LateLessons == 0 && d.LateHours == 0, "late: credit and course cleared after use");
        check(d.UseJob("Smelter", 4).Xp == 0, "late: credit works once");

        d = Skilled(8);
        for (int i = 0; i < 6; ++i) d.UseJob("J" + i, 2 + i);
        check(d.Find("Mill") == null && d.HadJobs.Contains("Mill") && d.HadJobs.Count == 7 && !d.HadJobs.Contains("General"), "late: HadJobs outlives pruning");
        d.Find("J5").Xp = XpMath.Threshold(8); d.RetrainCredit = true; d.LateLessons = 6;
        check(d.UseJob("Mill", 20).Xp == 0 && d.RetrainCredit, "late: a pruned past job gets no credit");
        check(XpMath.Level(d.UseJob("Farm", 21).Xp) == 4 && !d.RetrainCredit, "late: the kept credit goes to the next new job");

        d = New(); d.Find("General").Xp = XpMath.Threshold(8); d.RetrainCredit = true;
        check(XpMath.Level(d.UseJob("Mill", 1).Xp) == 8 && !d.RetrainCredit, "late: credit never lowers migrated General XP");

        check(LateSchool.Admit(true, false, false, false, 7, 8, 1, true), "late: free seat admits an adult");
        check(!LateSchool.Admit(true, false, true, false, 0, 8, 1, true) && !LateSchool.Admit(true, false, true, true, 1, 8, 1, true), "late: holder not admitted");
        check(LateSchool.Admit(false, false, true, false, 0, 8, 1, true), "late: levels off, a credit does not matter");
        check(!LateSchool.Admit(true, true, false, false, 0, 8, 1, true), "late: kits never admitted");
        check(!LateSchool.Admit(true, false, false, false, 8, 8, 1, true) && LateSchool.Admit(true, false, false, true, 8, 8, 1, true), "late: full building keeps those inside only");
        check(!LateSchool.Admit(true, false, false, false, 0, 8, 0, true) && !LateSchool.Admit(true, false, false, false, 0, 12, 1, false), "late: needs a teacher and power");
        check(HallRules.IsLateSchool("BL_TradeLodge") && HallRules.IsLateSchool("BL_RetrainingLine") && !HallRules.IsLateSchool("BL_Schoolhouse")
            && !HallRules.IsSchool("BL_TradeLodge") && !HallRules.IsSchool("BL_RetrainingLine"), "late: late schools are not kid schools");
        check(HallRules.LateSeats("BL_TradeLodge") == 8 && HallRules.LateSeats("BL_RetrainingLine") == 12, "late: seats");

        d = Skilled(5); d.UseJob("Farm", 2); d.LateLessons = 3; d.LateHours = 2.25;
        var copy = KnowledgeData.Decode(d.Encode());
        check(copy.LoadedVersion == 5 && copy.LateLessons == 3 && copy.LateHours == 2.25 && !copy.RetrainCredit && copy.HadJobs.SequenceEqual(new[] { "Mill", "Farm" }), "late: v5 round-trip");
        d.LateLessons = 6; d.LateHours = 0; d.RetrainCredit = true;
        copy = KnowledgeData.Decode(d.Encode());
        check(copy.RetrainCredit && copy.LateLessons == 6 && copy.Encode() == d.Encode(), "late: v5 keeps the credit");
        for (int i = 0; i < 70; ++i) d.HadJobs.Add("Old" + i);
        copy = KnowledgeData.Decode(d.Encode());
        check(copy.HadJobs.Count == 64 && copy.HadJobs[63] == "Old69" && !copy.HadJobs.Contains("Mill"), "late: saved past jobs capped, newest kept");

        // A v4 payload = the v5 one without its tail (int, double, bool, empty list = 17 bytes).
        d = Skilled(5); d.UseJob("Farm", 2); d.HadJobs.Clear();
        byte[] v5 = Convert.FromBase64String(d.Encode()), v4 = v5.Take(v5.Length - 17).ToArray();
        BitConverter.GetBytes(4).CopyTo(v4, 0);
        copy = KnowledgeData.Decode(Convert.ToBase64String(v4));
        check(copy.LoadedVersion == 4 && !copy.RetrainCredit && copy.LateLessons == 0 && copy.LateHours == 0
            && copy.HadJobs.SequenceEqual(new[] { "Mill", "Farm" }), "late: v4 seeds HadJobs from its jobs");
        bool rejected = false;
        try { KnowledgeData.Decode(Convert.ToBase64String(v5.Concat(new byte[] { 0 }).ToArray())); } catch (InvalidDataException) { rejected = true; }
        check(rejected, "late: v5 trailing data rejected");

        check(!BeaverLibrary.Api.RetrainCredit.From(null, out int lessons, out bool credit, out int creditLevel) && lessons == 0 && !credit && creditLevel == 0, "late API: no record");
        d = Skilled(7); d.LateLessons = 2;
        check(BeaverLibrary.Api.RetrainCredit.From(d, out lessons, out credit, out creditLevel) && lessons == 2 && !credit && creditLevel == 0, "late API: course under way");
        d.LateLessons = 6; d.RetrainCredit = true;
        check(BeaverLibrary.Api.RetrainCredit.From(d, out lessons, out credit, out creditLevel) && lessons == 6 && credit && creditLevel == 3, "late API: credit held");
    }
}
