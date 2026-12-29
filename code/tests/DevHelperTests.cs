using System;
using BeaverLibrary;
static class DevHelperTests
{
    internal static void Run(Action<bool, string> check)
    {
        check(!DevHelper.Visible(false, true) && !DevHelper.Visible(true, false) && DevHelper.Visible(true, true), "dev helper: only with game dev mode AND DebugLog");
        check(DevHelper.NextLevel(10) == 0 && DevHelper.NextLevel(3) == 4 && DevHelper.NextStat(3) == 0 && DevHelper.NextStat(1) == 2, "dev helper: level 0-10 and stat 0-3 cycle");
        var data = new KnowledgeData();
        DevHelper.SetLevel(data, "Smelter.IronTeeth", 10, 5);
        check(XpMath.Level(data.Find("Smelter.IronTeeth").Xp) == 10 && data.Find("Smelter.IronTeeth").ReachedOne, "dev helper: sets L10 on a new job");
        DevHelper.SetLevel(data, "Smelter.IronTeeth", 0, 5);
        check(XpMath.Level(data.Find("Smelter.IronTeeth").Xp) == 0, "dev helper: sets L0");
    }
}
