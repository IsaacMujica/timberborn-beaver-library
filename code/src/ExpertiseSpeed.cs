namespace BeaverLibrary.Api
{
    /// <summary>
    /// For other mods (agreed with Beaver Engineering): the share (0..1) of a beaver's current WorkingSpeed total
    /// that comes from Beaver Library's expertise speed scaling. With level L the factor is f = 1/(1-0.02L),
    /// so the share is (f-1)/f = 0.02L. Returns 0 when expertise tracking or early clock-off is off,
    /// the beaver isn't employed, or there is no data. Main thread, no allocation, never throws.
    /// </summary>
    public static class ExpertiseSpeed
    {
        public static float ShareOf(Timberborn.BaseComponentSystem.BaseComponent beaver)
        {
            try
            {
                if (!LibraryModStarter.MainThread || beaver == null || !ShadowSettings.Tracking) return 0;
                var k = beaver.GetComponent<BL_BeaverKnowledge>();
                if (k == null) return 0;
                return k.ExpertiseShare();
            }
            catch { return 0; }
        }
    }
}
