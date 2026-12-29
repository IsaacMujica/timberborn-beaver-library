using System;
using System.Collections.Generic;
using System.Linq;
using BeaverLibrary;

// The registry and counter compile unchanged here, without loading game assemblies.
namespace BeaverLibrary { internal sealed class BL_WingAttachment { } }
static class SchoolRegistryTests
{
    private sealed class EqualKey
    {
        public override bool Equals(object other) => other is EqualKey;
        public override int GetHashCode() => 1;
    }
    private sealed class Visitor { internal bool Child; }
    internal static void Run(Action<bool, string> check)
    {
        var maps = new[] { SchoolRegistry.Workplaces, SchoolRegistry.Enterables, SchoolRegistry.Consumers,
            SchoolRegistry.Attractions, SchoolRegistry.NeedBehaviors, SchoolRegistry.TeacherBehaviors };
        SchoolRegistry.Clear();
        var a = new BL_WingAttachment(); var b = new BL_WingAttachment();
        var keyA = new EqualKey(); var keyB = new EqualKey();
        SchoolRegistry.Add(a, keyA, keyA, keyA, keyA, keyA, keyA);
        SchoolRegistry.Add(a, keyA, keyA, keyA, keyA, keyA, keyA);
        SchoolRegistry.Add(b, keyB, keyB, keyB, keyB, keyB, keyB);
        foreach (var map in maps)
        {
            check(map.Count == 2, "registry reference identity and idempotent registration");
            check(map.TryGetValue(keyA, out var found) && ReferenceEquals(found, a), "registry first attachment");
            check(map.TryGetValue(keyB, out found) && ReferenceEquals(found, b), "registry equal but distinct key");
            check(!map.TryGetValue(new EqualKey(), out _), "registry unrelated entity misses");
        }
        SchoolRegistry.Remove(a); SchoolRegistry.Remove(a);
        foreach (var map in maps)
            check(map.Count == 1 && !map.ContainsKey(keyA) && ReferenceEquals(map[keyB], b), "delete removes only its attachment");
        SchoolRegistry.Clear();
        foreach (var map in maps) check(map.Count == 0, "unload clears registry");
        SchoolRegistry.Add(a, null, null, null, null, null, null);
        foreach (var map in maps) check(map.Count == 0, "missing components excluded");
        SchoolRegistry.Add(a, keyA, null, null, null, null, null);
        check(SchoolRegistry.Workplaces.Count == 1 && SchoolRegistry.Enterables.Count == 0, "re-register after unload");
        SchoolRegistry.Remove(a);
        check(maps.All(m => m.Count == 0), "final deletion empties registry");

        SchoolRegistry.LibraryConsumers[keyA] = "Book";
        SchoolRegistry.LibraryConsumers[keyB] = "BL_Manual";
        check(SchoolRegistry.LibraryConsumers.Count == 2 && SchoolRegistry.LibraryConsumers[keyA] == "Book"
            && SchoolRegistry.LibraryConsumers[keyB] == "BL_Manual", "library consumer cache keeps faction and reference identity");
        SchoolRegistry.LibraryConsumers.Remove(keyA);
        check(!SchoolRegistry.LibraryConsumers.ContainsKey(keyA) && SchoolRegistry.LibraryConsumers[keyB] == "BL_Manual",
            "library deletion keeps other faction consumer");
        SchoolRegistry.Clear();
        check(SchoolRegistry.LibraryConsumers.Count == 0, "unload clears cached good ids");

        var count = new SchoolKidCount();
        var inside = new List<Visitor>();
        var random = new Random(106);
        int enters = 0, leaves = 0, rebuilds = 0;
        for (int i = 0; i < 10000; ++i)
        {
            int operation = random.Next(3);
            if (operation == 0 || inside.Count == 0)
            {
                var visitor = new Visitor { Child = random.Next(2) == 0 };
                inside.Add(visitor); count.Enter(visitor.Child); ++enters;
            }
            else if (operation == 1)
            {
                int index = random.Next(inside.Count);
                var visitor = inside[index]; inside.RemoveAt(index);
                count.Leave(visitor.Child); ++leaves;
            }
            else
            {
                // Simulate saved occupants replacing the currently known roster.
                inside.Clear();
                for (int j = random.Next(50); j > 0; --j) inside.Add(new Visitor { Child = random.Next(2) == 0 });
                count.Rebuild(inside, v => v.Child); ++rebuilds;
            }
            check(count.Inside == inside.Count(v => v.Child), "kid count matches brute force after operation " + i);
        }
        foreach (var visitor in inside) count.Leave(visitor.Child);
        check(count.Inside == 0, "last child leaving frees all slots");
        count.Rebuild(Array.Empty<Visitor>(), v => v.Child);
        check(count.Inside == 0, "empty load clears kid count");
        Console.WriteLine($"School registry: add/remove/clear and reference identity; kid count: 10,000 operations ({enters} enter, {leaves} leave, {rebuilds} rebuild), all match brute force");
    }
}
