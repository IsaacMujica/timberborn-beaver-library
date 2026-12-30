using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BuildingKit;
namespace BeaverLibrary
{
    public readonly struct SchoolCell
    {
        public readonly int X, Y, Z;
        public SchoolCell(int x, int y, int z = 0) { X = x; Y = y; Z = z; }
    }
    public sealed class SchoolPlot
    {
        public string Id, Kind;
        public int Order;
        public bool Finished;
        public SchoolCell[] Cells;
        public SchoolCell? Facing;
    }
    // IT Training Halls (0.9.1): schools with no wings; the Large Hall has every wing effect built in.
    // Late schools (1.1.0) teach adults only; IsSchool stays false for them, so no kit path sees them.
    public static class HallRules
    {
        public const string Small = "BL_TrainingHall", Large = "BL_TrainingHallLarge";
        public const string TradeLodge = "BL_TradeLodge", RetrainingLine = "BL_RetrainingLine";
        public static int LateSeats(string kind) => kind == TradeLodge ? 8 : kind == RetrainingLine ? 12 : 0;
        public static bool IsLateSchool(string kind) => LateSeats(kind) > 0;
        public static bool IsHall(string kind) => kind == Small || kind == Large;
        public static bool IsSchool(string kind) => kind == "BL_Academy" || kind == "BL_Schoolhouse" || IsHall(kind);
        public static bool AcademySized(string kind) => kind == "BL_Academy" || kind == Large;
        public static int BuiltInClassrooms(string kind) => kind == Large ? 1 : 0;
        public static bool HasBuiltIn(string kind, string wing) => kind == Large;
    }
    public static class SchoolMath
    {
        // Rule: 4 ground + 4 upper, three floors.
        public static readonly PartRules WingRules = new PartRules
        {
            MainTemplates = new[] { "BL_Academy" }, MaxGround = 4, MaxUpper = 4, MaxTotal = 8,
            MaxPerKind = int.MaxValue, OnMainRoof = true, FloorLimit = 2
        };
        public static bool Touches(SchoolCell[] a, SchoolCell[] b) => a.Any(x => b.Any(y =>
            x.Z == y.Z && Math.Abs(x.X - y.X) + Math.Abs(x.Y - y.Y) == 1));
        // Stable ownership across load order; a wing belongs to at most one Academy.
        public static Dictionary<string, (string Academy, int Floor)> Attach(IEnumerable<SchoolPlot> plots) =>
            AttachedPartMath.Attach(Pieces(plots));

        public static bool CanPlace(IReadOnlyList<SchoolPlot> plots,
            Dictionary<string, (string Academy, int Floor)> attached, SchoolPlot candidate) =>
            AttachedPartMath.CanPlace(Pieces(plots), attached, Piece(candidate));

        private static PartPiece[] Pieces(IEnumerable<SchoolPlot> plots) => plots
            .Where(p => p.Kind == "BL_Academy" || p.Kind.StartsWith("BL_Wing", StringComparison.Ordinal))
            .Select(Piece).ToArray();

