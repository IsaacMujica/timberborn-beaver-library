using System.Collections.Generic;
using System.Runtime.CompilerServices;
namespace BeaverLibrary
{
    internal sealed class ReferenceEqualityComparer : IEqualityComparer<object>
    {
        internal static readonly ReferenceEqualityComparer Instance = new ReferenceEqualityComparer();
        private ReferenceEqualityComparer() { }
        public new bool Equals(object x, object y) => ReferenceEquals(x, y);
        public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
    }

    // Only populated by relevant, non-preview attachments during entity initialization/load.
    internal static class SchoolRegistry
    {
        internal static System.Action Changed { get; set; }
        internal static int Version { get; private set; }
        private static void NotifyChanged()
        {
            unchecked { ++Version; }
            Changed?.Invoke();
        }
        internal static readonly Dictionary<object, BL_WingAttachment> Workplaces = NewMap();
        internal static readonly Dictionary<object, BL_WingAttachment> Enterables = NewMap();
        internal static readonly Dictionary<object, BL_WingAttachment> Consumers = NewMap();
        internal static readonly Dictionary<object, BL_WingAttachment> Attractions = NewMap();
        internal static readonly Dictionary<object, BL_WingAttachment> NeedBehaviors = NewMap();
        internal static readonly Dictionary<object, BL_WingAttachment> TeacherBehaviors = NewMap();
        // GoodConsumingBuilding -> cached study good id, for passive Library consumption statistics.
        internal static readonly Dictionary<object, string> LibraryConsumers = new Dictionary<object, string>(ReferenceEqualityComparer.Instance);
        private static Dictionary<object, BL_WingAttachment> NewMap() =>
            new Dictionary<object, BL_WingAttachment>(ReferenceEqualityComparer.Instance);

        internal static void Add(BL_WingAttachment b, object workplace, object enterable, object consumer,
            object attraction, object needBehavior, object teacherBehavior)
        {
            Add(Workplaces, workplace, b); Add(Enterables, enterable, b); Add(Consumers, consumer, b);
            Add(Attractions, attraction, b); Add(NeedBehaviors, needBehavior, b); Add(TeacherBehaviors, teacherBehavior, b);
            NotifyChanged();
        }
        private static void Add(Dictionary<object, BL_WingAttachment> map, object key, BL_WingAttachment b)
        { if (key != null) map[key] = b; }
        internal static void Remove(BL_WingAttachment b)
        {
            Remove(Workplaces, b); Remove(Enterables, b); Remove(Consumers, b);
            Remove(Attractions, b); Remove(NeedBehaviors, b); Remove(TeacherBehaviors, b);
            NotifyChanged();
        }
        private static void Remove(Dictionary<object, BL_WingAttachment> map, BL_WingAttachment b)
        {
            object key = null;
            foreach (var pair in map)
                if (ReferenceEquals(pair.Value, b)) { key = pair.Key; break; }
            if (key != null) map.Remove(key);
        }
        internal static void AddLibraryConsumer(object consumer, string goodId)
        {
            LibraryConsumers[consumer] = goodId;
            NotifyChanged();
        }
        internal static void RemoveLibraryConsumer(object consumer)
        {
            if (LibraryConsumers.Remove(consumer)) NotifyChanged();
        }
        internal static void Clear()
        {
            Workplaces.Clear(); Enterables.Clear(); Consumers.Clear();
            Attractions.Clear(); NeedBehaviors.Clear(); TeacherBehaviors.Clear(); LibraryConsumers.Clear();
            NotifyChanged();
        }
    }

    internal sealed class SchoolKidCount
    {
        internal int Inside { get; private set; }
        internal void Enter(bool child) { if (child) ++Inside; }
        internal void Leave(bool child) { if (child) --Inside; }
        internal void Rebuild<T>(IEnumerable<T> enterers, System.Func<T, bool> child)
        {
            Inside = 0;
            foreach (var enterer in enterers) Enter(child(enterer));
        }
    }
}
