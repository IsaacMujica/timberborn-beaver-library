using System;
using System.Reflection;
using HarmonyLib;
using Timberborn.BaseComponentSystem;
using Timberborn.BlueprintSystem;
namespace BeaverLibrary
{
    // These stock spec types are internal. Resolve only the metadata-checked members.
    internal static class StatEffectsRuntime
    {
        private static class Carrier
        {
            internal static readonly Type Spec = AccessTools.TypeByName("Timberborn.Carrying.GoodCarrierSpec");
            internal static readonly MethodInfo Component = AccessTools.Method(typeof(BaseComponent), "GetComponent").MakeGenericMethod(Spec);
            internal static readonly MethodInfo Capacity = AccessTools.PropertyGetter(Spec, "BaseLiftingCapacity");
        }
        internal static int BaseCapacity(BaseComponent beaver)
        {
            var spec = Carrier.Component.Invoke(beaver, null);
            return spec == null ? 0 : (int)Carrier.Capacity.Invoke(spec, null);
        }
    }
}
