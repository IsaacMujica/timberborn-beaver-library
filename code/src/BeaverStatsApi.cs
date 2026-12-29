namespace BeaverLibrary.Api
{
    /// <summary>A beaver's Beaver Library stat points (0..3 each), for other mods (Beaver Commerce reads it by reflection).
    /// The points exist whether or not the Stats switch is on; the switch only decides their bonuses.</summary>
    public static partial class BeaverStats
    {
        /// <summary>The points of one stats record; false (all 0) when there is none.</summary>
        internal static bool From(BeaverLibrary.BeaverStats stats, out int strength, out int stamina, out int intelligence)
        {
            if (stats == null) { strength = stamina = intelligence = 0; return false; }
            strength = stats.Strength; stamina = stats.Stamina; intelligence = stats.Intelligence;
            return true;
        }
    }
}
