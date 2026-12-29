using System;
using System.Collections.Generic;
namespace BeaverLibrary
{
    internal enum PatchGroup { ClockOff, Injury, School }
    internal static class PatchPlan
    {
        internal static bool SchoolsRegistered() => SchoolRegistry.Workplaces.Count != 0 || SchoolRegistry.Enterables.Count != 0
            || SchoolRegistry.Consumers.Count != 0 || SchoolRegistry.LibraryConsumers.Count != 0
            || SchoolRegistry.Attractions.Count != 0 || SchoolRegistry.NeedBehaviors.Count != 0
            || SchoolRegistry.TeacherBehaviors.Count != 0;
        internal static bool Wanted(PatchGroup g) => g switch
        {
            PatchGroup.ClockOff => ShadowSettings.ExpertsClockOffEarly,
            PatchGroup.Injury => ShadowSettings.InjuryScaling,
            PatchGroup.School => SchoolsRegistered(),
            _ => throw new ArgumentOutOfRangeException(nameof(g))
        };
    }
    internal sealed class PatchToggles<TKey>
    {
        private readonly Dictionary<TKey, bool> _applied = new Dictionary<TKey, bool>();
        internal bool IsApplied(TKey key) => _applied.TryGetValue(key, out var on) && on;
        internal void Want(TKey key, bool on, Action<TKey> patch, Action<TKey> unpatch, Action<TKey, Exception> onError)
        {
            if (IsApplied(key) == on) return;
            try
            {
                if (on) patch(key); else unpatch(key);
                _applied[key] = on;
            }
            catch (Exception e) { onError(key, e); }
        }
    }
}
