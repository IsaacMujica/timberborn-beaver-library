using System;
using BeaverLibrary;
static class SpeedScalingTests
{
    internal static void Run(Action<bool, string> check)
    {
        check(Math.Abs(1.0 + WorkGoals.ScaledSpeedBonus(1.0, 10) - WorkGoals.Speed(10)) < 1e-9,
            "speed scaling: plain level 10 beaver");
        check(Math.Abs(3.2 + WorkGoals.ScaledSpeedBonus(3.2, 10) - 3.2 * WorkGoals.Speed(10)) < 1e-9,
            "speed scaling: level 10 cook keeps other bonuses");
        foreach (double others in new[] { 1.0, 1.5, 3.2 })
        {
            for (int level = 0; level <= 10; ++level)
                check((others + WorkGoals.ScaledSpeedBonus(others, level)) * WorkGoals.Hours(1, level) >= others - 1e-9,
                    $"speed scaling: output per shift preserved for others={others}, level={level}");
            check(WorkGoals.ScaledSpeedBonus(others, 0) == 0,
                $"speed scaling: level 0 gives no bonus for others={others}");
        }
    }
}
