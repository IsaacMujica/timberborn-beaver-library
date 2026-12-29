using System;
namespace BeaverLibrary
{
    // Release defaults (0.9.9): features that passed in game start ON, also without Mod Settings; the rest stay OFF until theirs pass.
    internal static class ReleaseDefaults
    {
        internal const bool Tracking = true, DebugLog = false, StudyGivesExpertise = true,
            ExpertsClockOffEarly = false, StatsGiveBonuses = false, InjuryScaling = false,
            KeystoneTitle = false, Schools = true;
        internal const int StudyDayHours = 6;
    }
    public static class ShadowSettings
    {
        public static bool Tracking { get; private set; } = ReleaseDefaults.Tracking;
        public static bool DebugLog { get; private set; } = ReleaseDefaults.DebugLog;
        public static bool StudyGivesExpertise { get; private set; } = ReleaseDefaults.StudyGivesExpertise;
        public static bool ExpertsClockOffEarly { get; private set; } = ReleaseDefaults.ExpertsClockOffEarly;
        public static bool StatsGiveBonuses { get; private set; } = ReleaseDefaults.StatsGiveBonuses;
        public static bool InjuryScaling { get; private set; } = ReleaseDefaults.InjuryScaling;
        public static bool KeystoneTitle { get; private set; } = ReleaseDefaults.KeystoneTitle;
        public static bool Schools { get; private set; } = ReleaseDefaults.Schools;
        public static double StudyDayHours { get; private set; } = ReleaseDefaults.StudyDayHours;
        internal static event Action Changed;
        internal static Func<bool> OnMainThread { get; set; } = () => true;
        internal static Action AfterSet { get; set; }
        public static void Set(bool tracking, bool debugLog, bool studyGivesExpertise = false, bool expertsClockOffEarly = false,
            bool statsGiveBonuses = false, bool injuryScaling = false, bool keystoneTitle = false, bool schools = false, double studyDayHours = 6)
        {
            if (!OnMainThread()) return;
            bool changed = tracking != Tracking || studyGivesExpertise != StudyGivesExpertise || expertsClockOffEarly != ExpertsClockOffEarly
                || statsGiveBonuses != StatsGiveBonuses || injuryScaling != InjuryScaling || keystoneTitle != KeystoneTitle
                || schools != Schools || studyDayHours != StudyDayHours;
            if (!(studyDayHours > 0 && studyDayHours <= 24)) throw new ArgumentOutOfRangeException(nameof(studyDayHours));
            Schools = schools; StudyDayHours = studyDayHours;
            Tracking = tracking; DebugLog = debugLog; StudyGivesExpertise = studyGivesExpertise;
            ExpertsClockOffEarly = expertsClockOffEarly;
            StatsGiveBonuses = statsGiveBonuses; InjuryScaling = injuryScaling; KeystoneTitle = keystoneTitle;
            if (changed) Changed?.Invoke();
            AfterSet?.Invoke();
        }
        // Tests only: restore defaults without notifying subscribers.
        internal static void ResetForTests()
        {
            Tracking = ReleaseDefaults.Tracking; DebugLog = ReleaseDefaults.DebugLog;
            StudyGivesExpertise = ReleaseDefaults.StudyGivesExpertise;
            ExpertsClockOffEarly = ReleaseDefaults.ExpertsClockOffEarly;
            StatsGiveBonuses = ReleaseDefaults.StatsGiveBonuses; InjuryScaling = ReleaseDefaults.InjuryScaling;
            KeystoneTitle = ReleaseDefaults.KeystoneTitle; Schools = ReleaseDefaults.Schools;
            StudyDayHours = ReleaseDefaults.StudyDayHours;
        }
    }
}
