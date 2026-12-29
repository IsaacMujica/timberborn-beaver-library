using System;
namespace BeaverLibrary
{
    // Test helper (game dev mode + DebugLog only): set the current job level and stats to test clock-off and Strength hauling.
    public static class DevHelper
    {
        public static bool Visible(bool devMode, bool debugLog) => devMode && debugLog;
        public static int NextLevel(int level) => level >= 10 ? 0 : level + 1;
        public static int NextStat(int value) => value >= 3 ? 0 : value + 1;
        public static void SetLevel(KnowledgeData data, string job, int level, double now)
        {
            if (data == null || string.IsNullOrEmpty(job)) return;
            level = Math.Max(0, Math.Min(10, level));
            var entry = data.Find(job);
            if (entry == null) { entry = new JobKnowledge { Name = job, LastUsed = now }; data.Jobs.Add(entry); }
            entry.Xp = XpMath.Threshold(level);
            entry.ReachedOne = level >= 1;
        }
    }
}
