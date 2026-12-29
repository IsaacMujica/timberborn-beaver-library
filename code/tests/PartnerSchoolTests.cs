using System;
using System.IO;
using System.Text;
using BeaverLibrary;
static class PartnerSchoolTests
{
    private sealed class PropertySource
    {
        public int TeachersPresent { get; set; }
        public event EventHandler TeachersChanged;
        internal void Raise() => TeachersChanged?.Invoke(this, EventArgs.Empty);
    }
    private sealed class FieldSource { public int TeachersPresent = 2; }
    private sealed class MissingSource { }
    private sealed class WrongSource { public string TeachersPresent => "2"; }
    private sealed class ThrowingSource { public int TeachersPresent => throw new InvalidOperationException("fake getter"); }
    internal static void Run(Action<bool, string> check)
    {
        var source = new PropertySource { TeachersPresent = 3 };
        // Resolver over a fake AllComponents list (the game hands an IEnumerable<object> of the entity's components).
        var all = new object[] { "other", 7, null, source, new PropertySource() };
        check(ReferenceEquals(PartnerSchoolMath.FindByTypeName(all, typeof(PropertySource).FullName), source), "partner resolver: first match by FullName");
        check(PartnerSchoolMath.FindByTypeName(all, "Missing.Type") == null && PartnerSchoolMath.FindByTypeName(null, "X") == null
            && PartnerSchoolMath.FindByTypeName(all, "") == null, "partner resolver: missing, null list, empty name");
        var reader = TeacherSourceReader.For(typeof(PropertySource));
        check(reader != null && reader.Read(source) == 3 && reader.HasEvent, "partner reader: property and event");
        check(ReferenceEquals(reader, TeacherSourceReader.For(typeof(PropertySource))), "partner reader: cached instance");
        int changes = 0;
        EventHandler handler = (_, _) => ++changes;
        check(reader.Subscribe(source, handler), "partner reader: subscribe");
        source.Raise(); check(changes == 1, "partner reader: event reaches handler");
        reader.Unsubscribe(source, handler);
        source.Raise(); check(changes == 1, "partner reader: unsubscribe");
        source.TeachersPresent = -1;
        check(reader.Read(source) == 0 && reader.Read(new object()) == 0 && reader.Read(null) == 0,
            "partner reader: negative or wrong source returns zero");
        var field = new FieldSource();
        var fieldReader = TeacherSourceReader.For(typeof(FieldSource));
        check(fieldReader != null && fieldReader.Read(field) == 2 && !fieldReader.HasEvent, "partner reader: field without event");
        check(!fieldReader.Subscribe(field, handler), "partner reader: no event cannot subscribe");
        fieldReader.Unsubscribe(field, handler);
        check(TeacherSourceReader.For(typeof(MissingSource)) == null && TeacherSourceReader.For(typeof(MissingSource)) == null
            && TeacherSourceReader.For(typeof(WrongSource)) == null, "partner reader: missing or wrong member rejected");
        check(TeacherSourceReader.For(typeof(ThrowingSource)).Read(new ThrowingSource()) == 0, "partner reader: throwing getter returns zero");

        check(PartnerSchoolMath.KitCapacity(6, 3, 0) == 0 && PartnerSchoolMath.KitCapacity(6, 3, -1) == 0, "partner capacity: no teachers");
        check(PartnerSchoolMath.KitCapacity(6, 3, 1) == 3, "partner capacity: one teacher");
        check(PartnerSchoolMath.KitCapacity(6, 3, 5) == 6 && PartnerSchoolMath.KitCapacity(6, 50, int.MaxValue) == 6,
            "partner capacity: seat cap and overflow guard");
        check(!PartnerSchoolMath.AdmitKit(false, false, 0, 6) && !PartnerSchoolMath.AdmitKit(false, true, 1, 6), "partner admission: schools off");
        check(!PartnerSchoolMath.AdmitKit(true, false, 0, 0), "partner admission: zero capacity");
        check(PartnerSchoolMath.AdmitKit(true, true, 6, 0), "partner admission: inside kit stays at zero capacity");
        check(!PartnerSchoolMath.AdmitKit(true, false, 6, 6) && !PartnerSchoolMath.AdmitKit(true, false, 7, 6), "partner admission: full or overfull");
        check(PartnerSchoolMath.AdmitKit(true, false, 2, 3), "partner admission: free seat");
        check(PartnerSchoolMath.ValidSpec(1, 1, 1, "Partner.Teachers") && PartnerSchoolMath.ValidSpec(50, 50, 6, "Partner.Teachers"),
            "partner spec: inclusive boundaries");
        foreach (int invalid in new[] { -1, 0, 51, int.MaxValue })
            check(!PartnerSchoolMath.ValidSpec(invalid, 3, 4, "P") && !PartnerSchoolMath.ValidSpec(6, invalid, 4, "P"), "partner spec: invalid seats or ratio " + invalid);
        foreach (int invalid in new[] { -1, 0, 7, int.MaxValue })
            check(!PartnerSchoolMath.ValidSpec(6, 3, invalid, "P"), "partner spec: invalid day cap " + invalid);
        foreach (string invalid in new[] { null, "", " " })
            check(!PartnerSchoolMath.ValidSpec(6, 3, 4, invalid), "partner spec: missing source");

        ProgressTests(check);
        SchoolRegistry.Clear();
        try
        {
            var stub = new BL_WingAttachment();
            SchoolRegistry.Add(stub, null, new object(), null, new object(), new object(), null);
            check(PatchPlan.Wanted(PatchGroup.School), "partner registry: enterable and attraction enable gate");
            check(SchoolRegistry.Workplaces.Count == 0 && SchoolRegistry.Consumers.Count == 0 && SchoolRegistry.TeacherBehaviors.Count == 0,
                "partner registry: no stock staffing or consumption");
            SchoolRegistry.Remove(stub);
            check(!PatchPlan.Wanted(PatchGroup.School), "partner registry: removal disables gate");
        }
        finally { SchoolRegistry.Clear(); }
    }
    private static void ProgressTests(Action<bool, string> check)
    {
        var capped = new SchoolProgress(); int total = 0, payments = 0, awards = 0;
        for (int day = 0; day < 6; ++day)
        {
            capped.Track(day * 24, "P", maxDays: 4);
            capped.Track(day * 24 + 6, "");
            total += capped.Settle(day * 24 + 8, 6, true, (_, _) => { ++payments; return true; }, _ => ++awards, total);
        }
        check(total == 4 && payments == 4 && awards == 4 && capped.RequiredDays == 6, "partner progress: six study days earn and charge only four");
        check(SchoolMath.Bonus(total, capped.RequiredDays) == 1 && SchoolMath.Bonus(6, capped.RequiredDays) == 2,
            "partner progress: ordinary RequiredDays bonus unchanged");
        var expert = new SchoolProgress(); expert.Track(0, "A", 10, true);
        check(expert.Settle(6, 6, true, (_, _) => true) == 1 && expert.RequiredDays == 5 && expert.BonusJobs == 4
            && SchoolMath.Bonus(5, expert.RequiredDays) == 2, "partner progress: expert and trade bonus unchanged");

        var batch = new SchoolProgress(); batch.Track(0, "P", maxDays: 4); batch.Track(6 * 24, "");
        int batchPayments = 0;
        check(batch.Settle(6 * 24, 6, true, (_, _) => { ++batchPayments; return true; }, daysSoFar: 2) == 2 && batchPayments == 2,
            "partner progress: batch cap includes newly earned days");
        var roundTrip = new SchoolProgress(); roundTrip.Track(0, "P", maxDays: 4); roundTrip.Track(3, "P", maxDays: 4);
        string encoded = roundTrip.Encode();
        check(BitConverter.ToInt32(Convert.FromBase64String(encoded), 0) == 2, "partner progress: writes version two");
        var restored = SchoolProgress.Decode(encoded);
        check(restored.Encode() == encoded && restored.Settle(6, 6, true, (_, _) => true, daysSoFar: 3) == 1,
            "partner progress: v2 round trip retains qualifying visits");
        check(SchoolProgress.Decode(encoded).Settle(6, 6, true, (_, _) => throw new Exception("capped payment"), daysSoFar: 4) == 0,
            "partner progress: v2 retains visit cap");
        var open = new SchoolProgress(); open.Track(0, "P", maxDays: 4);
        check(SchoolProgress.Decode(open.Encode()).Settle(6, 6, true, (_, _) => true, daysSoFar: 4) == 0,
            "partner progress: v2 retains open interval cap without saved visits");
        var minimum = new SchoolProgress();
        minimum.Track(0, "P"); minimum.Track(2, "P", maxDays: 4); minimum.Track(4, "P");
        minimum = SchoolProgress.Decode(minimum.Encode());
        check(minimum.Settle(6, 6, true, (_, _) => throw new Exception("minimum cap payment"), daysSoFar: 4) == 0,
            "partner progress: daily visit uses minimum cap across intervals");
        var legacy = SchoolProgress.Decode(SavedProgress(1));
        check(legacy.Settle(6, 6, true, (_, _) => true, daysSoFar: 5) == 1, "partner progress: v1 visit has no cap");
        legacy = SchoolProgress.Decode(SavedProgress(1));
        check(legacy.Settle(30, 6, true, (_, _) => true, daysSoFar: 4) == 2, "partner progress: v1 open interval has no cap");
        foreach (int invalid in new[] { 0, -1 })
        {
            foreach (bool visit in new[] { false, true })
            {
                bool rejected = false;
                try { SchoolProgress.Decode(SavedProgress(2, visit ? 6 : invalid, visit ? invalid : 6)); }
                catch (InvalidDataException) { rejected = true; }
                check(rejected, "partner progress: invalid v2 " + (visit ? "visit" : "interval") + " cap " + invalid);
            }
        }
    }
    private static string SavedProgress(int version, int maxDays = 6, int visitMaxDays = 6)
    {
        using (var stream = new MemoryStream())
        {
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                writer.Write(version); writer.Write(3d); writer.Write("A"); writer.Write(0); writer.Write(-1); writer.Write(false); writer.Write(false);
                if (version == 2) writer.Write(maxDays);
                writer.Write(6); writer.Write(3); writer.Write(1);
                writer.Write(0); writer.Write("A"); writer.Write(3d); writer.Write(0); writer.Write(false); writer.Write(false);
                if (version == 2) writer.Write(visitMaxDays);
            }
            return Convert.ToBase64String(stream.ToArray());
        }
    }
}
