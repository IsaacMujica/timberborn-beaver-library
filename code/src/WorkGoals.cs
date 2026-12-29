using System;
using System.Globalization;
using System.IO;
using System.Text;
namespace BeaverLibrary
{
    public static class WorkGoals
    {
        public static double Hours(double shift, int level)
        {
            if (level < 0 || level > 10 || double.IsNaN(shift) || double.IsInfinity(shift) || shift < 0 || shift > 24)
                throw new ArgumentOutOfRangeException(nameof(level));
            return shift * (1 - .20 * level / 10);
        }
        public static double Speed(int level) => 1 / Hours(1, level);
        /// <summary>Share (0..1) of a WorkingSpeed total that one delta makes up; 0 when either is missing.</summary>
        public static double ShareOfTotal(double delta, double total) =>
            delta > 0 && total > 0 && !double.IsNaN(delta) && !double.IsNaN(total) ? Math.Min(1, delta / total) : 0;
        public static double ScaledSpeedBonus(double othersMultiplier, int level) => othersMultiplier * (Speed(level) - 1);
    }
    public sealed class ShiftGoal
    {
        public string Job = "";
        public double Start, End, ClockOff;
        private bool _freeHoursSettled;
        public void Plan(string job, double start, double hours, int level)
        { Job = job; Start = start; End = start + hours; ClockOff = start + WorkGoals.Hours(hours, level); _freeHoursSettled = false; }
        public bool Due(double now, bool enabled, bool fullShift, bool ignoresHours) =>
            enabled && !fullShift && !ignoresHours && Job.Length != 0 && now >= Start && now < End && now >= ClockOff;
        // Called only at shift-end settlement, before the next goal can replace this saved plan.
        public double SettleFreeHours(double shiftEnd, bool enabled, bool fullShift, bool ignoresHours, string currentJob)
        {
            if (_freeHoursSettled || Math.Abs(shiftEnd - End) > .01 || Job.Length == 0) return 0;
            _freeHoursSettled = true;
            return enabled && !fullShift && !ignoresHours && currentJob == Job ? Math.Max(0, End - ClockOff) : 0;
        }
        public string Encode() => string.Join("|", Convert.ToBase64String(Encoding.UTF8.GetBytes(Job)),
            Start.ToString("R", CultureInfo.InvariantCulture), End.ToString("R", CultureInfo.InvariantCulture), ClockOff.ToString("R", CultureInfo.InvariantCulture), _freeHoursSettled ? "1" : "0");
        public static ShiftGoal Decode(string value)
        {
            var p = value.Split('|');
            if (p.Length != 4 && p.Length != 5) throw new InvalidDataException("Invalid shift goal");
            var g = new ShiftGoal { Job = Encoding.UTF8.GetString(Convert.FromBase64String(p[0])),
                Start = double.Parse(p[1], CultureInfo.InvariantCulture), End = double.Parse(p[2], CultureInfo.InvariantCulture),
                ClockOff = double.Parse(p[3], CultureInfo.InvariantCulture), _freeHoursSettled = p.Length == 5 && p[4] == "1" };
            if (p.Length == 5 && p[4] != "0" && p[4] != "1") throw new InvalidDataException("Invalid shift settlement");
            if (double.IsNaN(g.Start) || double.IsInfinity(g.Start) || g.Start < 0 || !(g.End >= g.Start && g.End <= g.Start + 24)
                || !(g.ClockOff >= g.Start && g.ClockOff <= g.End)) throw new InvalidDataException("Invalid shift times");
            return g;
        }
    }
    // Only the runtime delta is tracked: the game does not persist bonuses.
    public sealed class AppliedWorkSpeed
    {
        public float Delta { get; private set; }
        public void Set(float desired, Action<float> add, Action<float> remove)
        {
            if (desired == Delta) return;
            if (Delta != 0) { remove(Delta); Delta = 0; }
            if (desired != 0) { add(desired); Delta = desired; }
        }
    }
}
