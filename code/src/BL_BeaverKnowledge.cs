using System;
using Bindito.Core;
using Timberborn.BaseComponentSystem;
using Timberborn.EnterableSystem;
using Timberborn.EntitySystem;
using Timberborn.Persistence;
using Timberborn.WorldPersistence;
using Timberborn.BonusSystem;
using Timberborn.WorkSystem;
using Timberborn.NeedSystem;
namespace BeaverLibrary
{
    public sealed class BL_BeaverKnowledge : BaseComponent, IAwakableComponent, IInitializableEntity,
        IPostLoadableEntity, IDeletableEntity, IPersistentEntity
    {
        private static readonly ComponentKey Key = new ComponentKey("BL_BeaverKnowledge");
        private static readonly PropertyKey<string> DataKey = new PropertyKey<string>("DataV1");
        private static readonly PropertyKey<string> GoalKey = new PropertyKey<string>("ShiftGoalV1");
        internal ShiftGoal Goal = new ShiftGoal();
        private static readonly System.Reflection.FieldInfo IgnoreHoursField = HarmonyLib.AccessTools.Field(typeof(WorkerWorkingHours), "_ignoreWorkingHours");
        private int _speedLevel;
        private bool _speedEmployed, _injuryEmployed, _ignoreRead;
        internal bool Founder;
        private readonly AppliedStatBonuses _stats = new AppliedStatBonuses();
        private bool _capacityRead;
        internal int BaseLiftingCapacity { get; private set; }
        internal void RefreshStats(bool remove = false)
        {
            if (!LibraryModStarter.MainThread || Service == null || Service.Unloading) return;
            var bonus = GetComponent<BonusManager>();
            if (bonus == null) return;
            if (!remove && ShadowSettings.StatsGiveBonuses && !_capacityRead)
            { BaseLiftingCapacity = StatEffectsRuntime.BaseCapacity(this); _capacityRead = true; }
            _stats.Set(Data.Stats, !remove && Valid && ShadowSettings.StatsGiveBonuses, BaseLiftingCapacity,
                (id, delta) => Kit.SetBonus(this, Kit.StatKey + id, id, delta), (id, _) => Kit.SetBonus(this, Kit.StatKey + id, id, 0));
        }
        private string _unreadableGoal;
        internal bool IgnoresHours;
        internal BL_FullShift FullShift;
        internal bool MotorDriven;
        internal bool ClockOffDue => Valid && _unreadableGoal == null && Data.Current.Employed
            && Goal.Job == Data.Current.Job && Goal.Due(Service.Now, ShadowSettings.ExpertsClockOffEarly, EngineeringLinkLogic.FullShift(FullShift?.IsFullShift == true, MotorDriven), IgnoresHours);
        internal double SettleFreeHours(double shiftEnd) => Goal.SettleFreeHours(shiftEnd,
            ShadowSettings.ExpertsClockOffEarly && Valid && _unreadableGoal == null,
            EngineeringLinkLogic.FullShift(FullShift?.IsFullShift == true, MotorDriven), IgnoresHours,
            Data.Current.Employed ? Data.Current.Job : "");
        internal void RefreshGoal(double start, double hours, bool newShift)
        {
            if (!LibraryModStarter.MainThread || Service == null || Service.Unloading) return;
            var worker = GetComponent<Worker>();
            if (!_ignoreRead && worker != null)
            {
                var hoursComponent = GetComponent<WorkerWorkingHours>();
                if (hoursComponent != null && IgnoreHoursField != null) IgnoresHours = (bool)IgnoreHoursField.GetValue(hoursComponent);
                _ignoreRead = true;
            }
            bool employed = Data.Current.Employed && worker != null && !IgnoresHours && Valid && _unreadableGoal == null;
            FullShift = employed ? worker.Workplace?.GetComponent<BL_FullShift>() : null;
            MotorDriven = employed && EngineeringLink.Drives(worker.Workplace);
            int level = XpMath.Level(Data.Find(Data.Current.Job)?.Xp ?? 0);
            if (employed && ShadowSettings.ExpertsClockOffEarly && (newShift || Goal.Job != Data.Current.Job || Goal.Start != start))
                Goal.Plan(Data.Current.Job, start, hours, level);
            _speedLevel = level;
            _speedEmployed = employed;
            _injuryEmployed = Data.Current.Employed && worker != null && Valid;
            ApplyWork();
        }
        // Kit keys replace their last value; nothing is saved, so every Sync and Life.Appeared sets them again.
        private void ApplyWork()
        {
            bool clockOff = _speedEmployed && ShadowSettings.ExpertsClockOffEarly;
            Kit.ScaleBonus(this, Kit.LevelKey, "WorkingSpeed", clockOff ? (float)WorkGoals.Speed(_speedLevel) : 1);
            Kit.SetShare(this, Kit.ClockOffKey, clockOff && !EngineeringLinkLogic.FullShift(FullShift?.IsFullShift == true, MotorDriven)
                ? (float)WorkGoals.Hours(1, _speedLevel) : 1);
            Kit.ScaleInjuries(this, Kit.InjuryKey, _injuryEmployed && ShadowSettings.InjuryScaling
                ? StatEffects.InjuryFactor(_speedLevel, Data.Stats?.Strength ?? 0) : 1);
        }
        // Bonuses.Scale makes the WorkingSpeed total f times larger, so our share of it is (f-1)/f = 1 - Hours(1, level).
        internal float ExpertiseShare() => _speedEmployed && ShadowSettings.ExpertsClockOffEarly && Valid
            ? (float)(1 - WorkGoals.Hours(1, _speedLevel)) : 0;
        internal void RemoveSpeed()
        {
            if (!LibraryModStarter.MainThread || Service == null || Service.Unloading) return;
            _speedEmployed = _injuryEmployed = false;
            MotorDriven = false;
            ApplyWork();
        }
        internal KnowledgeService Service;
        private Enterer _enterer;
        internal NeedManager Needs { get; private set; }
        private string _unreadableData;
        public KnowledgeData Data { get; internal set; } = new KnowledgeData();
        internal bool Valid => _unreadableData == null;
        [Inject] public void InjectDependencies(KnowledgeService service) => Service = service;
        public void Awake()
        {
            _enterer = GetComponent<Enterer>();
            if (_enterer != null) _enterer.EntererInitialized += OnEntererInitialized;
            Needs = GetComponent<NeedManager>();
            if (Needs != null) Needs.NeedChangedCriticalState += OnNeedChangedCriticalState;
        }
        private void OnNeedChangedCriticalState(object sender, NeedChangedCriticalStateEventArgs args) =>
            KnowledgeService.Observe("beaver critical need changed", () =>
            {
                Service.Sync(this);
                var id = KnowledgeService.Id(this);
                if (ShadowSettings.DebugLog && Service.DebugNote("critical need", id, id + ":" + args.NeedSpec?.Id + ":" + args.IsInCriticalState, ReferenceEquals(this, KnowledgeService.Watched)))
                    UnityEngine.Debug.Log($"[BeaverLibrary] critical need: beaver={id} need={args.NeedSpec?.Id} critical={args.IsInCriticalState} employed={Data.Current.Employed} working={Data.Current.Working} job={Data.Current.Job}");
            });
        private void OnEntererInitialized(object sender, EventArgs args) => KnowledgeService.Observe("restore library visitor", () => { Service.Register(this); Service.RestoreLibrary(this); });
        public void InitializeEntity() => Service.Register(this);
        public void PostLoadEntity() { Service.Register(this); Service.RestoreLibrary(this); }
        public void DeleteEntity()
        {
            KnowledgeService.Observe("beaver stat delete", () => RefreshStats(true));
            KnowledgeService.Observe("beaver goal delete", RemoveSpeed);
            if (_enterer != null) _enterer.EntererInitialized -= OnEntererInitialized;
            if (Needs != null) Needs.NeedChangedCriticalState -= OnNeedChangedCriticalState;
            Service.Forget(this);
        }
        public void Save(IEntitySaver saver)
        {
            var data = saver.GetComponent(Key); data.Set(DataKey, _unreadableData ?? Data.Encode());
            data.Set(GoalKey, _unreadableGoal ?? Goal.Encode());
        }
        public void Load(IEntityLoader loader)
        {
            if (!loader.TryGetComponent(Key, out var data) || !data.Has(DataKey)) return;
            if (data.Has(GoalKey))
            {
                var goal = data.Get(GoalKey);
                try { Goal = ShiftGoal.Decode(goal); }
                catch (Exception e) { _unreadableGoal = goal ?? ""; ShadowLog.Once("goal load", e); }
            }
            var encoded = data.Get(DataKey);
            try { Data = KnowledgeData.Decode(encoded); KnowledgeService.LogFormatOnce(Data.LoadedVersion); }
            catch (Exception e)
            {
                // Preserve an unreadable or newer save verbatim instead of overwriting it with rerolled stats.
                _unreadableData = encoded ?? string.Empty; ShadowLog.Once("load", e);
            }
        }
    }
}
