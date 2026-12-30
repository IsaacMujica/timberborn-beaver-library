using System;
using System.Collections.Generic;
using System.Reflection;
using BeaverLibrary.Api;
using Timberborn.LifeSystem;
using HarmonyLib;
using Timberborn.BaseComponentSystem;
using Timberborn.Beavers;
using Timberborn.Buildings;
using Timberborn.Characters;
using Timberborn.EnterableSystem;
using Timberborn.EntitySystem;
using Timberborn.Persistence;
using Timberborn.Goods;
using Timberborn.InventorySystem;
using Timberborn.GoodConsumingBuildingSystem;
using Timberborn.SingletonSystem;
using Timberborn.TemplateSystem;
using Timberborn.TimeSystem;
using Timberborn.Workshops;
using Timberborn.WorkSystem;
using Timberborn.StatusSystem;
using Timberborn.WorldPersistence;
using Timberborn.Localization;
namespace BeaverLibrary
{
    public sealed class KnowledgeService : ILoadableSingleton, IPostLoadableSingleton, IUnloadableSingleton, ISaveableSingleton
    {
        private static readonly SingletonKey Key = new SingletonKey("BL_ShadowKnowledge");
        private static readonly PropertyKey<string> SeedKey = new PropertyKey<string>("WorldSeed");
        private static readonly PropertyKey<string> StatsKey = new PropertyKey<string>("DailyStatsV1");
        private readonly KnowledgeStats _stats;
        private readonly LifeService _life;
        private readonly FieldInfo _childhood = AccessTools.Field(typeof(LifeService), "_daysOfChildhood");
        private string _unreadableStats;
        internal int ChildhoodDays => Math.Max(1, (int)_childhood.GetValue(_life));
        internal int Day => (int)Math.Floor(Now / 24);
        // DebugLog only: per-day counts so a long run writes tens of lines a day, not thousands (0.9.13).
        internal static readonly DebugDaySummary DebugDay = new DebugDaySummary();
        /// <summary>The beaver shown in the Knowledge panel: its settle and critical-need lines always print.</summary>
        internal static BL_BeaverKnowledge Watched;
        /// <summary>DebugLog only: counts the event and says whether it gets its own line.</summary>
        internal bool DebugNote(string kind, string id, string key, bool force = false, int cap = DebugDaySummary.FirstLinesPerKind)
        {
            DebugRoll();
            return DebugDay.Note(kind, id, key, force, cap);
        }
        internal void DebugRoll()
        {
            var summary = DebugDay.Roll(Day);
            if (summary != null) UnityEngine.Debug.Log(summary);
        }
        internal KnowledgeStats Stats => _stats;
        private readonly EventBus _events;
        private readonly IDayNightCycle _clock;
        private readonly WorkingHoursManager _hours;
        private readonly ISingletonLoader _loader;
        private readonly ILoc _loc;
        private readonly HashSet<BL_BeaverKnowledge> _beavers = new HashSet<BL_BeaverKnowledge>();
        private readonly Dictionary<BL_BeaverKnowledge, string> _libraries = new Dictionary<BL_BeaverKnowledge, string>();
        private readonly LibraryRoster<BL_BeaverKnowledge> _roster = new LibraryRoster<BL_BeaverKnowledge>();
        private readonly Dictionary<string, Workplace> _workplaces = new Dictionary<string, Workplace>();
        private readonly Dictionary<Workplace, bool> _blocked = new Dictionary<Workplace, bool>();
        private readonly Dictionary<string, BL_LibraryActivity> _studyLibraries = new Dictionary<string, BL_LibraryActivity>();
        private bool _settling;
        private string _seed;
        internal static KnowledgeService Instance;
        // PartialDayNumber is float; its steps reach ~0.01 h late in a colony.
        internal double Now => ((double)_clock.DayNumber + _clock.DayProgress) * 24;
        internal double ShiftHours => _hours.WorkedPartOfDay * 24;
        private double ShiftStart => Math.Floor(Now / 24) * 24 + _hours.EndHours - ShiftHours;
        internal string Seed
        {
            get
            {
                if (_seed == null) _seed = _loader.TryGetSingleton(Key, out var data) && data.Has(SeedKey)
                    ? data.Get(SeedKey) : Guid.NewGuid().ToString("N");
                return _seed;
            }
        }
        public KnowledgeService(EventBus events, IDayNightCycle clock, WorkingHoursManager hours, ISingletonLoader loader, LifeService life, KnowledgeStats stats, JobNameSource jobNames, ILoc loc)
        {
            _loc = loc; JobNames = jobNames.Names; _events = events; _clock = clock; _hours = hours; _loader = loader; _life = life; _stats = stats;
            ClockGuard.ClockWarning = msg => { if (ShadowSettings.DebugLog) UnityEngine.Debug.LogWarning("[BeaverLibrary] " + msg); };
        }
        // Set first thing in Unload: teardown events (deletes, unassigns) then never touch beaver bonuses.
        // Instance field: each game scene binds a fresh service, so a newly loaded save starts with false.
        internal bool Unloading { get; private set; }
        internal JobNames JobNames { get; }
        public void Load()
        {
            Unloading = false;
            Instance = this; _stats.Activate(); _stats.Live = new KnowledgeLive(this);
            if (_loader.TryGetSingleton(Key, out var saved) && saved.Has(StatsKey))
            {
                string encoded = saved.Get(StatsKey);
                try { _stats.DecodeDays(encoded); }
                catch (Exception e) { _unreadableStats = encoded; ShadowLog.Once("daily stats load", e); }
            }
            _ = Seed; _events.Register(this); ShadowSettings.Changed += SettingsChanged;
            try { Kit.Start(this); }
            catch (Exception e) { ShadowLog.Once("beaver kit start", e); }
        }
        // Saved beavers load after every singleton's Load and before PostLoad, so this is the first point where they are known.
        public void PostLoad() => Observe("knowledge snapshot at load", () => { if (_beavers.Count > 0) RefreshSnapshot(Now); });
        public void Save(ISingletonSaver saver)
        {
            var saved = saver.GetSingleton(Key); saved.Set(SeedKey, Seed);
            saved.Set(StatsKey, _unreadableStats ?? _stats.EncodeDays());
        }
        public void Unload()
        {
            Unloading = true;
            Watched = null; // static: must not keep a beaver of the old map alive after unload
            // No bonus removal here: BonusManager is not saved and the game discards every entity on unload, and
            // touching a destroyed beaver (e.g. a kit that grew up) threw NREs in 0.8.6. Only our own state is cleared.
            _stats.Clear();
            try { Kit.Stop(); }
            catch (Exception e) { ShadowLog.Once("beaver kit stop", e); }
            SchoolRuntime.Clear(); SchoolRegistry.Clear(); ShadowLog.Clear();
            _events.Unregister(this); ShadowSettings.Changed -= SettingsChanged;
            _beavers.Clear(); _libraries.Clear(); _roster.Clear(); _workplaces.Clear(); _blocked.Clear(); _studyLibraries.Clear(); if (Instance == this) Instance = null;
        }
        private static readonly HashSet<int> LoggedFormats = new HashSet<int>();
        // DebugLog only: one line per save format version seen in this game session.
        internal static void LogFormatOnce(int version)
        {
            if (ShadowSettings.DebugLog && LoggedFormats.Add(version))
                UnityEngine.Debug.Log($"[BeaverLibrary] knowledge save format v{version} loaded");
        }
        internal static string Id(BaseComponent entity) => entity?.GetComponent<EntityComponent>()?.EntityId.ToString("N") ?? "";
        internal static bool IsLibrary(Enterable building) =>
            building != null && (building.GetComponent<TemplateSpec>()?.TemplateName ?? "").StartsWith("BL_Library", StringComparison.Ordinal);
        internal void Register(BL_BeaverKnowledge beaver)
        {
            if (beaver == null || !beaver.Valid || !_beavers.Add(beaver)) return;
            if (!beaver.Data.Initialized) beaver.Data.Start(Now);
            if (beaver.Data.Stats == null)
                beaver.Data.Stats = StatRoll.Roll(Id(beaver), Seed, beaver.Founder);
            RestoreLibrary(beaver);
        }
        // Beaver Kit events (Kit.cs). Every stock beaver carries BL_BeaverKnowledge; bots and other mods' beings may not.
        internal void Appeared(BaseComponent being) => Observe("kit appeared", () =>
        {
            var beaver = being?.GetComponent<BL_BeaverKnowledge>();
            if (beaver != null && _beavers.Contains(beaver)) Sync(beaver);
        });
        // Founders come from the starting beavers; the Kit names the origin in Life.Born, before or after our Register.
        internal void Born(BaseComponent being) => Observe("kit born", () =>
        {
            var beaver = being?.GetComponent<BL_BeaverKnowledge>();
            if (beaver == null || !beaver.Valid || !Kit.IsFounder(being)) return;
            beaver.Founder = true;
            if (beaver.Data.Stats == null) return;
            beaver.Data.Stats = StatRoll.Roll(Id(beaver), Seed, true);
            if (_beavers.Contains(beaver)) Sync(beaver);
        });
        // The adult gets the kit's knowledge (and school bonus); the kit is dropped right after, never touched again.
        internal void GrewUp(BaseComponent kit, BaseComponent adult) => Observe("kit grew up", () =>
        {
            var source = kit?.GetComponent<BL_BeaverKnowledge>();
            var target = adult?.GetComponent<BL_BeaverKnowledge>();
            if (source == null || !source.Valid || target == null) return;
            SchoolRuntime.GrowUp(source);
            var data = KnowledgeData.Decode(source.Data.Encode());
            target.Data = data;
            Register(target); // idempotent; Sync skips beavers not yet registered, so the adult gets its bonuses now
            Sync(target);
            source.RefreshStats(true);
            source.RemoveSpeed();
            Forget(source);
            if (ShadowSettings.Schools && SchoolMath.Bonus(data.SchoolDays, data.School.RequiredDays, ChildhoodDays) > 0)
                _stats.Record(Day, graduates: 1);
        });
        internal string KeystoneTitle(BaseComponent being)
        {
            if (!LibraryModStarter.MainThread || Unloading || !ShadowSettings.KeystoneTitle) return null;
            var beaver = being?.GetComponent<BL_BeaverKnowledge>();
            return beaver?.Valid == true && beaver.Data.Stats?.Keystone == true ? _loc.T("BL.Stat.Keystone") : null;
        }
        internal void Forget(BL_BeaverKnowledge beaver)
        {
            _libraries.TryGetValue(beaver, out var library);
            _beavers.Remove(beaver); _libraries.Remove(beaver); _roster.Remove(beaver);
            if (!string.IsNullOrEmpty(library)) RefreshLibrary(library);
        }
        // Live registry reads for KnowledgeLive; no per-tick work.
        internal IEnumerable<BL_BeaverKnowledge> Beavers => _beavers;
        internal IEnumerable<Workplace> Workplaces => _workplaces.Values;
        internal int BeaversInLibraries
        {
            get { int inside = 0; foreach (var library in _libraries.Values) if (library.Length != 0) ++inside; return inside; }
        }
        internal void AddLibrary(BL_LibraryActivity library) => _studyLibraries[Id(library)] = library;
        internal void RemoveLibrary(BL_LibraryActivity library) => _studyLibraries.Remove(Id(library));
        internal bool HasBooks(string library) => _studyLibraries.TryGetValue(library, out var building) && building.HasBooks;
        internal void BooksChanged(string library)
        {
            if (!_settling) RefreshLibrary(library);
        }
        internal string EmptyStudyLocKey(BL_BeaverKnowledge beaver) =>
            _libraries.TryGetValue(beaver, out var id) && _studyLibraries.TryGetValue(id, out var b)
                ? StudyGood.EmptyLocKey(b.StudyGoodId) : "BL.Study.NoBooks";
        internal bool NoStudyBooks(BL_BeaverKnowledge beaver) => ShadowSettings.StudyGivesExpertise
            && _libraries.TryGetValue(beaver, out var library) && library.Length != 0 && !HasBooks(library);
        internal void AddWorkplace(Workplace workplace) => _workplaces[Id(workplace)] = workplace;
        internal void RemoveWorkplace(Workplace workplace)
        {
            _workplaces.Remove(Id(workplace)); _blocked.Remove(workplace);
        }
        internal void WorkplaceBlockedChanged(Workplace workplace, bool blocked)
        {
            if (Unloading || !LibraryModStarter.MainThread) return;
            if (_blocked.TryGetValue(workplace, out var previous) && previous == blocked) return;
            _blocked[workplace] = blocked;
            int synced = 0;
            foreach (var worker in workplace.AssignedWorkers)
            { Sync(worker.GetComponent<BL_BeaverKnowledge>(), workplace, true); ++synced; }
            if (ShadowSettings.DebugLog && DebugNote("workplace blocked", Id(workplace), Id(workplace) + ":" + blocked, cap: int.MaxValue))
                UnityEngine.Debug.Log($"[BeaverLibrary] workplace blocked={blocked}: id={Id(workplace)} template={workplace.GetComponent<TemplateSpec>()?.TemplateName} paused={workplace.GetComponent<PausableBuilding>()?.Paused == true} lackOfResources={LackOfResources(workplace)?.IsActive == true} noRecipe={NoRecipe(workplace)?.IsActive == true} nothingInRange={NothingToDo(workplace)?.IsActive == true} workersResynced={synced}");
        }
        internal void RestoreLibrary(BL_BeaverKnowledge beaver)
        {
            _libraries.TryGetValue(beaver, out var previousLibrary);
            var enterable = beaver.GetComponent<Enterer>()?.CurrentBuilding;
            _libraries[beaver] = IsLibrary(enterable) ? Id(enterable) : "";
            Sync(beaver);
            if (!string.IsNullOrEmpty(previousLibrary) && previousLibrary != _libraries[beaver]) RefreshLibrary(previousLibrary);
            if (_libraries[beaver].Length != 0) RefreshLibrary(_libraries[beaver]);
        }
        internal void LibraryChanged(BL_BeaverKnowledge beaver, string library, bool inside)
        {
            if (beaver == null || !beaver.Valid) return;
            Register(beaver);
            _libraries.TryGetValue(beaver, out var previousLibrary);
            _libraries[beaver] = inside ? library : "";
            if (!string.IsNullOrEmpty(previousLibrary) && previousLibrary != library)
            {
                _roster.Remove(beaver); RefreshLibrary(previousLibrary);
            }
            Sync(beaver); RefreshLibrary(library);
        }
        private void RefreshLibrary(string library)
        {
            foreach (var b in _roster.Visitors(library)) Sync(b);
        }
        internal void Sync(BL_BeaverKnowledge beaver, Workplace workplace = null, bool forced = false)
        {
            if (!LibraryModStarter.MainThread || Unloading || beaver == null || !beaver.Valid || !_beavers.Contains(beaver)) return;
            SchoolRuntime.ConfigureNeed(beaver);
            var worker = beaver.GetComponent<Worker>();
            if (!forced) workplace = worker?.Employed == true ? worker.Workplace : null;
            bool employed = workplace != null;
            string job = employed ? workplace.GetComponent<TemplateSpec>()?.TemplateName : beaver.Data.LastJob;
            if (string.IsNullOrEmpty(job)) job = "General";
            string library = _libraries.TryGetValue(beaver, out var l) ? l : "";
            bool rosterChanged = UpdateRoster(beaver, library);
            bool mentor = library.Length != 0 && _roster.HasMentor(beaver, library, job);
            string previousJob = beaver.Data.Current.Job;
            beaver.Data.Change(Now, new Activity { Job = job, Employed = employed, Workplace = Id(workplace),
                Working = employed && beaver.Needs?.AnyNeedIsInCriticalState() != true,
                Blocked = employed && _blocked.TryGetValue(workplace, out var blocked) && blocked,
                Library = library, Mentor = mentor,
                Shift = _hours.AreWorkingHours, Child = beaver.GetComponent<Child>() != null, Tracking = ShadowSettings.Tracking,
                StudyEnabled = ShadowSettings.StudyGivesExpertise, BooksAvailable = HasBooks(library) }, ShadowSettings.Schools, ChildhoodDays);
            if (previousJob != beaver.Data.Current.Job) beaver.RemoveSpeed();
            beaver.RefreshGoal(ShiftStart, ShiftHours, false);
            Observe("refresh stats", () => beaver.RefreshStats());
            rosterChanged |= UpdateRoster(beaver, library);
            if ((previousJob != beaver.Data.Current.Job || rosterChanged) && library.Length != 0) RefreshLibrary(library);
        }
        private bool UpdateRoster(BL_BeaverKnowledge beaver, string library) => _roster.Update(beaver, library,
            beaver.Data.Current.Job, XpMath.Level(beaver.Data.Find(beaver.Data.Current.Job)?.Xp ?? 0));
        internal static void Observe(string hook, Action action)
        {
            try { if (LibraryModStarter.MainThread) action(); }
            catch (Exception e) { ShadowLog.Once(hook, e); }
        }
        private void SettingsChanged()
        {
            // The old interval retains its tracking flag, so toggling off never discards already earned time.
            Observe("goal settings", () => { foreach (var beaver in _beavers) Sync(beaver); SchoolRuntime.RefreshAll(); });
        }
        [OnEvent] public void OnWorkingHoursTransitioned(WorkingHoursTransitionedEvent args) =>
            Observe("working hours transitioned", () => SettleAll(false));
        // Working hours start at hour 0 (DayNightCycle.BoundsInHours), so a 24 h or 0 h shift never posts
        // WorkingHoursTransitionedEvent (WorkingHoursManager.Tick); settle once a day at dawn instead.
        [OnEvent] public void OnDaytimeStart(DaytimeStartEvent args)
        {
            if (NoShiftTransitions(_hours.WorkedPartOfDay)) Observe("daytime start", () => SettleAll(true));
        }
        internal static bool NoShiftTransitions(float workedPartOfDay) => workedPartOfDay >= .999f || workedPartOfDay <= 0f;
        private void RefreshSnapshot(double now)
        {
            _stats.BeginRefresh();
            foreach (var b in _beavers)
                if (b.Valid && b.GetComponent<Character>()?.Alive == true)
                {
                    var worker = b.GetComponent<Worker>();
                    string currentJob = worker?.Employed == true ? worker.Workplace?.GetComponent<TemplateSpec>()?.TemplateName : null;
                    _stats.AddBeaver(Id(b), b.GetComponent<Character>().FirstName, b.Data, currentJob);
                }
            _stats.EndRefresh(now);
        }
        // dawn: the one daily checkpoint is both the shift end (kits, free hours) and the next shift start.
        private void SettleAll(bool dawn)
        {
            int settled = 0, failed = 0, jobs = 0;
            double now = Now, studyXp = 0;
            int booksUsed = 0;
            double Credit(string library, double requested)
            {
                if (!_studyLibraries.TryGetValue(library, out var building)) return 0;
                double earned = building.Credit(requested, out int used);
                studyXp += earned; booksUsed += used; return earned;
            }
            var blocked = new Dictionary<string, bool>();
            bool LegacyIdle(string id)
            {
                if (!blocked.TryGetValue(id, out var idle))
                    blocked[id] = idle = _workplaces.TryGetValue(id, out var workplace) && IsIdle(workplace);
                return idle;
            }
            var totals = new SettleTotals();
            if (ShadowSettings.DebugLog) DebugRoll();
            _settling = true;
            try
            {
                foreach (var beaver in _beavers)
                {
                    try
                    {
                        var child = dawn || !_hours.AreWorkingHours ? beaver.GetComponent<Child>() : null;
                        if (child != null) SchoolRuntime.SettleKit(beaver, now);
                        var worker = beaver.GetComponent<Worker>();
                        var school = worker?.Workplace?.GetComponent<BL_WingAttachment>();
                        var character = beaver.GetComponent<Character>();
                        string logJob = null; double logBefore = 0, logWork = 0, logBlocked = 0, logOwnIdle = 0, logStudy = 0;
                        if (ShadowSettings.DebugLog)
                        {
                            logJob = beaver.Data.Current.Job; logBefore = beaver.Data.Find(logJob)?.Xp ?? 0;
                            var open = beaver.Data.Current;
                            foreach (var span in beaver.Data.Periods)
                            {
                                if (span.Job != logJob || !span.Tracking) continue;
                                double h = span.End - span.Start;
                                if (span.Library.Length != 0) logStudy += h;
                                else if (span.Employed && span.Blocked) logBlocked += h;
                                else if (span.Employed && span.Working && span.Shift) logWork += h;
                                else if (span.Shift) logOwnIdle += h;
                            }
                            // The open span is closed inside Settle; count it the same way.
                            double openHours = now - open.Start;
                            if (open.Job == logJob && open.Tracking && openHours > 0)
                            {
                                if (open.Library.Length != 0) logStudy += openHours;
                                else if (open.Employed && open.Blocked) logBlocked += openHours;
                                else if (open.Employed && open.Working && open.Shift) logWork += openHours;
                                else if (open.Shift) logOwnIdle += openHours;
                            }
                        }
                        beaver.Data.Settle(now, character.Age, _hours.WorkedPartOfDay * 24,
                            LegacyIdle,
                            ShadowSettings.StudyGivesExpertise ? Credit : (Func<string, double, double>)null,
                            ShadowSettings.Schools && school?.IsSchool == true && school.Has("TeachersLounge") ? 1.25 : 1,
                            ShadowSettings.StatsGiveBonuses);
                        if ((dawn || !_hours.AreWorkingHours) && character.Alive)
                            _stats.Record(Day, freeHours: beaver.SettleFreeHours(now));
                        double logAfter = logJob != null ? beaver.Data.Find(logJob)?.Xp ?? 0 : 0;
                        if (logJob != null) totals.Add(logBefore, logAfter, logWork, logBlocked, logOwnIdle, logStudy);
                        if (logJob != null && DebugDay.SettleDetail(ReferenceEquals(beaver, Watched)))
                            UnityEngine.Debug.Log($"[BeaverLibrary] settle beaver={Id(beaver)} job={logJob} xp={logBefore:F2}->{logAfter:F2} workH={logWork:F2} blockedH={logBlocked:F2} ownIdleH={logOwnIdle:F2} studyH={logStudy:F2} int={beaver.Data.Stats?.Intelligence ?? 0} statBonuses={ShadowSettings.StatsGiveBonuses}");
                        ++settled; jobs += beaver.Data.Jobs.Count;
                    }
                    catch (Exception e) { ++failed; ShadowLog.Once("settlement", e); }
                }
            }
            finally { _settling = false; }
            // Preserve the preceding interval's shift flag until after the batch is settled.
            // Every mentor lookup must see the complete batch of updated XP, independent of iteration order.
            foreach (var beaver in _beavers)
                UpdateRoster(beaver, _libraries.TryGetValue(beaver, out var library) ? library : "");
            foreach (var beaver in _beavers)
            {
                Sync(beaver);
                if (_hours.AreWorkingHours) beaver.RefreshGoal(ShiftStart, ShiftHours, true);
            }
            SchoolRuntime.RefreshAll();
            _stats.Record(Day, studyXp, booksUsed);
            RefreshSnapshot(now);
            if (ShadowSettings.DebugLog)
                UnityEngine.Debug.Log($"[BeaverLibrary] shadow settlement {(dawn ? "dawn" : _hours.AreWorkingHours ? "shift-start" : "shift-end")}: beavers={settled}, jobs={jobs}, failed={failed}, tracking={ShadowSettings.Tracking}, studyXP={studyXp:F3}, booksUsed={booksUsed}, {totals.Text()}");
        }
        private static readonly FieldInfo LackToggle = AccessTools.Field(typeof(LackOfResourcesStatus), "_lackOfResourcesStatusToggle");
        private static readonly FieldInfo RecipeToggle = AccessTools.Field(typeof(NoRecipeStatus), "_noRecipeStatusToggle");
        private static readonly FieldInfo NothingToggle = AccessTools.Field(typeof(NothingToDoInRangeStatus), "_nothingToDoInRangeStatus");
        internal static StatusToggle LackOfResources(Workplace workplace) => Toggle(workplace.GetComponent<LackOfResourcesStatus>(), LackToggle);
        internal static StatusToggle NoRecipe(Workplace workplace) => Toggle(workplace.GetComponent<NoRecipeStatus>(), RecipeToggle);
        internal static StatusToggle NothingToDo(Workplace workplace) => Toggle(workplace.GetComponent<NothingToDoInRangeStatus>(), NothingToggle);
        internal static bool IsIdle(Workplace workplace)
        {
            if (workplace == null) return false;
            if (workplace.GetComponent<PausableBuilding>()?.Paused == true) return true;
            return LackOfResources(workplace)?.IsActive == true
                || NoRecipe(workplace)?.IsActive == true || NothingToDo(workplace)?.IsActive == true;
        }
        private static StatusToggle Toggle(object component, FieldInfo field) => component == null ? null : field?.GetValue(component) as StatusToggle;
    }
    public sealed class BL_WorkplaceActivity : BaseComponent, IInitializableEntity, IPostLoadableEntity, IDeletableEntity
    {
        private KnowledgeService _service; private Workplace _workplace;
        private PausableBuilding _pausable;
        private StatusToggle _lack, _recipe, _nothing;
        [Bindito.Core.Inject] public void InjectDependencies(KnowledgeService service) => _service = service;
        public void InitializeEntity() => Subscribe();
        public void PostLoadEntity() => Subscribe();
        private void Subscribe()
        {
            if (_workplace != null) return;
            _workplace = GetComponent<Workplace>(); _service.AddWorkplace(_workplace);
            _workplace.WorkerAssigned += Assigned; _workplace.WorkerUnassigned += Unassigned;
            _pausable = GetComponent<PausableBuilding>();
            _lack = KnowledgeService.LackOfResources(_workplace);
            _recipe = KnowledgeService.NoRecipe(_workplace);
            _nothing = KnowledgeService.NothingToDo(_workplace);
            if (_pausable != null) _pausable.PausedChanged += BlockedChanged;
            if (_lack != null) _lack.StatusToggled += BlockedChanged;
            if (_recipe != null) _recipe.StatusToggled += BlockedChanged;
            if (_nothing != null) _nothing.StatusToggled += BlockedChanged;
            BlockedChanged(this, EventArgs.Empty);
        }
        private void BlockedChanged(object sender, EventArgs args) => KnowledgeService.Observe("workplace blocked changed", () =>
            _service.WorkplaceBlockedChanged(_workplace, _pausable?.Paused == true || _lack?.IsActive == true
                || _recipe?.IsActive == true || _nothing?.IsActive == true));
        private void Assigned(object sender, WorkerChangedEventArgs args) => KnowledgeService.Observe("worker assigned", () =>
        {
            _service.Sync(args.Worker.GetComponent<BL_BeaverKnowledge>(), _workplace, true);
            var school = _workplace.GetComponent<BL_WingAttachment>(); if (school?.IsSchool == true || school?.IsLate == true) SchoolRuntime.Refresh(school);
        });
        private void Unassigned(object sender, WorkerChangedEventArgs args) => KnowledgeService.Observe("worker unassigned", () =>
        {
            _service.Sync(args.Worker.GetComponent<BL_BeaverKnowledge>(), null, true);
            var school = _workplace.GetComponent<BL_WingAttachment>(); if (school?.IsSchool == true || school?.IsLate == true) SchoolRuntime.Refresh(school);
        });
        public void DeleteEntity()
        {
            if (_workplace == null) return;
            if (_pausable != null) _pausable.PausedChanged -= BlockedChanged;
            if (_lack != null) _lack.StatusToggled -= BlockedChanged;
            if (_recipe != null) _recipe.StatusToggled -= BlockedChanged;
            if (_nothing != null) _nothing.StatusToggled -= BlockedChanged;
            _workplace.WorkerAssigned -= Assigned; _workplace.WorkerUnassigned -= Unassigned; _service.RemoveWorkplace(_workplace);
        }
    }
    public sealed class BL_LibraryActivity : BaseComponent, IInitializableEntity, IPostInitializableEntity,
        IPostLoadableEntity, IDeletableEntity, IPersistentEntity
    {
        private static readonly ComponentKey Key = new ComponentKey("BL_LibraryStudy");
        private static readonly PropertyKey<string> DebtKey = new PropertyKey<string>("BookDebtV1");
        private KnowledgeService _service;
        private Enterable _enterable;
        private Inventory _inventory;
        private StudyBooks _books = new StudyBooks();
        private string _unreadableDebt;
        internal string StudyGoodId { get; private set; }
        private Inventory Stock => GetComponent<GoodConsumingBuilding>()?.Inventory;
        internal bool HasBooks => LibraryModStarter.MainThread && _unreadableDebt == null
            && (Stock?.UnreservedAmountInStock(StudyGoodId) ?? 0) > 0;
        [Bindito.Core.Inject] public void InjectDependencies(KnowledgeService service) => _service = service;
        public void InitializeEntity() => KnowledgeService.Observe("library initialize", Subscribe);
        public void PostInitializeEntity() => KnowledgeService.Observe("library post initialize", Subscribe);
        public void PostLoadEntity() => KnowledgeService.Observe("library post load", Subscribe);
        private void Subscribe()
        {
            if (!KnowledgeService.IsLibrary(GetComponent<Enterable>())) return;
            StudyGoodId = StudyGood.ForTemplate(GetComponent<TemplateSpec>()?.TemplateName);
            _service.AddLibrary(this);
            var consumer = GetComponent<GoodConsumingBuilding>();
            if (consumer != null) SchoolRegistry.AddLibraryConsumer(consumer, StudyGoodId);
            if (_enterable == null)
            {
                _enterable = GetComponent<Enterable>();
                _enterable.EntererAdded += Added; _enterable.EntererRemoved += Removed;
                foreach (var visitor in _enterable.EnterersInside)
                    _service.LibraryChanged(visitor.GetComponent<BL_BeaverKnowledge>(), KnowledgeService.Id(this), true);
            }
            if (_inventory == null && Stock != null)
            {
                _inventory = Stock; _inventory.InventoryStockChanged += InventoryChanged;
                _service.BooksChanged(KnowledgeService.Id(this));
            }
        }
        private void InventoryChanged(object sender, InventoryStockChangedEventArgs args) => KnowledgeService.Observe("library stock changed",
            () => _service.BooksChanged(KnowledgeService.Id(this)));
        internal double Credit(double requested, out int used)
        {
            used = 0;
            if (!LibraryModStarter.MainThread || !ShadowSettings.StudyGivesExpertise || !HasBooks) return 0;
            int removed = 0;
            double earned = _books.Credit(requested, Stock.UnreservedAmountInStock(StudyGoodId), amount =>
            {
                Stock.TakeConsumed(new GoodAmount(StudyGoodId, amount)); removed += amount;
            });
            used = removed; return earned;
        }
        private void Added(object sender, EntererAddedEventArgs args) => KnowledgeService.Observe("library enter", () => _service.LibraryChanged(args.Enterer.GetComponent<BL_BeaverKnowledge>(), KnowledgeService.Id(this), true));
        private void Removed(object sender, EntererRemovedEventArgs args) => KnowledgeService.Observe("library exit", () => _service.LibraryChanged(args.Enterer.GetComponent<BL_BeaverKnowledge>(), KnowledgeService.Id(this), false));
        public void Save(IEntitySaver saver)
        {
            if (KnowledgeService.IsLibrary(GetComponent<Enterable>()))
                saver.GetComponent(Key).Set(DebtKey, _unreadableDebt ?? _books.Encode());
        }
        public void Load(IEntityLoader loader)
        {
            if (!loader.TryGetComponent(Key, out var data) || !data.Has(DebtKey)) return;
            string encoded = data.Get(DebtKey);
            try { _books = StudyBooks.Decode(encoded); }
            catch (Exception e) { _unreadableDebt = encoded ?? ""; ShadowLog.Once("library debt load", e); }
        }
        public void DeleteEntity()
        {
            if (_inventory != null) _inventory.InventoryStockChanged -= InventoryChanged;
            var consumer = GetComponent<GoodConsumingBuilding>();
            if (consumer != null) SchoolRegistry.RemoveLibraryConsumer(consumer);
            _service.RemoveLibrary(this);
            if (_enterable == null) return;
            foreach (var visitor in _enterable.EnterersInside) _service.LibraryChanged(visitor.GetComponent<BL_BeaverKnowledge>(), KnowledgeService.Id(this), false);
            _enterable.EntererAdded -= Added; _enterable.EntererRemoved -= Removed;
        }
    }
}
