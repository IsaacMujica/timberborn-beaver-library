using Timberborn.BaseComponentSystem;
using Timberborn.Beavers;

namespace BeaverLibrary.Api
{
    public static partial class BeaverStats
    {
        /// <summary>Game main thread only; no allocation. False (outs 0) for null, bots (no Beaver component, so no
        /// knowledge record), kits (Child) and beavers with no stats record yet.</summary>
        public static bool TryGet(BaseComponent beaver, out int strength, out int stamina, out int intelligence)
        {
            var knowledge = beaver == null || beaver.GetComponent<Child>() != null ? null : beaver.GetComponent<BL_BeaverKnowledge>();
            return From(knowledge?.Data?.Stats, out strength, out stamina, out intelligence);
        }
    }
}
