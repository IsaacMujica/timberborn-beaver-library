using Timberborn.BaseComponentSystem;
using Timberborn.Beavers;

namespace BeaverLibrary.Api
{
    public static partial class RetrainCredit
    {
        /// <summary>Game main thread only. False (outs 0/false) for null, bots, kits (Child) and beavers with no
        /// knowledge record.</summary>
        public static bool TryGet(BaseComponent beaver, out int lessons, out bool credit, out int creditLevel)
        {
            var knowledge = beaver == null || beaver.GetComponent<Child>() != null ? null : beaver.GetComponent<BL_BeaverKnowledge>();
            return From(knowledge?.Data, out lessons, out credit, out creditLevel);
        }
    }
}
