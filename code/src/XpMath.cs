using System;
namespace BeaverLibrary
{
    public static class XpMath
    {
        public const double StudyRate = 12, IdleRate = 1, PracticePerShift = 15;
        private static readonly double[] Thresholds = BuildThresholds();
        private static double[] BuildThresholds()
        {
            var thresholds = new double[11];
            for (int i = 0; i < 10; ++i) thresholds[i + 1] = thresholds[i] + 100 * Math.Pow(1.35, i);
            return thresholds;
        }
        public static double Threshold(int level)
        {
            if (level < 0 || level > 10) throw new ArgumentOutOfRangeException(nameof(level));
            return Thresholds[level];
        }
        public static int Level(double xp)
        {
            int level = 0;
            while (level < 10 && xp + 1e-9 >= Threshold(level + 1)) ++level;
            return level;
        }
        public static double AgeFactor(int age) => age >= 45 ? .25 : age >= 35 ? .5 : 1;
        public static bool Frozen(double xp, int age) => age >= 30 || Level(xp) >= 7;
        public static double Delta(double xp, double studyHours, double idleHours, int age,
                                   bool mentor = false, int intelligence = 0, bool child = false)
        {
            if (studyHours < 0 || idleHours < 0 || intelligence < 0 || intelligence > 3)
                throw new ArgumentOutOfRangeException(nameof(studyHours));
            return (child ? 6 : StudyRate) * studyHours * AgeFactor(age) * (mentor ? 1.25 : 1)
                * (1 + intelligence * intelligence / 100.0) - (Frozen(xp, age) ? 0 : IdleRate * idleHours);
        }
        public static double Apply(double xp, bool reachedLevelOne, double delta, bool capAtThree)
        {
            // A cap prevents new gains; it never removes XP already above the cap.
            if (capAtThree && delta > 0) delta = Math.Min(delta, Math.Max(0, Threshold(3) - xp));
            return Math.Max(reachedLevelOne ? Threshold(1) : 0, Math.Min(Threshold(10), xp + delta));
        }
        public static double Practice(double xp, double workedHours, double shiftHours) =>
            shiftHours <= 0 ? 0 : Math.Min(PracticePerShift * Math.Min(1, workedHours / shiftHours),
                                           Math.Max(0, Threshold(3) - xp));
    }
}
