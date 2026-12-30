using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
namespace BeaverLibrary
{
    public static class ClockGuard
    {
        public static Action<string> ClockWarning;
        public static double Clamp(double now, double start, out bool reset)
        {
            reset = start - now > 0.1;
            return reset ? now : Math.Max(now, start);
        }
    }
    public sealed class JobKnowledge
    {
        public string Name;
        public double Xp, LastUsed;
        public bool ReachedOne;
    }
    public sealed class Activity
    {
        public double Start, End;
        public string Job = "General", Workplace = "", Library = "";
        public bool Employed, Working, Mentor, Shift, Child, Tracking = true;
        public bool StudyEnabled, BooksAvailable = true;
        public bool Blocked;
        public bool BlockedKnown = true;
        public Activity Copy() => (Activity)MemberwiseClone();
        public bool Same(Activity other) => Job == other.Job && Workplace == other.Workplace && Library == other.Library
            && Employed == other.Employed && Working == other.Working && Mentor == other.Mentor
            && Shift == other.Shift && Child == other.Child && Tracking == other.Tracking
            && StudyEnabled == other.StudyEnabled && BooksAvailable == other.BooksAvailable
            && Blocked == other.Blocked && BlockedKnown == other.BlockedKnown;
    }
    // Game-free event ledger. Time is absolute game hours, not wall clock; checkpoints are the only XP writes.
    public sealed class KnowledgeData
    {
        private bool _clockWarning;
        public BeaverStats Stats;
        public int LoadedVersion { get; private set; }
        public SchoolProgress School = new SchoolProgress();
        public int SchoolDays, JobsStarted;
        public string LastJob = "General";
        public double LastCheckpoint;
        public bool Initialized;
        public Activity Current = new Activity();
        public readonly List<Activity> Periods = new List<Activity>();
        public readonly List<JobKnowledge> Jobs = new List<JobKnowledge>();
        // Late schools: lessons 0..CourseLessons and the hours toward the next one. HadJobs outlives the 5-job pruning.
        private const int HadJobsSaved = 64;
        public int LateLessons;
        public double LateHours;
        public bool RetrainCredit;
        public readonly List<string> HadJobs = new List<string>();
        public JobKnowledge Find(string name) => Jobs.Find(j => j.Name == name);
        public void CompleteSchooling(bool enabled, int childhoodDays = 6)
        {
            if (enabled && SchoolDays >= SchoolMath.ScaledDays(School.RequiredDays, childhoodDays)) Stats?.AwardSchoolPoint(6, true);
        }
        public void Start(double now)
        {
            Initialized = true; LastCheckpoint = now; Current.Start = now;
            Jobs.Add(new JobKnowledge { Name = "General", LastUsed = now });
        }
        public JobKnowledge UseJob(string name, double now, bool schools = true, int childhoodDays = 6)
        {
            var job = Find(name);
            if (job == null)
            {
                int best = LateSchool.BestLevel(Jobs); // before the General migration removes a job
                job = new JobKnowledge { Name = name, LastUsed = now };
                if (name != "General")
                {
                    if (JobsStarted == 0)
                    {
                        var general = Find("General");
                        if (general != null)
                        {
                            job.Xp = general.Xp; job.ReachedOne = general.ReachedOne; Jobs.Remove(general);
                            foreach (var period in Periods) if (period.Job == "General") period.Job = name;
                        }
                    }
                    if (JobsStarted++ < School.BonusJobs && schools && SchoolDays >= SchoolMath.ScaledDays(4, childhoodDays))
                        job.Xp = Math.Min(XpMath.Threshold(3), Math.Max(job.Xp, XpMath.Threshold(SchoolMath.Bonus(SchoolDays, School.RequiredDays, childhoodDays))));
                    if (RetrainCredit && !HadJobs.Contains(name))
                    {
                        job.Xp = Math.Max(job.Xp, XpMath.Threshold(LateSchool.CreditLevel(best)));
                        RetrainCredit = false; LateLessons = 0; LateHours = 0;
                    }
                }
                job.ReachedOne |= XpMath.Level(job.Xp) >= 1;
                Jobs.Add(job);
            }
            if (name != "General" && !HadJobs.Contains(name)) HadJobs.Add(name);
            job.LastUsed = now;
            while (Jobs.Count(j => j.Name != "General") > 5)
                Jobs.Remove(Jobs.Where(j => j.Name != "General" && j != job).OrderBy(j => j.LastUsed).ThenBy(j => j.Name, StringComparer.Ordinal).First());
            return job;
        }
        public void Change(double now, Activity next, bool schools = true, int childhoodDays = 6)
        {
            if (!Initialized) Start(now);
            if (next.Employed && next.Job != "General")
            {
                if (LastJob == "General" && next.Job != "General") Close(now);
                LastJob = next.Job;
                if (Current.Job != next.Job || !Current.Employed) UseJob(next.Job, now, schools, childhoodDays);
            }
            else next.Job = LastJob;
            if (Current.Same(next)) return;
            Close(now); next.Start = Current.Start; Current = next;
        }
        public void Close(double now)
        {
            now = ClockGuard.Clamp(now, Current.Start, out bool reset);
            if (reset)
            {
                Current.Start = now;
                if (!_clockWarning)
                {
                    _clockWarning = true;
                    ClockGuard.ClockWarning?.Invoke("Game clock moved backwards; knowledge interval reset.");
                }
            }
            if (now > Current.Start) { var span = Current.Copy(); span.End = now; Periods.Add(span); }
            Current.Start = now;
        }
        public void Settle(double now, int age, double shiftHours, Func<string, bool> workplaceIdle,
                           Func<string, double, double> creditStudy = null, double practiceMultiplier = 1,
                           bool statBonuses = true)
        {
            Close(now);
            // Jobs may have been pruned since an earlier interval: do not resurrect discarded jobs.
            foreach (var job in Jobs)
            {
                double practice = 0;
                foreach (var span in Periods)
                {
                    if (!span.Tracking) continue;
                    double hours = span.End - span.Start;
                    bool target = span.Job == job.Name;
                    bool studying = target && span.Library.Length != 0;
                    bool blocked = target && span.Employed && (span.BlockedKnown ? span.Blocked : workplaceIdle(span.Workplace));
                    bool working = target && span.Employed && span.Working && !blocked && !studying;
                    double idle = target ? (span.Shift && !studying && !working && !blocked ? hours : 0) : hours;
                    double delta = XpMath.Delta(job.Xp, studying ? hours : 0, idle, age, span.Mentor,
                                               statBonuses ? (Stats?.Intelligence ?? 0) : 0, span.Child);
                    bool cap = target && !span.Employed && !span.Child;
                    if (studying && span.StudyEnabled && creditStudy != null)
                    {
                        // Charge only XP that can actually be earned, including the unemployed and L10 caps.
                        double gain = XpMath.Apply(job.Xp, job.ReachedOne, delta, cap) - job.Xp;
                        delta = span.BooksAvailable ? creditStudy(span.Library, Math.Max(0, gain)) : 0;
                    }
                    job.Xp = XpMath.Apply(job.Xp, job.ReachedOne, delta, cap);
                    job.ReachedOne |= XpMath.Level(job.Xp) >= 1;
                    if (span.Shift && working) practice += hours;
                }
                job.Xp += Math.Min(Math.Max(0, XpMath.Threshold(3) - job.Xp), XpMath.Practice(job.Xp, practice, shiftHours) * practiceMultiplier);
                job.ReachedOne |= XpMath.Level(job.Xp) >= 1;
            }
            Periods.Clear(); LastCheckpoint = now;
        }
        public string Encode()
        {
            using (var stream = new MemoryStream())
            {
                using (var w = new BinaryWriter(stream, Encoding.UTF8, true))
                {
                    w.Write(5); w.Write(Stats != null);
                    if (Stats != null)
                    {
                        w.Write(Stats.Intelligence); w.Write(Stats.Strength); w.Write(Stats.Stamina);
                        w.Write(Stats.RolledPoints); w.Write(Stats.Starting); w.Write(Stats.SchoolPoint);
                    }
                    w.Write(SchoolDays); w.Write(JobsStarted); w.Write(LastJob); w.Write(LastCheckpoint); w.Write(Initialized);
                    Write(w, Current); w.Write(Periods.Count); foreach (var p in Periods) Write(w, p);
                    w.Write(Jobs.Count);
                    foreach (var j in Jobs) { w.Write(j.Name); w.Write(j.Xp); w.Write(j.LastUsed); w.Write(j.ReachedOne); }
                    w.Write(School.Encode());
                    w.Write(LateLessons); w.Write(LateHours); w.Write(RetrainCredit);
                    int skipped = Math.Max(0, HadJobs.Count - HadJobsSaved); // the oldest names go first
                    w.Write(HadJobs.Count - skipped); foreach (var name in HadJobs.Skip(skipped)) w.Write(name);
                }
                return Convert.ToBase64String(stream.ToArray());
            }
        }
        public static KnowledgeData Decode(string encoded)
        {
            using (var stream = new MemoryStream(Convert.FromBase64String(encoded)))
            using (var r = new BinaryReader(stream, Encoding.UTF8))
            {
                int version = r.ReadInt32();
                if (version < 1 || version > 5) throw new InvalidDataException("Unsupported Beaver Library save version");
                var d = new KnowledgeData { LoadedVersion = version };
                if (r.ReadBoolean()) d.Stats = new BeaverStats {
                    Intelligence = Stat(r), Strength = Stat(r), Stamina = Stat(r), RolledPoints = Count(r, 6),
                    Starting = r.ReadBoolean(), SchoolPoint = r.ReadBoolean() };
                if (d.Stats != null && d.Stats.Total > 6) throw new InvalidDataException("Invalid stat total");
                d.SchoolDays = Count(r, 10000); d.JobsStarted = Count(r, int.MaxValue); d.LastJob = r.ReadString();
                d.LastCheckpoint = Number(r); d.Initialized = r.ReadBoolean(); d.Current = Read(r, version);
                int periods = Count(r, 100000); for (int i = 0; i < periods; ++i) d.Periods.Add(Read(r, version));
                int jobs = Count(r, 6);
                for (int i = 0; i < jobs; ++i)
                {
                    var j = new JobKnowledge { Name = r.ReadString(), Xp = Number(r), LastUsed = Number(r), ReachedOne = r.ReadBoolean() };
                    if (d.Find(j.Name) != null || j.Xp > XpMath.Threshold(10)) throw new InvalidDataException("Invalid job XP");
                    d.Jobs.Add(j);
                }
                if (version >= 3) d.School = SchoolProgress.Decode(r.ReadString());
                if (version >= 5)
                {
                    d.LateLessons = Count(r, LateSchool.CourseLessons); d.LateHours = Number(r); d.RetrainCredit = r.ReadBoolean();
                    int had = Count(r, HadJobsSaved);
                    for (int i = 0; i < had; ++i)
                    {
                        string name = r.ReadString();
                        if (d.HadJobs.Contains(name)) throw new InvalidDataException("Duplicate past job");
                        d.HadJobs.Add(name);
                    }
                }
                else foreach (var j in d.Jobs) if (j.Name != "General") d.HadJobs.Add(j.Name);
                if (stream.Position != stream.Length) throw new InvalidDataException("Trailing data in knowledge save");
                return d;
            }
        }
        private static int Stat(BinaryReader r) => Count(r, 3);
        private static int Count(BinaryReader r, int max)
        {
            int n = r.ReadInt32(); if (n < 0 || n > max) throw new InvalidDataException("Invalid count"); return n;
        }
        private static double Number(BinaryReader r)
        {
            double n = r.ReadDouble(); if (double.IsNaN(n) || double.IsInfinity(n) || n < 0) throw new InvalidDataException("Invalid number"); return n;
        }
        private static void Write(BinaryWriter w, Activity p)
        {
            w.Write(p.Start); w.Write(p.End); w.Write(p.Job); w.Write(p.Workplace); w.Write(p.Library);
            w.Write(p.Employed); w.Write(p.Working); w.Write(p.Mentor); w.Write(p.Shift); w.Write(p.Child); w.Write(p.Tracking); w.Write(p.StudyEnabled); w.Write(p.BooksAvailable);
            w.Write(p.Blocked);
        }
        private static Activity Read(BinaryReader r, int version)
        {
            return new Activity { Start = Number(r), End = Number(r), Job = r.ReadString(), Workplace = r.ReadString(), Library = r.ReadString(),
                Employed = r.ReadBoolean(), Working = r.ReadBoolean(), Mentor = r.ReadBoolean(), Shift = r.ReadBoolean(), Child = r.ReadBoolean(), Tracking = r.ReadBoolean(),
                StudyEnabled = version >= 2 && r.ReadBoolean(), BooksAvailable = version < 2 || r.ReadBoolean(),
                BlockedKnown = version >= 4, Blocked = version >= 4 && r.ReadBoolean() };
        }
    }
}
