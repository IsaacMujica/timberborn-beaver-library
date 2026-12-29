using System;
using System.Collections.Generic;
using System.Reflection;
namespace BeaverLibrary
{
    internal static class PartnerSchoolMath
    {
        internal static bool ValidSpec(int kitSeats, int kitsPerTeacher, int maxSchoolDays, string teacherSource) =>
            kitSeats >= 1 && kitSeats <= 50 && kitsPerTeacher >= 1 && kitsPerTeacher <= 50
            && maxSchoolDays >= 1 && maxSchoolDays <= 6 && !string.IsNullOrWhiteSpace(teacherSource);
        internal static int KitCapacity(int kitSeats, int kitsPerTeacher, int teachersPresent) =>
            teachersPresent <= 0 ? 0 : (int)Math.Min(kitSeats, (long)teachersPresent * kitsPerTeacher);
        /// <summary>First component whose type FullName is <paramref name="fullName"/>; null if none.</summary>
        internal static object FindByTypeName(IEnumerable<object> components, string fullName)
        {
            if (components == null || string.IsNullOrEmpty(fullName)) return null;
            foreach (var c in components)
                if (c != null && c.GetType().FullName == fullName) return c;
            return null;
        }
        internal static bool AdmitKit(bool schoolsOn, bool kitAlreadyInside, int kitsInside, int capacity) =>
            schoolsOn && (kitAlreadyInside || kitsInside < capacity);
    }
    internal sealed class TeacherSourceReader
    {
        private sealed class Entry
        {
            internal TeacherSourceReader Reader;
        }
        private static readonly Dictionary<Type, Entry> Cache = new Dictionary<Type, Entry>();
        private readonly PropertyInfo _property;
        private readonly FieldInfo _field;
        private readonly EventInfo _event;
        private TeacherSourceReader(PropertyInfo property, FieldInfo field, EventInfo changed)
        { _property = property; _field = field; _event = changed; }
        internal static TeacherSourceReader For(Type t)
        {
            if (t == null) return null;
            lock (Cache)
            {
                if (Cache.TryGetValue(t, out var cached)) return cached.Reader;
                var entry = new Entry();
                try
                {
                    const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
                    var property = t.GetProperty("TeachersPresent", flags);
                    if (property != null && (property.PropertyType != typeof(int) || property.GetGetMethod() == null
                        || property.GetIndexParameters().Length != 0)) property = null;
                    var field = property == null ? t.GetField("TeachersPresent", flags) : null;
                    if (field != null && field.FieldType != typeof(int)) field = null;
                    if (property != null || field != null)
                    {
                        var changed = t.GetEvent("TeachersChanged", flags);
                        if (changed != null && (changed.EventHandlerType != typeof(EventHandler)
                            || changed.GetAddMethod() == null || changed.GetRemoveMethod() == null)) changed = null;
                        entry.Reader = new TeacherSourceReader(property, field, changed);
                    }
                }
                catch (Exception) { }
                Cache.Add(t, entry);
                return entry.Reader;
            }
        }
        internal int Read(object source)
        {
            try { return Math.Max(0, (int)(_property != null ? _property.GetValue(source) : _field.GetValue(source))); }
            catch (Exception) { return 0; }
        }
        internal bool HasEvent => _event != null;
        internal bool Subscribe(object source, EventHandler h)
        {
            if (!HasEvent) return false;
            try { _event.AddEventHandler(source, h); return true; }
            catch (Exception) { return false; }
        }
        internal void Unsubscribe(object source, EventHandler h)
        {
            if (!HasEvent) return;
            try { _event.RemoveEventHandler(source, h); }
            catch (Exception) { }
        }
    }
}