        private static PartPiece Piece(SchoolPlot plot) => new PartPiece
        {
            Id = plot.Id, Order = plot.Order, IsMain = plot.Kind == "BL_Academy", Template = plot.Kind,
            Cells = plot.Cells.Select(c => new PartCell(c.X, c.Y, c.Z)).ToArray(),
            Facing = plot.Facing.HasValue
                ? new PartCell(plot.Facing.Value.X, plot.Facing.Value.Y, 0) : (PartCell?)null,
            Rules = plot.Kind == "BL_Academy" ? null : WingRules
        };
        public static int Teachers(bool academy, int classrooms) => (academy ? 2 : 1) + (academy ? classrooms : 0);
        public static int Kits(bool academy, int classrooms) => Teachers(academy, classrooms) * 6;
        public static int StudyingCapacity(int kits, int teachersPresent) => Math.Min(kits, Math.Max(0, teachersPresent) * 6);
        public static int RequiredDays(int teacherLevel) => Math.Max(5, (int)Math.Ceiling(6 * (1 - .2 * Math.Max(0, Math.Min(10, teacherLevel)) / 10)));
        public static int ScaledDays(int threshold, int childhoodDays = 6) =>
            Math.Max(1, (int)Math.Round(threshold * Math.Max(1, childhoodDays) / 6.0, MidpointRounding.AwayFromZero));
        public static int Bonus(int days, int requiredDays, int childhoodDays = 6) =>
            days >= ScaledDays(requiredDays, childhoodDays) ? 2 : days >= ScaledDays(4, childhoodDays) ? 1 : 0;
        public static double BookUnits(bool reading) => StudyBooks.XpPerBook / (reading ? 5 : 4);
        // On every load the game opens one good in a building that has none open. Our schools never use an opened good (they pay
        // from the stock), so there it would be lost. One that an older version opened stays as it is: then the game takes nothing.
        public static bool GameMayOpenGoods(bool school, List<float> opened) => !school || opened.TrueForAll(left => left > 0);
    }
    // Saved per-kit intervals, split at midnight. Settlement is once per calendar day, at shift end.
    public sealed class SchoolProgress
    {
        private sealed class Visit
        {
            internal int Day, Level, MaxDays;
            internal string School;
            internal double Hours;
            internal bool Trade, Reading;
        }
        private readonly List<Visit> _visits = new List<Visit>();
        private double _start;
        private string _school = "";
        private int _level, _lastSettled = -1;
        // Cap on total school days for visits here (scaled like the bonus thresholds); int.MaxValue = no cap.
        private int _maxDays = int.MaxValue;
        private bool _trade, _reading;
        private bool _clockWarning;
        public int RequiredDays = 6, BonusJobs = 3;
        public void Track(double now, string school, int level = 0, bool trade = false, bool reading = false, int maxDays = int.MaxValue)
        {
            if (maxDays < 1) throw new ArgumentOutOfRangeException(nameof(maxDays));
            Close(now); _school = school ?? ""; _level = level; _trade = trade; _reading = reading; _maxDays = maxDays;
        }
        private void Close(double now)
        {
            now = ClockGuard.Clamp(now, _start, out bool reset);
            if (reset)
            {
                _start = now;
                if (!_clockWarning)
                {
                    _clockWarning = true;
                    ClockGuard.ClockWarning?.Invoke("School clock moved backwards; school interval reset.");
                }
            }
            while (_start < now)
            {
                int day = (int)Math.Floor(_start / 24);
                double end = Math.Min(now, (day + 1) * 24.0);
                if (_school.Length != 0 && day > _lastSettled)
                {
                    var v = _visits.Find(x => x.Day == day && x.School == _school);
                    if (v == null) { v = new Visit { Day = day, School = _school, Level = _level, MaxDays = _maxDays }; _visits.Add(v); }
                    v.Hours += end - _start; v.Level = Math.Min(v.Level, _level);
                    v.MaxDays = Math.Min(v.MaxDays, _maxDays);
                    v.Trade |= _trade; v.Reading |= _reading;
                }
                _start = end;
            }
        }
        public int Settle(double now, double studyDayHours, bool enabled, Func<string, double, bool> pay, Action<int> awardedDay = null, int daysSoFar = 0)
        {
            if (!(studyDayHours > 0 && studyDayHours <= 24)) throw new ArgumentOutOfRangeException(nameof(studyDayHours));
            Close(now); int earned = 0, today = (int)Math.Floor(now / 24);
            foreach (var day in _visits.Where(v => v.Day <= today).GroupBy(v => v.Day).OrderBy(g => g.Key))
            {
                // A day can include a transfer between schools. Charge the school providing most of its hours.
                var primary = day.OrderByDescending(v => v.Hours).ThenBy(v => v.School, StringComparer.Ordinal).First();
                if (enabled && primary.MaxDays > (long)daysSoFar + earned && day.Sum(v => v.Hours) + 1e-9 >= studyDayHours
                    && pay(primary.School, SchoolMath.BookUnits(primary.Reading)))
                {
                    ++earned; awardedDay?.Invoke(day.Key); RequiredDays = Math.Min(RequiredDays, SchoolMath.RequiredDays(day.Min(v => v.Level)));
                    if (day.Any(v => v.Trade)) BonusJobs = 4;
                }
            }
            _lastSettled = Math.Max(_lastSettled, today); _visits.RemoveAll(v => v.Day <= today); return earned;
        }
        public string Encode()
        {
            using (var s = new MemoryStream())
            {
                using (var w = new BinaryWriter(s, Encoding.UTF8, true))
                {
                    w.Write(2); w.Write(_start); w.Write(_school); w.Write(_level); w.Write(_lastSettled); w.Write(_trade); w.Write(_reading); w.Write(_maxDays);
                    w.Write(RequiredDays); w.Write(BonusJobs); w.Write(_visits.Count);
                    foreach (var v in _visits) { w.Write(v.Day); w.Write(v.School); w.Write(v.Hours); w.Write(v.Level); w.Write(v.Trade); w.Write(v.Reading); w.Write(v.MaxDays); }
                }
                return Convert.ToBase64String(s.ToArray());
            }
        }
        public static SchoolProgress Decode(string encoded)
        {
            using (var s = new MemoryStream(Convert.FromBase64String(encoded)))
            using (var r = new BinaryReader(s))
            {
                int version = r.ReadInt32();
                if (version != 1 && version != 2) throw new InvalidDataException("School save version");
                var p = new SchoolProgress { _start = r.ReadDouble(), _school = r.ReadString(), _level = r.ReadInt32(),
                    _lastSettled = r.ReadInt32(), _trade = r.ReadBoolean(), _reading = r.ReadBoolean(),
                    _maxDays = version == 2 ? r.ReadInt32() : int.MaxValue, RequiredDays = r.ReadInt32(), BonusJobs = r.ReadInt32() };
                int count = r.ReadInt32();
                if (!Finite(p._start) || p._level < 0 || p._level > 10 || p._lastSettled < -1 || p.RequiredDays < 5 || p.RequiredDays > 6
                    || p._maxDays < 1 || p.BonusJobs < 3 || p.BonusJobs > 4 || count < 0 || count > 10000) throw new InvalidDataException("School save values");
                for (int i = 0; i < count; ++i)
                {
                    var v = new Visit { Day = r.ReadInt32(), School = r.ReadString(), Hours = r.ReadDouble(), Level = r.ReadInt32(),
                        Trade = r.ReadBoolean(), Reading = r.ReadBoolean(), MaxDays = version == 2 ? r.ReadInt32() : int.MaxValue };
                    if (v.Day < 0 || !Finite(v.Hours) || v.Hours > 24 || v.Level < 0 || v.Level > 10 || v.MaxDays < 1) throw new InvalidDataException("School visit");
                    p._visits.Add(v);
                }
                if (s.Position != s.Length) throw new InvalidDataException("School trailing data"); return p;
            }
        }
        private static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v) && v >= 0;
    }
}
