using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BeaverLibrary
{
    /// <summary>DebugLog volume control (0.9.13). A 26-minute run of a large town with DebugLog on wrote ~42,000 per-beaver
    /// settle lines and ~27,000 critical-need lines. Events are counted per in-game day; only the first occurrence of a
    /// key per day gets its own line (up to <see cref="FirstLinesPerKind"/> per kind), plus anything forced (the beaver
    /// shown in the Knowledge panel). <see cref="Roll"/> returns the previous day's totals once the day changes.</summary>
    internal sealed class DebugDaySummary
    {
        internal const int FirstLinesPerKind = 20;
        internal const int SettleDetailsPerDay = 3;

        private sealed class Kind
        {
            internal int Events, Lines;
            internal readonly HashSet<string> Keys = new HashSet<string>();
            internal readonly HashSet<string> Ids = new HashSet<string>();
        }

        // Insertion order is kept so the summary line reads the same every day.
        private readonly List<string> _order = new List<string>();
        private readonly Dictionary<string, Kind> _kinds = new Dictionary<string, Kind>();
        private int _day = int.MinValue;
        private int _settleDetails;

        internal int Day => _day;

        /// <summary>Counts one event. True when it should get its own line: forced, or the first time today for
        /// <paramref name="key"/> while fewer than <paramref name="cap"/> (default <see cref="FirstLinesPerKind"/>) lines
        /// of this kind were written.</summary>
        internal bool Note(string kind, string id, string key, bool force = false, int cap = FirstLinesPerKind)
        {
            if (!_kinds.TryGetValue(kind, out var k)) { _kinds[kind] = k = new Kind(); _order.Add(kind); }
            k.Events++;
            k.Ids.Add(id ?? "");
            bool first = k.Keys.Add(key ?? "");
            if (!force && (!first || k.Lines >= cap)) return false;
            k.Lines++;
            return true;
        }

        /// <summary>True for the first <see cref="SettleDetailsPerDay"/> settle detail lines of the day, or when forced.</summary>
        internal bool SettleDetail(bool force)
        {
            if (force) return true;
            if (_settleDetails >= SettleDetailsPerDay) return false;
            _settleDetails++;
            return true;
        }

        /// <summary>Moves to <paramref name="day"/>. Returns the finished day's summary when the day changed and anything
        /// was counted; null otherwise.</summary>
        internal string Roll(int day)
        {
            if (day == _day) return null;
            string summary = Summary();
            _day = day;
            _kinds.Clear(); _order.Clear(); _settleDetails = 0;
            return summary;
        }

        /// <summary>The current day's totals, or null when nothing was counted.</summary>
        internal string Summary()
        {
            if (_order.Count == 0) return null;
            var line = new StringBuilder("[BeaverLibrary] day summary: day=").Append(_day.ToString(CultureInfo.InvariantCulture));
            foreach (var name in _order)
            {
                var k = _kinds[name];
                line.Append(", ").Append(name).Append(": events=").Append(k.Events)
                    .Append(" ids=").Append(k.Ids.Count).Append(" lines=").Append(k.Lines);
            }
            return line.ToString();
        }

        internal int Events(string kind) => _kinds.TryGetValue(kind, out var k) ? k.Events : 0;
        internal int Ids(string kind) => _kinds.TryGetValue(kind, out var k) ? k.Ids.Count : 0;
        internal int Lines(string kind) => _kinds.TryGetValue(kind, out var k) ? k.Lines : 0;
    }

    /// <summary>Per-settlement totals for the one summary line that replaces the per-beaver settle lines.</summary>
    internal struct SettleTotals
    {
        internal int Beavers;
        internal double XpGained, XpLost, WorkH, BlockedH, OwnIdleH, StudyH;

        internal void Add(double xpBefore, double xpAfter, double work, double blocked, double ownIdle, double study)
        {
            Beavers++;
            double d = xpAfter - xpBefore;
            if (d > 0) XpGained += d; else XpLost -= d;
            WorkH += work; BlockedH += blocked; OwnIdleH += ownIdle; StudyH += study;
        }

        internal string Text() => string.Format(CultureInfo.InvariantCulture,
            "logged={0} xpGained={1:F2} xpLost={2:F2} workH={3:F2} blockedH={4:F2} ownIdleH={5:F2} studyH={6:F2}",
            Beavers, XpGained, XpLost, WorkH, BlockedH, OwnIdleH, StudyH);
    }
}
