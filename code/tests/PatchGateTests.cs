using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using BeaverLibrary;

static class PatchGateTests
{
    static string SettingsSource()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, "library-mod", "code", "optional", "ModSettingsIntegration.cs");
            if (File.Exists(path)) return File.ReadAllText(path);
            path = Path.Combine(dir.FullName, "optional", "ModSettingsIntegration.cs");
            if (File.Exists(path)) return File.ReadAllText(path);
        }
        throw new FileNotFoundException("ModSettingsIntegration.cs");
    }
    static (bool, bool, bool, bool, bool, bool, bool, bool, double) Snapshot() =>
        (ShadowSettings.Tracking, ShadowSettings.DebugLog, ShadowSettings.StudyGivesExpertise,
            ShadowSettings.ExpertsClockOffEarly, ShadowSettings.StatsGiveBonuses, ShadowSettings.InjuryScaling,
            ShadowSettings.KeystoneTitle, ShadowSettings.Schools, ShadowSettings.StudyDayHours);
    static void Settings(bool clockOff = false, bool injury = false) =>
        ShadowSettings.Set(true, false, true, clockOff, injuryScaling: injury, schools: true);

    internal static void Run(Action<bool, string> check)
    {
        var registryChanged = SchoolRegistry.Changed;
        var afterSet = ShadowSettings.AfterSet;
        var onMainThread = ShadowSettings.OnMainThread;
        int changed = 0, after = 0;
        Action onChanged = () => ++changed;
        SchoolRegistry.Changed = null;
        ShadowSettings.AfterSet = null;
        ShadowSettings.OnMainThread = () => true;
        ShadowSettings.Changed += onChanged;
        try
        {
            SchoolRegistry.Clear();
            ShadowSettings.ResetForTests();
            var defaults = new[]
            {
                ("Tracking", ShadowSettings.Tracking, ReleaseDefaults.Tracking, true),
                ("DebugLog", ShadowSettings.DebugLog, ReleaseDefaults.DebugLog, false),
                ("StudyGivesExpertise", ShadowSettings.StudyGivesExpertise, ReleaseDefaults.StudyGivesExpertise, true),
                ("ExpertsClockOffEarly", ShadowSettings.ExpertsClockOffEarly, ReleaseDefaults.ExpertsClockOffEarly, false),
                ("StatsGiveBonuses", ShadowSettings.StatsGiveBonuses, ReleaseDefaults.StatsGiveBonuses, false),
                ("InjuryScaling", ShadowSettings.InjuryScaling, ReleaseDefaults.InjuryScaling, false),
                ("KeystoneTitle", ShadowSettings.KeystoneTitle, ReleaseDefaults.KeystoneTitle, false),
                ("Schools", ShadowSettings.Schools, ReleaseDefaults.Schools, true)
            };
            foreach (var item in defaults)
            {
                check(item.Item2 == item.Item4, item.Item1 + " release value");
                check(item.Item2 == item.Item3, item.Item1 + " uses ReleaseDefaults");
            }
            check(ShadowSettings.StudyDayHours == 6 && ShadowSettings.StudyDayHours == ReleaseDefaults.StudyDayHours,
                "study day release default is six hours");
            check(changed == 0, "ResetForTests does not raise Changed");
            var source = SettingsSource();
            foreach (var item in new[]
            {
                ("ExpertiseTracking", "Tracking"), ("DebugLog", "DebugLog"), ("LibraryStudy", "StudyGivesExpertise"),
                ("ExpertsClockOffEarly", "ExpertsClockOffEarly"), ("StatsGiveBonuses", "StatsGiveBonuses"),
                ("InjuryScaling", "InjuryScaling"), ("KeystoneTitle", "KeystoneTitle"), ("Schools", "Schools"),
                ("StudyDayHours", "StudyDayHours")
            })
            {
                string type = item.Item1 == "StudyDayHours" ? "int" : "bool";
                check(Regex.IsMatch(source, @"public\s+ModSetting<" + type + @">\s+" + item.Item1
                    + @"\s*\{\s*get;\s*\}\s*=\s*new\s+ModSetting<" + type + @">\(\s*ReleaseDefaults\."
                    + item.Item2 + @"\s*,"), item.Item1 + " Mod Settings constructor uses ReleaseDefaults");
            }

            ShadowSettings.AfterSet = () => ++after;
            ShadowSettings.Set(false, true, true, schools: true);
            check(changed == 1 && after == 1, "changed Set notifies once and applies");
            ShadowSettings.Set(false, true, true, schools: true);
            check(changed == 1 && after == 2, "identical Set only applies");
            ShadowSettings.Set(false, false, true, schools: true);
            check(!ShadowSettings.DebugLog && changed == 1 && after == 3, "debug-only Set preserves existing notification behavior");
            var before = Snapshot();
            ShadowSettings.OnMainThread = () => false;
            ShadowSettings.Set(true, true, false, true, true, true, true, false, 0);
            check(Snapshot() == before && changed == 1 && after == 3, "off-thread Set returns before validation and callbacks");
            ShadowSettings.OnMainThread = () => true;
            foreach (double hours in new[] { 0.0, 25.0 })
            {
                bool rejected = false;
                try { ShadowSettings.Set(true, true, false, true, true, true, true, false, hours); }
                catch (ArgumentOutOfRangeException e) { rejected = e.ParamName == "studyDayHours"; }
                check(rejected && Snapshot() == before && changed == 1 && after == 3, "invalid study hours leave all state and callbacks unchanged: " + hours);
            }
            ShadowSettings.ResetForTests();
            check(changed == 1 && after == 3 && ShadowSettings.Tracking, "reset restores changed values without callbacks");

            ShadowSettings.AfterSet = null;
            foreach (bool on in new[] { false, true, false })
            {
                Settings(clockOff: on, injury: on);
                check(PatchPlan.Wanted(PatchGroup.ClockOff) == on, "clock-off plan follows setting: " + on);
                check(PatchPlan.Wanted(PatchGroup.Injury) == on, "injury plan follows setting: " + on);
            }
            check(!PatchPlan.SchoolsRegistered() && !PatchPlan.Wanted(PatchGroup.School), "empty school registry disables patches");
            var wing = new BL_WingAttachment();
            // Each of the six attachment maps must independently keep school patches installed.
            for (int i = 0; i < 6; ++i)
            {
                var parts = new object[6]; parts[i] = new object();
                SchoolRegistry.Add(wing, parts[0], parts[1], parts[2], parts[3], parts[4], parts[5]);
                check(PatchPlan.SchoolsRegistered() && PatchPlan.Wanted(PatchGroup.School), "registered school component enables patches: " + i);
                SchoolRegistry.Remove(wing);
                check(!PatchPlan.Wanted(PatchGroup.School), "remove last school component disables patches: " + i);
            }
            var consumer = new object();
            SchoolRegistry.AddLibraryConsumer(consumer, "Book");
            ShadowSettings.Set(true, false, schools: false);
            check(PatchPlan.Wanted(PatchGroup.School), "library consumer keeps school patches regardless of Schools setting");
            SchoolRegistry.RemoveLibraryConsumer(consumer);
            check(!PatchPlan.Wanted(PatchGroup.School), "remove last library consumer disables patches");
            SchoolRegistry.AddLibraryConsumer(consumer, "Book");
            SchoolRegistry.Clear();
            check(!PatchPlan.Wanted(PatchGroup.School), "clear disables school patches");

            ToggleTests(check);
            IntegrationTests(check);
        }
        finally
        {
            ShadowSettings.Changed -= onChanged;
            ShadowSettings.AfterSet = afterSet;
            ShadowSettings.OnMainThread = onMainThread;
            ShadowSettings.ResetForTests();
            SchoolRegistry.Changed = null;
            SchoolRegistry.Clear();
            SchoolRegistry.Changed = registryChanged;
        }
    }
    static void ToggleTests(Action<bool, string> check)
    {
        var toggles = new PatchToggles<string>();
        int patches = 0, unpatches = 0, errors = 0;
        bool failPatch = false, failUnpatch = false;
        var failure = new InvalidOperationException("fake failure");
        Action<string> patch = _ => { ++patches; if (failPatch) throw failure; };
        Action<string> unpatch = _ => { ++unpatches; if (failUnpatch) throw failure; };
        Action<string, Exception> error = (key, e) =>
        {
            ++errors;
            check(key == "test" && ReferenceEquals(e, failure), "error callback receives key and exception");
        };
        void Want(bool on) => toggles.Want("test", on, patch, unpatch, error);
        Want(false);
        check(patches == 0 && unpatches == 0 && errors == 0 && !toggles.IsApplied("test"), "unseen off is a no-op");
        Want(true); Want(true);
        check(patches == 1 && toggles.IsApplied("test"), "on patches once");
        Want(false); Want(false);
        check(unpatches == 1 && !toggles.IsApplied("test"), "off unpatches once");
        failPatch = true; Want(true);
        check(errors == 1 && patches == 2 && !toggles.IsApplied("test"), "failed patch retains off state");
        failPatch = false; Want(true);
        check(patches == 3 && toggles.IsApplied("test"), "failed patch retries successfully");
        failUnpatch = true; Want(false);
        check(errors == 2 && unpatches == 2 && toggles.IsApplied("test"), "failed unpatch retains on state");
        failUnpatch = false; Want(false);
        check(unpatches == 3 && !toggles.IsApplied("test"), "failed unpatch retries successfully");
        toggles.Want("other", true, patch, unpatch, error);
        check(toggles.IsApplied("other") && !toggles.IsApplied("test"), "keys maintain independent state");
    }
    static void IntegrationTests(Action<bool, string> check)
    {
        ShadowSettings.ResetForTests();
        var toggles = new PatchToggles<PatchGroup>();
        var patches = new Dictionary<PatchGroup, int>();
        var unpatches = new Dictionary<PatchGroup, int>();
        var groups = new[] { PatchGroup.ClockOff, PatchGroup.Injury, PatchGroup.School };
        foreach (var group in groups) { patches[group] = 0; unpatches[group] = 0; }
        void Apply()
        {
            foreach (var group in groups)
                toggles.Want(group, PatchPlan.Wanted(group), g => ++patches[g], g => ++unpatches[g],
                    (_, e) => throw new Exception("unexpected fake patch failure", e));
        }
        SchoolRegistry.Changed = Apply;
        ShadowSettings.AfterSet = Apply;
        Settings(clockOff: true); Settings(clockOff: true);
        check(patches[PatchGroup.ClockOff] == 1 && toggles.IsApplied(PatchGroup.ClockOff), "settings callback patches ClockOff once");
        Settings();
        check(unpatches[PatchGroup.ClockOff] == 1 && !toggles.IsApplied(PatchGroup.ClockOff), "settings callback unpatches ClockOff");
        Settings(injury: true); Settings(injury: true); Settings();
        check(patches[PatchGroup.Injury] == 1 && unpatches[PatchGroup.Injury] == 1, "settings callback toggles Injury once each way");
        SchoolRegistry.Add(new BL_WingAttachment(), new object(), null, null, null, null, null);
        Settings();
        check(patches[PatchGroup.School] == 1 && toggles.IsApplied(PatchGroup.School), "registry callback patches School once");
        SchoolRegistry.Clear();
        check(unpatches[PatchGroup.School] == 1 && !toggles.IsApplied(PatchGroup.School), "registry clear unpatches School");
        check(patches[PatchGroup.ClockOff] == 1 && unpatches[PatchGroup.ClockOff] == 1,
            "school changes leave clock-off counts unchanged");
    }
}
