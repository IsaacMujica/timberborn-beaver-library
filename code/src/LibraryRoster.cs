using System;
using System.Collections.Generic;
namespace BeaverLibrary
{
    // Snapshot each visitor's contribution so job/level changes can remove the old count.
    public sealed class LibraryRoster<T>
    {
        private readonly Dictionary<string, HashSet<T>> _visitors = new Dictionary<string, HashSet<T>>();
        private readonly Dictionary<(string library, string job), int> _mentorCount = new Dictionary<(string, string), int>();
        private readonly Dictionary<T, (string library, string job, bool mentor)> _entries = new Dictionary<T, (string, string, bool)>();

        public IEnumerable<T> Visitors(string library) =>
            _visitors.TryGetValue(library, out var visitors) ? (IEnumerable<T>)visitors : Array.Empty<T>();

        public int MentorCount(string library, string job) =>
            _mentorCount.TryGetValue((library, job), out var count) ? count : 0;

        public bool HasMentor(T visitor, string library, string job) => MentorCount(library, job)
            - (_entries.TryGetValue(visitor, out var entry) && entry.library == library && entry.job == job && entry.mentor ? 1 : 0) > 0;

        public bool Update(T visitor, string library, string job, int level)
        {
            bool mentor = level >= 7;
            if (_entries.TryGetValue(visitor, out var old) && old == (library, job, mentor)) return false;
            if (old.library == library && !string.IsNullOrEmpty(library))
            {
                if (old.mentor) Decrement(library, old.job);
                if (mentor) _mentorCount[(library, job)] = MentorCount(library, job) + 1;
                _entries[visitor] = (library, job, mentor);
                return true;
            }
            bool removed = Remove(visitor);
            if (string.IsNullOrEmpty(library)) return removed;
            if (!_visitors.TryGetValue(library, out var visitors)) _visitors.Add(library, visitors = new HashSet<T>());
            visitors.Add(visitor); _entries.Add(visitor, (library, job, mentor));
            if (mentor) _mentorCount[(library, job)] = MentorCount(library, job) + 1;
            return true;
        }

        public bool Remove(T visitor)
        {
            if (!_entries.TryGetValue(visitor, out var entry)) return false;
            _entries.Remove(visitor);
            var visitors = _visitors[entry.library]; visitors.Remove(visitor);
            if (visitors.Count == 0) _visitors.Remove(entry.library);
            if (entry.mentor) Decrement(entry.library, entry.job);
            return true;
        }

        private void Decrement(string library, string job)
        {
            int count = MentorCount(library, job) - 1;
            if (count == 0) _mentorCount.Remove((library, job));
            else _mentorCount[(library, job)] = count;
        }

        public void Clear() { _entries.Clear(); _visitors.Clear(); _mentorCount.Clear(); }
    }
}
