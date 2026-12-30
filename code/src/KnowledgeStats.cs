using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
namespace BeaverLibrary.Api
{
    public enum KnowledgeStat { Intelligence, Strength, Stamina }
    public readonly struct LevelBandCounts
    {
        public int Novice { get; }
        public int Apprentice { get; }
        public int Journeyman { get; }
        public int Master { get; }
        public int Grandmaster { get; }
        internal LevelBandCounts(int a, int b, int c, int d, int e)
        { Novice = a; Apprentice = b; Journeyman = c; Master = d; Grandmaster = e; }
        internal LevelBandCounts Add(int level) => new LevelBandCounts(Novice + (level == 0 ? 1 : 0),
            Apprentice + (level >= 1 && level <= 3 ? 1 : 0), Journeyman + (level >= 4 && level <= 6 ? 1 : 0),
            Master + (level >= 7 && level <= 9 ? 1 : 0), Grandmaster + (level == 10 ? 1 : 0));
    }
    public readonly struct KeystoneBeaver
    {
        public string EntityId { get; }
        public string Name { get; }
        internal KeystoneBeaver(string id, string name) { EntityId = id; Name = name; }
    }
    public readonly struct DailyKnowledgeTotals
    {
        public int Day { get; }
        public double StudyXp { get; }
        public int LibraryBooksUsed { get; }
        public int SchoolBooksUsed { get; }
        public int KitsWithStudyDays { get; }
        public int BonusKitsGraduated { get; }
        public double FreeHoursGained { get; }
        internal DailyKnowledgeTotals(int day, double xp = 0, int library = 0, int school = 0, int kits = 0, int graduates = 0, double freeHours = 0)
        { FreeHoursGained = freeHours; Day = day; StudyXp = xp; LibraryBooksUsed = library; SchoolBooksUsed = school; KitsWithStudyDays = kits; BonusKitsGraduated = graduates; }
        internal DailyKnowledgeTotals Add(double xp, int library, int school, int kits, int graduates, double freeHours) =>
            new DailyKnowledgeTotals(Day, StudyXp + xp, LibraryBooksUsed + library, SchoolBooksUsed + school,
                KitsWithStudyDays + kits, BonusKitsGraduated + graduates, FreeHoursGained + freeHours);
    }
    public readonly struct KnowledgeSchool
    {
        public string Name { get; }
        public string FactionTemplate { get; }
        public int KitsNow { get; }
        public int Seats { get; }
        public int TeachersPresent { get; }
        public int TeachersNeeded { get; }
        public int WingsGround { get; }
        public int WingsUpper { get; }
        public int BooksInStock { get; }
        /// <summary>Null when the school has no power need.</summary>
        public bool? Powered { get; }
        internal KnowledgeSchool(string name, string faction, int kitsNow, int seats, int teachersPresent, int teachersNeeded,
            int wingsGround, int wingsUpper, int booksInStock, bool? powered)
        {
            Name = name; FactionTemplate = faction; KitsNow = kitsNow; Seats = seats; TeachersPresent = teachersPresent;
            TeachersNeeded = teachersNeeded; WingsGround = wingsGround; WingsUpper = wingsUpper; BooksInStock = booksInStock; Powered = powered;
        }
    }
    public interface IKnowledgeStats
    {
        int ApiVersion { get; }
        int ApiMinorVersion { get; }
        double GetFreeHoursGained(int day);
        long Revision { get; }
        double SnapshotHour { get; }
        LevelBandCounts GetLevelBands(string jobTemplateName = null);
        int GetStatCount(KnowledgeStat stat, int points);
        int JobCount { get; }
        string GetJobTemplateName(int index);
        int KeystoneCount { get; }
        KeystoneBeaver GetKeystone(int index);
        DailyKnowledgeTotals GetDailyTotals(int day);
        // v1.2
        /// <summary>Localized workplace name for GetJobTemplateName(index); falls back to the template name humanised, never the raw id.</summary>
        string GetJobDisplayName(int index);
        /// <summary>Fresh int[11] allocated per call: exact levels 0..10. currentOnly counts only beavers whose current workplace is this job.</summary>
        int[] GetJobLevelCounts(string jobTemplateName, bool currentOnly);
        int GetJobWorkersNow(string jobTemplateName);
        /// <summary>Average level over the same beavers as GetJobLevelCounts; 0 when none.</summary>
        double GetJobAverageLevel(string jobTemplateName, bool currentOnly);
        int StudyingNow { get; }
        int LibrarySeatsUsed { get; }
        int LibrarySeatsTotal { get; }
        int SchoolCount { get; }
        KnowledgeSchool GetSchool(int index);
        int KitsInSchoolNow { get; }
        int MaxSchoolDays { get; }
        int GetKitSchoolDays(int days);
        /// <summary>Stat bonus percent (0, 1, 4, 9 for points 0..3), from StatEffects.</summary>
        int GetStatEffectPercent(KnowledgeStat stat, int points);
        bool StatsBonusesOn { get; }
        // v1.3: no new members here; per-beaver retraining is BeaverLibrary.Api.RetrainCredit.TryGet.
    }
    /// <summary>Game-side live reads; implemented by KnowledgeLive. Values read on demand, never cached.</summary>
    internal interface IKnowledgeLive
    {
        int StudyingNow { get; }
        int LibrarySeatsUsed { get; }
        int LibrarySeatsTotal { get; }
        int SchoolCount { get; }
        KnowledgeSchool GetSchool(int index);
        int KitsInSchoolNow { get; }
        int MaxSchoolDays { get; }
        int GetKitSchoolDays(int days);
        /// <summary>Null or empty when no localized name is known.</summary>
        string GetDisplayName(string jobTemplateName);
    }
    // Cached values change only during settlement. All public reads are allocation-free on the owner thread.
    public sealed class KnowledgeStats : IKnowledgeStats
    {
        private static KnowledgeStats _current;
        public static IKnowledgeStats Current { get { _current?.CheckThread(); return _current; } }
        private readonly int _thread = Thread.CurrentThread.ManagedThreadId;
        private readonly Dictionary<string, LevelBandCounts> _jobs = new Dictionary<string, LevelBandCounts>(StringComparer.Ordinal);
        private readonly List<string> _jobNames = new List<string>();
        private readonly BeaverLibrary.JobNames _plainNames = new BeaverLibrary.JobNames(null, null); // cached, so reads stay allocation-free
        private readonly List<KeystoneBeaver> _keystones = new List<KeystoneBeaver>();
        private readonly int[,] _spreads = new int[3, 4];
        private readonly Dictionary<int, DailyKnowledgeTotals> _days = new Dictionary<int, DailyKnowledgeTotals>();
        private readonly Dictionary<int, DailyKnowledgeTotals> _snapshotDays = new Dictionary<int, DailyKnowledgeTotals>();
        private sealed class JobTally
        {
            public readonly int[] All = new int[11];
            public readonly int[] Current = new int[11];
            public int Workers;
        }
        private readonly Dictionary<string, JobTally> _tallies = new Dictionary<string, JobTally>(StringComparer.Ordinal);
        private LevelBandCounts _overall;
        private long _revision;
        private double _snapshotHour;
        // Game-side live reads (see KnowledgeLive). Null before the game loads and after Clear: live values read as zero.
        internal IKnowledgeLive Live { get; set; }
        private void CheckThread()
        { if (Thread.CurrentThread.ManagedThreadId != _thread) throw new InvalidOperationException("Knowledge stats require the game main thread"); }
        public int ApiVersion { get { CheckThread(); return 1; } }
        public int ApiMinorVersion { get { CheckThread(); return 3; } }
        public double GetFreeHoursGained(int day) => GetDailyTotals(day).FreeHoursGained;
        public long Revision { get { CheckThread(); return _revision; } }
        public double SnapshotHour { get { CheckThread(); return _snapshotHour; } }
        public int JobCount { get { CheckThread(); return _jobNames.Count; } }
        public int KeystoneCount { get { CheckThread(); return _keystones.Count; } }
        public string GetJobTemplateName(int index) { CheckThread(); return _jobNames[index]; }
        public KeystoneBeaver GetKeystone(int index) { CheckThread(); return _keystones[index]; }
        public LevelBandCounts GetLevelBands(string jobTemplateName = null)
        { CheckThread(); return jobTemplateName == null ? _overall : _jobs.TryGetValue(jobTemplateName, out var counts) ? counts : default; }
        public int GetStatCount(KnowledgeStat stat, int points)
        {
            CheckThread();
            if ((int)stat < 0 || (int)stat > 2 || points < 0 || points > 3) throw new ArgumentOutOfRangeException();
            return _spreads[(int)stat, points];
        }
        public DailyKnowledgeTotals GetDailyTotals(int day)
        { CheckThread(); return _snapshotDays.TryGetValue(day, out var totals) ? totals : new DailyKnowledgeTotals(day); }
        private JobTally Tally(string job)
        {
            if (!_tallies.TryGetValue(job, out var tally)) _tallies.Add(job, tally = new JobTally());
            return tally;
        }
        public string GetJobDisplayName(int index)
        {
            CheckThread(); string name = GetJobTemplateName(index);
            string shown = Live?.GetDisplayName(name);
            return string.IsNullOrEmpty(shown) ? _plainNames.Get(name) : shown;
        }
        // Allocates: returns a fresh copy so callers cannot change the cached counts.
        public int[] GetJobLevelCounts(string jobTemplateName, bool currentOnly)
        {
            CheckThread(); var counts = new int[11];
            if (jobTemplateName != null && _tallies.TryGetValue(jobTemplateName, out var tally))
                Array.Copy(currentOnly ? tally.Current : tally.All, counts, counts.Length);
            return counts;
        }
        public int GetJobWorkersNow(string jobTemplateName)
        { CheckThread(); return jobTemplateName != null && _tallies.TryGetValue(jobTemplateName, out var tally) ? tally.Workers : 0; }
        public double GetJobAverageLevel(string jobTemplateName, bool currentOnly)
        {
            CheckThread();
            if (jobTemplateName == null || !_tallies.TryGetValue(jobTemplateName, out var tally)) return 0;
            var counts = currentOnly ? tally.Current : tally.All;
            long beavers = 0, levels = 0;
            for (int level = 0; level < counts.Length; ++level) { beavers += counts[level]; levels += (long)level * counts[level]; }
            return beavers == 0 ? 0 : (double)levels / beavers;
        }
        public int StudyingNow { get { CheckThread(); return Live?.StudyingNow ?? 0; } }
        public int LibrarySeatsUsed { get { CheckThread(); return Live?.LibrarySeatsUsed ?? 0; } }
        public int LibrarySeatsTotal { get { CheckThread(); return Live?.LibrarySeatsTotal ?? 0; } }
        public int SchoolCount { get { CheckThread(); return Live?.SchoolCount ?? 0; } }
        public KnowledgeSchool GetSchool(int index)
        {
            CheckThread();
            if (index < 0 || index >= SchoolCount) throw new ArgumentOutOfRangeException(nameof(index));
            return Live.GetSchool(index);
        }
        public int KitsInSchoolNow { get { CheckThread(); return Live?.KitsInSchoolNow ?? 0; } }
        public int MaxSchoolDays { get { CheckThread(); return Live?.MaxSchoolDays ?? 0; } }
        public int GetKitSchoolDays(int days)
        {
            CheckThread();
            if (days < 0 || days > MaxSchoolDays) throw new ArgumentOutOfRangeException(nameof(days));
            return Live?.GetKitSchoolDays(days) ?? 0;
        }
        public int GetStatEffectPercent(KnowledgeStat stat, int points)
        {
            CheckThread();
            if ((int)stat < 0 || (int)stat > 2) throw new ArgumentOutOfRangeException(nameof(stat));
            return (int)Math.Round(BeaverLibrary.StatEffects.Percent(points) * 100, MidpointRounding.AwayFromZero);
        }
        public bool StatsBonusesOn { get { CheckThread(); return BeaverLibrary.ShadowSettings.StatsGiveBonuses; } }
        internal void Activate() { CheckThread(); _current = this; }
        internal void Clear()
        {
            CheckThread(); BeginRefresh(); _days.Clear(); _snapshotDays.Clear(); _revision = 0; _snapshotHour = 0; Live = null;
            if (_current == this) _current = null;
        }
        internal void BeginRefresh()
        { CheckThread(); _overall = default; _jobs.Clear(); _jobNames.Clear(); _keystones.Clear(); _tallies.Clear(); Array.Clear(_spreads, 0, _spreads.Length); }
        // currentJob: template name of the beaver's current workplace, or null when unemployed.
        internal void AddBeaver(string id, string name, KnowledgeData data, string currentJob = null)
        {
            CheckThread(); if (data.Stats == null) return;
            int highest = 0;
            foreach (var job in data.Jobs)
            {
                int level = XpMath.Level(job.Xp); highest = Math.Max(highest, level);
                _jobs.TryGetValue(job.Name, out var counts); _jobs[job.Name] = counts.Add(level);
                ++Tally(job.Name).All[level];
            }
            if (currentJob != null)
            {
                // A worker without a knowledge entry for its workplace counts at level 0.
                var tally = Tally(currentJob); ++tally.Workers;
                ++tally.Current[XpMath.Level(data.Find(currentJob)?.Xp ?? 0)];
            }
            _overall = _overall.Add(highest);
            ++_spreads[0, data.Stats.Intelligence]; ++_spreads[1, data.Stats.Strength]; ++_spreads[2, data.Stats.Stamina];
            if (data.Stats.Keystone) _keystones.Add(new KeystoneBeaver(id, name));
        }
        internal void EndRefresh(double hour)
        {
            CheckThread(); _jobNames.Clear(); _jobNames.AddRange(_jobs.Keys); _jobNames.Sort(StringComparer.Ordinal);
            _keystones.Sort((a, b) => string.CompareOrdinal(a.EntityId, b.EntityId));
            _snapshotDays.Clear(); foreach (var p in _days) _snapshotDays.Add(p.Key, p.Value);
            _snapshotHour = hour; ++_revision;
        }
        internal void Record(int day, double xp = 0, int library = 0, int school = 0, int kits = 0, int graduates = 0, double freeHours = 0)
        {
            CheckThread(); if (!_days.TryGetValue(day, out var totals)) totals = new DailyKnowledgeTotals(day);
            _days[day] = totals.Add(xp, library, school, kits, graduates, freeHours);
        }
        internal string EncodeDays()
        {
            using (var s = new MemoryStream())
            {
                using (var w = new BinaryWriter(s, System.Text.Encoding.UTF8, true))
                {
                    w.Write(2); w.Write(_days.Count);
                    foreach (var p in _days) { var d = p.Value; w.Write(d.Day); w.Write(d.StudyXp); w.Write(d.LibraryBooksUsed); w.Write(d.SchoolBooksUsed); w.Write(d.KitsWithStudyDays); w.Write(d.BonusKitsGraduated); w.Write(d.FreeHoursGained); }
                }
                return Convert.ToBase64String(s.ToArray());
            }
        }
        internal void DecodeDays(string encoded)
        {
            var decoded = new Dictionary<int, DailyKnowledgeTotals>();
            using (var s = new MemoryStream(Convert.FromBase64String(encoded)))
            using (var r = new BinaryReader(s))
            {
                int version = r.ReadInt32();
                if (version != 1 && version != 2) throw new InvalidDataException("Knowledge statistics version");
                int count = r.ReadInt32(); if (count < 0 || count > 1000000) throw new InvalidDataException("Knowledge statistics count");
                for (int i = 0; i < count; ++i)
                {
                    var d = new DailyKnowledgeTotals(r.ReadInt32(), r.ReadDouble(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), version >= 2 ? r.ReadDouble() : 0);
                    if (d.Day < 0 || double.IsNaN(d.FreeHoursGained) || double.IsInfinity(d.FreeHoursGained) || d.FreeHoursGained < 0 || double.IsNaN(d.StudyXp) || double.IsInfinity(d.StudyXp) || d.StudyXp < 0 || d.LibraryBooksUsed < 0 || d.SchoolBooksUsed < 0 || d.KitsWithStudyDays < 0 || d.BonusKitsGraduated < 0 || decoded.ContainsKey(d.Day))
                        throw new InvalidDataException("Knowledge statistics values");
                    decoded.Add(d.Day, d);
                }
                if (s.Position != s.Length) throw new InvalidDataException("Knowledge statistics trailing data");
            }
            _days.Clear(); foreach (var p in decoded) _days.Add(p.Key, p.Value);
        }
    }
}
