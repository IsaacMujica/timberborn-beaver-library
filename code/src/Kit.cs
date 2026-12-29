using System;
using Timberborn.BaseComponentSystem;
namespace BeaverLibrary
{
    // Beaver Kit (Package Beaver) does grow-up, founders, clock-off, injuries, bonuses and the panel title for us.
    // Kit types appear only in KitCalls, and KitCalls runs only after Present said yes, so a missing Kit DLL
    // never fails a JIT here: one log line, and those beaver features stay off.
    internal static class Kit
    {
        private static bool? _present;
        internal static bool Present
        {
            get
            {
                if (_present == null)
                {
                    bool found = false;
                    foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "BeaverKit") found = true;
                    _present = found;
                    if (!found) UnityEngine.Debug.LogWarning("[BeaverLibrary] Beaver Kit not loaded; beaver features off");
                }
                return _present.Value;
            }
        }
        internal const string LevelKey = "BeaverLibrary.Level", ClockOffKey = "BeaverLibrary.ClockOff",
            InjuryKey = "BeaverLibrary.Injury", StatKey = "BeaverLibrary.Stat.", TitleKey = "BeaverLibrary.Keystone";
        internal static void Start(KnowledgeService service) { if (Present) KitCalls.Start(service); }
        internal static void Stop() { if (Present) KitCalls.Stop(); }
        internal static void ScaleBonus(BaseComponent beaver, string key, string bonus, float factor) { if (Present) KitCalls.ScaleBonus(beaver, key, bonus, factor); }
        internal static void SetBonus(BaseComponent beaver, string key, string bonus, float delta) { if (Present) KitCalls.SetBonus(beaver, key, bonus, delta); }
        internal static void SetShare(BaseComponent beaver, string key, float share) { if (Present) KitCalls.SetShare(beaver, key, share); }
        internal static void ScaleInjuries(BaseComponent beaver, string key, float factor) { if (Present) KitCalls.ScaleInjuries(beaver, key, factor); }
        internal static bool IsFounder(BaseComponent beaver) => Present && KitCalls.IsFounder(beaver);
    }
    internal static class KitCalls
    {
        private static Action<BaseComponent> _appeared, _born;
        private static Action<BaseComponent, BaseComponent> _grewUp;
        internal static void Start(KnowledgeService service)
        {
            Stop();
            _appeared = service.Appeared; _born = service.Born; _grewUp = service.GrewUp;
            global::BeaverKit.Life.Appeared += _appeared;
            global::BeaverKit.Life.Born += _born;
            global::BeaverKit.Life.GrewUp += _grewUp;
            _service = service;
            // MODDERS.md does not say whether adding an id again replaces it, so the title is added once per game run.
            if (!_titleAdded) global::BeaverKit.Panel.AddTitle(Kit.TitleKey, being => _service?.KeystoneTitle(being));
            _titleAdded = true;
        }
        private static KnowledgeService _service;
        private static bool _titleAdded;
        internal static void Stop()
        {
            if (_appeared != null) global::BeaverKit.Life.Appeared -= _appeared;
            if (_born != null) global::BeaverKit.Life.Born -= _born;
            if (_grewUp != null) global::BeaverKit.Life.GrewUp -= _grewUp;
            _appeared = _born = null; _grewUp = null; _service = null;
        }
        internal static void ScaleBonus(BaseComponent beaver, string key, string bonus, float factor) => global::BeaverKit.Bonuses.Scale(beaver, key, bonus, factor);
        internal static void SetBonus(BaseComponent beaver, string key, string bonus, float delta) => global::BeaverKit.Bonuses.Set(beaver, key, bonus, delta);
        internal static void SetShare(BaseComponent beaver, string key, float share) => global::BeaverKit.Work.SetShare(beaver, key, share);
        internal static void ScaleInjuries(BaseComponent beaver, string key, float factor) => global::BeaverKit.Work.ScaleInjuries(beaver, key, factor);
        internal static bool IsFounder(BaseComponent beaver) => global::BeaverKit.Family.OriginOf(beaver) == "Founder";
    }
}
