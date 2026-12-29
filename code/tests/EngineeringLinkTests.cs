using System;
using BeaverLibrary;
static class EngineeringLinkTests
{
    internal static void Run(Action<bool, string> check)
    {
        foreach (int level in new[] { 0, 5, 10 })
        {
            double delta = WorkGoals.ScaledSpeedBonus(1.3, level);
            double total = 1.3 + delta;
            check(Math.Abs(WorkGoals.ShareOfTotal(delta, total) - .02 * level) < 1e-9,
                "expertise share: level " + level);
        }
        // Tracking/switch off applies zero delta; its share must also be zero.
        check(WorkGoals.ShareOfTotal(0, 1.3) == 0, "expertise share: zero delta (tracking off)");
        check(WorkGoals.ShareOfTotal(.1, 0) == 0, "expertise share: zero total");

        var drives = EngineeringLinkLogic.FindDrives(typeof(FakeMotors));
        check(drives != null, "engineering link: finds Drives");
        check(drives != null && drives("motor"), "engineering link: motor driven");
        check(drives != null && !drives("x"), "engineering link: other workplace");
        check(EngineeringLinkLogic.FindDrives(null) == null, "engineering link: null type");
        check(EngineeringLinkLogic.FindDrives(typeof(string)) == null, "engineering link: missing method");
        check(EngineeringLinkLogic.FindDrives(typeof(WrongReturn)) == null, "engineering link: wrong return");
        check(EngineeringLinkLogic.FindDrives(typeof(WrongParameters)) == null, "engineering link: wrong parameter count");

        check(!EngineeringLinkLogic.FullShift(false, false), "full shift: neither");
        check(EngineeringLinkLogic.FullShift(true, false), "full shift: checkbox");
        check(EngineeringLinkLogic.FullShift(false, true), "full shift: motor");
        var goal = new ShiftGoal();
        goal.Plan("Mill", 8, 10, 10);
        double now = goal.ClockOff + .1;
        check(!goal.Due(now, enabled: true, fullShift: EngineeringLinkLogic.FullShift(false, true), ignoresHours: false),
            "engineering link: motor keeps full shift");
        check(goal.Due(now, enabled: true, fullShift: EngineeringLinkLogic.FullShift(false, false), ignoresHours: false),
            "engineering link: other workplace clocks off early");
    }
    private static class FakeMotors
    {
        public static bool Drives(object w) => w is string s && s == "motor";
    }
    private static class WrongReturn
    {
        public static int Drives(object o) => 0;
    }
    private static class WrongParameters
    {
        public static bool Drives(object a, object b) => false;
    }
}
