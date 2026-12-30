namespace BeaverLibrary.Api
{
    /// <summary>A beaver's late-school course (Beaver Library 1.1.0), for other mods. Live values, not a snapshot.</summary>
    public static partial class RetrainCredit
    {
        /// <summary>Lessons 0..6, whether a credit is held, and the level its next new job would start at
        /// (0 when no credit is held). False (outs 0/false) when there is no record.</summary>
        internal static bool From(BeaverLibrary.KnowledgeData data, out int lessons, out bool credit, out int creditLevel)
        {
            lessons = data?.LateLessons ?? 0; credit = data?.RetrainCredit == true;
            creditLevel = credit ? BeaverLibrary.LateSchool.CreditLevel(BeaverLibrary.LateSchool.BestLevel(data.Jobs)) : 0;
            return data != null;
        }
    }
}
