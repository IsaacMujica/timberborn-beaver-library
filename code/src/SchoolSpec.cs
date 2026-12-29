using Timberborn.BlueprintSystem;
namespace BeaverLibrary
{
    // ComponentSpec is a record; SpecTypeCache keys every non-abstract ComponentSpec class by Type.Name [V BlueprintSystem 1.1.2.9].
    public sealed record BL_SchoolSpec : ComponentSpec
    {
        [Serialize] public int KitSeats { get; init; }
        [Serialize] public int KitsPerTeacher { get; init; }
        [Serialize] public int MaxSchoolDays { get; init; }
        [Serialize] public string TeacherSource { get; init; }
    }
}
#if NETSTANDARD2_1
namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit { }
}
#endif
