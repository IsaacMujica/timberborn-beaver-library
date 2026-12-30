using System;
using System.Collections.Generic;
namespace BeaverLibrary
{
    // Late schools (1.1.0): adults retrain in their free hours. Game-free rules; SchoolRuntime supplies hours and books.
    public static class LateSchool
    {
        public const int LessonHours = 4, CourseLessons = 6, PupilsPerBook = 2, CreditCap = 4;
        // Pay() counts in study XP: one Book or Manual is StudyBooks.XpPerBook units.
        public const double LessonUnits = StudyBooks.XpPerBook / PupilsPerBook;
        // A holder is not admitted again: more lessons would only waste books.
        public static bool Admit(bool levels, bool child, bool hasCredit, bool inside, int adultsInside, int seats, int teachers, bool powered) =>
            !child && teachers >= 1 && powered && !(levels && hasCredit) && (inside || adultsInside < seats);
        // Taught hours only (teacher, power and books present). Returns the lessons completed now.
        public static int AddHours(KnowledgeData d, double hours, bool levels, Func<double, bool> pay)
        {
            if (!levels || d.RetrainCredit || !(hours > 0)) return 0;
            int done = 0;
            d.LateHours += hours;
            while (!d.RetrainCredit && d.LateHours + 1e-9 >= LessonHours)
            {
                d.LateHours = Math.Max(0, d.LateHours - LessonHours);
                if (!pay(LessonUnits)) continue; // no book, no lesson: these hours are lost
                ++done;
                if (++d.LateLessons >= CourseLessons) { d.LateLessons = CourseLessons; d.LateHours = 0; d.RetrainCredit = true; }
            }
            return done;
        }
        public static int BestLevel(IEnumerable<JobKnowledge> jobs)
        {
            int best = 0;
            foreach (var job in jobs) best = Math.Max(best, XpMath.Level(job.Xp));
            return best;
        }
        public static int CreditLevel(int bestLevel) => Math.Min(CreditCap, bestLevel / 2);
    }
}
