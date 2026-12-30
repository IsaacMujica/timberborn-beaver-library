using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Timberborn.BaseComponentSystem;
using Timberborn.Beavers;
using Timberborn.BlockSystem;
using Timberborn.Buildings;
using Timberborn.EnterableSystem;
using Timberborn.EntitySystem;
using Timberborn.GoodConsumingBuildingSystem;
using Timberborn.Goods;
using Timberborn.InventorySystem;
using Timberborn.NeedSystem;
using Timberborn.Persistence;
using Timberborn.TemplateSystem;
using Timberborn.WorkSystem;
using Timberborn.WorldPersistence;
namespace BeaverLibrary
{
    public sealed class BL_TeacherBehavior : WaitInsideIdlyWorkplaceBehavior
    {
        private int _registryVersion = -1;
        private bool? _school;
        public override Timberborn.BehaviorSystem.Decision Decide(Timberborn.BehaviorSystem.BehaviorAgent agent)
        {
            if (_registryVersion != SchoolRegistry.Version)
            {
                _school = null;
                _registryVersion = SchoolRegistry.Version;
            }
            if (_school == false) return Timberborn.BehaviorSystem.Decision.ReleaseNow();
            try
            {
                if (!LibraryModStarter.MainThread) return Timberborn.BehaviorSystem.Decision.ReleaseNow();
                if (!_school.HasValue)
                    _school = SchoolRegistry.TeacherBehaviors.TryGetValue(this, out var b) && (b.IsSchool || b.IsLate);
                if (_school == true) return base.Decide(agent);
            }
            catch (Exception e) { ShadowLog.Once("teacher behavior", e); }
            return Timberborn.BehaviorSystem.Decision.ReleaseNow();
        }
    }
    public sealed class BL_WingAttachment : BaseComponent, IInitializableEntity, IPostLoadableEntity, IPostInitializableEntity, IDeletableEntity, IPersistentEntity
    {
        private static readonly ComponentKey Key = new ComponentKey("BL_SchoolBooks");
        private static readonly PropertyKey<string> DebtKey = new PropertyKey<string>("Debt");
        private static readonly PropertyKey<int> OrderKey = new PropertyKey<int>("BuildOrder");
        internal int BuildOrder;
        private string _kind;
        internal string Kind => _kind ?? (_kind = (GetComponent<TemplateSpec>()?.TemplateName ?? "").Split('.')[0]);
        private BL_SchoolSpec _partnerSpec;
        private bool _partnerSpecResolved, _partnerResolved, _partnerValid;
        internal BL_SchoolSpec PartnerSpec
        {
            get
            {
                if (!_partnerSpecResolved) { _partnerSpec = GetComponent<BL_SchoolSpec>(); _partnerSpecResolved = true; }
                return _partnerSpec;
            }
        }
        internal bool External => PartnerSpec != null && _partnerValid;
        private object _teacherSource;
        private TeacherSourceReader _teacherReader;
        private bool _teachersSubscribed;
        internal int TeachersPresent { get; set; }
        internal void RefreshTeachers() => TeachersPresent = _teacherReader?.Read(_teacherSource) ?? 0;
        internal bool IsSchool => HallRules.IsSchool(Kind) || External;
        internal bool IsLate => HallRules.IsLateSchool(Kind);
        internal bool NoWings => External || IsLate || Kind == "BL_Schoolhouse";
        internal bool Relevant => IsSchool || IsLate || Kind.StartsWith("BL_Wing", StringComparison.Ordinal);
        internal string Owner = "";
        internal int Floor;
        internal readonly List<BL_WingAttachment> Wings = new List<BL_WingAttachment>();
        internal int GroundWings => Wings.Count(w => w.Floor == 0);
        internal int UpperWings => Wings.Count - GroundWings;
        internal bool Has(string wing)
        {
            if (HallRules.HasBuiltIn(Kind, wing)) return true;
            foreach (var w in Wings)
                if (w.Kind.Length == 7 + wing.Length && string.CompareOrdinal(w.Kind, 7, wing, 0, wing.Length) == 0) return true;
            return false;
        }
        internal int Classrooms
        {
            get { int count = HallRules.BuiltInClassrooms(Kind); foreach (var w in Wings) if (w.Kind == "BL_WingClassroom") ++count; return count; }
        }
        internal int Teachers => SchoolMath.Teachers(HallRules.AcademySized(Kind), Classrooms);
        internal int Kits => SchoolMath.Kits(HallRules.AcademySized(Kind), Classrooms);
        // Halls are powered: no power, no study (null for unpowered Folktails schools).
        private Timberborn.MechanicalSystem.MechanicalBuilding _mechanical;
        private bool _mechanicalResolved;
        internal bool Powered
        {
            get
            {
                if (!_mechanicalResolved)
                {
                    _mechanical = GetComponent<Timberborn.MechanicalSystem.MechanicalBuilding>();
                    _mechanicalResolved = true;
                }
                return _mechanical?.ActiveAndPowered ?? true;
            }
        }
        private bool _lastPowered = true;
        internal void WatchPower()
        {
            bool now = Powered;
            if (now == _lastPowered) return;
            _lastPowered = now; SchoolRuntime.Refresh(this);
        }
        private Enterable _enterable;
        internal Enterable SchoolEnterable => _enterable;
        internal readonly SchoolKidCount KidCount = new SchoolKidCount();
        // Adults inside a late school, with the time their unsettled hours start. LateActive = that time is taught.
        // shortcut: not saved, so a save drops the hours since the last refresh; save the start times if players notice.
        internal readonly Dictionary<Enterer, double> LatePupils = new Dictionary<Enterer, double>();
        internal bool LateActive;
        internal bool LateSettling;
        private Inventory _inventory;
        private PausableBuilding _pausable;
        private StudyBooks _books = new StudyBooks();
        private string _unreadable;
        internal string StudyGoodId { get; private set; }
        internal Inventory Stock => GetComponent<GoodConsumingBuilding>()?.Inventory;
        internal bool Books => External || (_unreadable == null && (Stock?.UnreservedAmountInStock(StudyGoodId) ?? 0) > 0);
        public void InitializeEntity() => KnowledgeService.Observe("school initialize", Subscribe);
        public void PostInitializeEntity() => KnowledgeService.Observe("school post initialize", Subscribe);
        public void PostLoadEntity() => KnowledgeService.Observe("school post load", Subscribe);
        private void Subscribe()
        {
            if (GetComponent<BlockObject>().IsPreview) return;
            ResolvePartner();
            if (!Relevant) return;
            StudyGoodId = External ? null : StudyGood.ForTemplate(GetComponent<TemplateSpec>()?.TemplateName);
            SchoolRegistry.Add(this, External ? null : GetComponent<Workplace>(), GetComponent<Enterable>(), External ? null : GetComponent<GoodConsumingBuilding>(),
                GetComponent<Timberborn.Attractions.Attraction>(), GetComponent<Timberborn.Attractions.AttractionNeedBehavior>(),
                External ? null : GetComponent<BL_TeacherBehavior>());
            SchoolRuntime.Add(this);
            if ((IsSchool || IsLate) && _enterable == null)
            {
                _enterable = GetComponent<Enterable>();
                _enterable.EntererAdded += Added; _enterable.EntererRemoved += Removed;
                _pausable = GetComponent<PausableBuilding>();
                if (_pausable != null) _pausable.PausedChanged += Paused;
            }
            if (IsSchool) KidCount.Rebuild(_enterable.EnterersInside, e => e.GetComponent<Child>() != null);
            if ((IsSchool || IsLate) && !External && _inventory == null && Stock != null)
            { _inventory = Stock; _inventory.InventoryStockChanged += InventoryChanged; }
            if (!NoWings) SchoolRuntime.Rebuild();
            SchoolRuntime.Refresh(this);
        }
        private void ResolvePartner()
        {
            if (_partnerResolved) return;
            _partnerResolved = true;
            var spec = PartnerSpec;
            if (spec == null) return;
            try
            {
                if (!PartnerSchoolMath.ValidSpec(spec.KitSeats, spec.KitsPerTeacher, spec.MaxSchoolDays, spec.TeacherSource))
                    throw new InvalidOperationException("Invalid BL_SchoolSpec values.");
                // GetComponent*<BaseComponent/ComponentSpec/object> throws (TypeBlacklist.Verify); the game's way to list an
                // entity's components is BaseComponent.AllComponents [V BaseComponentSystem 1.1.2.9]. Once per building.
                _teacherSource = PartnerSchoolMath.FindByTypeName(AllComponents, spec.TeacherSource);
                if (_teacherSource == null) throw new InvalidOperationException("School teacher source missing: " + spec.TeacherSource);
                _teacherReader = TeacherSourceReader.For(_teacherSource.GetType());
                if (_teacherReader == null) throw new InvalidOperationException("School teacher source requires public int TeachersPresent: " + spec.TeacherSource);
                _partnerValid = true;
                _teachersSubscribed = _teacherReader.Subscribe(_teacherSource, TeachersChanged);
            }
            catch (Exception e)
            {
                _partnerValid = false;
                ShadowLog.Once("school spec " + (GetComponent<TemplateSpec>()?.TemplateName ?? Kind), e);
            }
        }
        private void TeachersChanged(object sender, EventArgs args) => KnowledgeService.Observe("school teachers", () => SchoolRuntime.Refresh(this));
        private void Added(object sender, EntererAddedEventArgs args) => KnowledgeService.Observe("school enter", () =>
        {
            if (IsLate) { SchoolRuntime.Refresh(this); return; }
            KidCount.Enter(args.Enterer.GetComponent<Child>() != null);
            SchoolRuntime.Refresh(this);
        });
        private void Removed(object sender, EntererRemovedEventArgs args) => KnowledgeService.Observe("school exit", () =>
        {
            if (IsLate) { SchoolRuntime.SettleLate(this); LatePupils.Remove(args.Enterer); SchoolRuntime.Refresh(this); return; }
            KidCount.Leave(args.Enterer.GetComponent<Child>() != null);
            args.Enterer.GetComponent<BL_BeaverKnowledge>()?.Data.School.Track(KnowledgeService.Instance.Now, ""); SchoolRuntime.Refresh(this);
        });
        private void InventoryChanged(object sender, InventoryStockChangedEventArgs args) => KnowledgeService.Observe("school books", () => SchoolRuntime.Refresh(this));
        private void Paused(object sender, EventArgs args) => KnowledgeService.Observe("school paused", () => SchoolRuntime.Refresh(this));
        internal bool Pay(double units)
        {
            if (External) return true;
            if (!ShadowSettings.Schools || !Books || (Stock.UnreservedAmountInStock(StudyGoodId) - _books.Debt) * StudyBooks.XpPerBook + 1e-9 < units) return false;
            return _books.Credit(units, Stock.UnreservedAmountInStock(StudyGoodId), n =>
            {
                Stock.TakeConsumed(new GoodAmount(StudyGoodId, n));
                KnowledgeService.Instance.Stats.Record(KnowledgeService.Instance.Day, school: n);
            }) + 1e-9 >= units;
        }
        public void Save(IEntitySaver saver)
        {
            if (!Relevant || External) return;
            saver.GetComponent(Key).Set(OrderKey, BuildOrder);
            if (IsSchool || IsLate) saver.GetComponent(Key).Set(DebtKey, _unreadable ?? _books.Encode());
        }
        public void Load(IEntityLoader loader)
        {
            if (!loader.TryGetComponent(Key, out var data)) return;
            if (data.Has(OrderKey)) BuildOrder = Math.Max(0, data.Get(OrderKey));
            if (!data.Has(DebtKey)) return;
            string encoded = data.Get(DebtKey);
            try { _books = StudyBooks.Decode(encoded); }
            catch (Exception e) { _unreadable = encoded ?? ""; ShadowLog.Once("school debt load", e); }
        }
        public void DeleteEntity() => KnowledgeService.Observe("school delete", () =>
        {
            if (_teachersSubscribed) { _teacherReader.Unsubscribe(_teacherSource, TeachersChanged); _teachersSubscribed = false; }
            SchoolRegistry.Remove(this);
            if (!Relevant) return;
            if (IsLate) { SchoolRuntime.SettleLate(this); LatePupils.Clear(); }
            if (_enterable != null)
            {
                if (IsSchool) foreach (var e in _enterable.EnterersInside) e.GetComponent<BL_BeaverKnowledge>()?.Data.School.Track(KnowledgeService.Instance.Now, "");
                _enterable.EntererAdded -= Added; _enterable.EntererRemoved -= Removed;
            }
            if (_inventory != null) _inventory.InventoryStockChanged -= InventoryChanged;
            if (_pausable != null) _pausable.PausedChanged -= Paused;
            SchoolRuntime.Remove(this);
        });
    }
    internal static class SchoolRuntime
    {
        private static readonly Dictionary<string, BL_WingAttachment> Buildings = new Dictionary<string, BL_WingAttachment>();
        private static List<SchoolPlot> _cachedPlots = new List<SchoolPlot>();
        private static Dictionary<string, (string Academy, int Floor)> _cachedResult = new Dictionary<string, (string Academy, int Floor)>();
        internal static void Clear() { Buildings.Clear(); _cachedPlots.Clear(); _cachedResult.Clear(); }
        internal static IEnumerable<BL_WingAttachment> All => Buildings.Values;
        internal static bool CanPlace(SchoolPlot candidate) => SchoolMath.CanPlace(_cachedPlots, _cachedResult, candidate);
        internal static SchoolPlot PlotOf(BlockObject block, string id, string kind, int order)
        {
            SchoolCell? facing = null;
            if (block.HasEntrance)
            {
                var direction = block.PositionedEntrance.DoorstepCoordinates - block.PositionedEntrance.Coordinates;
                facing = new SchoolCell(direction.x, direction.y);
            }
            return new SchoolPlot
            {
                Id = id, Kind = kind, Order = order, Finished = block.IsFinished, Facing = facing,
                Cells = block.PositionedBlocks.GetAllCoordinates().Select(c => new SchoolCell(c.x, c.y, c.z)).ToArray()
            };
        }
        internal static void Add(BL_WingAttachment b)
        {
            if (b.BuildOrder == 0) b.BuildOrder = Buildings.Values.Select(x => x.BuildOrder).DefaultIfEmpty(0).Max() + 1;
            Buildings[KnowledgeService.Id(b)] = b;
        }
        internal static void Remove(BL_WingAttachment b)
        { Buildings.Remove(KnowledgeService.Id(b)); if (!b.NoWings) Rebuild(); }
        internal static bool Pay(string id, double units) => Buildings.TryGetValue(id, out var b) && b.Pay(units);
        internal static void Rebuild()
        {
            var plots = new List<SchoolPlot>();
            foreach (var b in Buildings.Values)
            {
                b.Owner = ""; b.Floor = 0; b.Wings.Clear();
                if (b.External) continue;
                var block = b.GetComponent<BlockObject>();
                plots.Add(PlotOf(block, KnowledgeService.Id(b), b.Kind, b.BuildOrder));
            }
            _cachedPlots = plots;
            _cachedResult = SchoolMath.Attach(plots);
            foreach (var pair in _cachedResult)
            {
                var wing = Buildings[pair.Key];
                if (!wing.GetComponent<BlockObject>().IsFinished) continue;
                wing.Owner = pair.Value.Academy; wing.Floor = pair.Value.Floor;
                Buildings[pair.Value.Academy].Wings.Add(wing);
            }
            foreach (var b in Buildings.Values.Where(b => b.IsSchool && !b.External))
            {
                var workplace = b.GetComponent<Workplace>();
                // Respect a player's smaller staffing target; newly constructed Academies start with their base slots.
                while (workplace.DesiredWorkers > b.Teachers) workplace.DecreaseDesiredWorkers();
                Refresh(b);
            }
        }
        internal static void RefreshAll() { foreach (var b in Buildings.Values) Refresh(b); }
        internal static void Refresh(BL_WingAttachment b)
        {
            if (KnowledgeService.Instance == null) return;
            if (b.IsLate) { RefreshLate(b); return; }
            if (!b.IsSchool) return;
            var visitors = b.GetComponent<Enterable>().EnterersInside.ToArray();
            if (b.External)
            {
                b.RefreshTeachers();
                var spec = b.PartnerSpec;
                bool partnerActive = ShadowSettings.Schools && b.GetComponent<BlockObject>().IsFinished && b.TeachersPresent > 0;
                int partnerCapacity = PartnerSchoolMath.KitCapacity(spec.KitSeats, spec.KitsPerTeacher, b.TeachersPresent);
                int partnerIndex = 0;
                foreach (var v in visitors.OrderBy(KnowledgeService.Id))
                {
                    var kit = v.GetComponent<BL_BeaverKnowledge>();
                    if (kit == null || !kit.Valid || v.GetComponent<Child>() == null) continue;
                    kit.Data.School.Track(KnowledgeService.Instance.Now, partnerActive && partnerIndex++ < partnerCapacity ? KnowledgeService.Id(b) : "",
                        0, false, false, SchoolMath.ScaledDays(spec.MaxSchoolDays, KnowledgeService.Instance.ChildhoodDays));
                }
                return;
            }
            var workplace = b.GetComponent<Workplace>();
            var teachers = TeachersIn(visitors, workplace);
            bool active = ShadowSettings.Schools && b.Books && b.Powered && b.GetComponent<BlockObject>().IsFinished && !KnowledgeService.IsIdle(workplace)
                && teachers.Length > 0;
            int capacity = active ? SchoolMath.StudyingCapacity(b.Kits, teachers.Length) : 0;
            int level = teachers.Length == 0 ? 0 : teachers.Max(w => XpMath.Level(w.GetComponent<BL_BeaverKnowledge>()?.Data.Find(b.GetComponent<TemplateSpec>().TemplateName)?.Xp ?? 0));
            int index = 0;
            foreach (var v in visitors.OrderBy(KnowledgeService.Id))
            {
                var kit = v.GetComponent<BL_BeaverKnowledge>();
                if (kit == null || !kit.Valid || v.GetComponent<Child>() == null) continue;
                kit.Data.School.Track(KnowledgeService.Instance.Now, index++ < capacity ? KnowledgeService.Id(b) : "", level, b.Has("TradeWorkshop"), b.Has("ReadingRoom"));
            }
        }
        private static Worker[] TeachersIn(IEnumerable<Enterer> visitors, Workplace workplace) =>
            visitors.Select(v => v.GetComponent<Worker>()).Where(w => w != null && w.Employed && w.Workplace == workplace
                && w.GetComponent<Child>() == null && w.GetComponent<WorkerWorkingHours>()?.AreWorkingHours == true
                && w.GetComponent<BL_BeaverKnowledge>()?.ClockOffDue != true).ToArray();
        // Settle the past interval under its own state first, then read the new state.
        private static void RefreshLate(BL_WingAttachment b)
        {
            SettleLate(b);
            var visitors = b.SchoolEnterable.EnterersInside.ToArray();
            var workplace = b.GetComponent<Workplace>();
            // Adults study in free hours, when the teacher is off shift too: a hired teacher is enough (1 teacher rule).
            b.TeachersPresent = workplace?.NumberOfAssignedWorkers ?? 0;
            b.LateActive = b.TeachersPresent > 0 && ShadowSettings.Schools && b.Books && b.Powered
                && b.GetComponent<BlockObject>().IsFinished && !KnowledgeService.IsIdle(workplace);
            foreach (var v in visitors)
                if (!b.LatePupils.ContainsKey(v) && v.GetComponent<BL_BeaverKnowledge>()?.Valid == true && v.GetComponent<Child>() == null
                    && v.GetComponent<Worker>()?.Workplace != workplace) // the teacher takes no pupil seat
                    b.LatePupils[v] = KnowledgeService.Instance.Now;
        }
        internal static void SettleLate(BL_WingAttachment b)
        {
            // Taking a book raises a stock event that refreshes this building again: that refresh reads the new state, but must not settle.
            if (KnowledgeService.Instance == null || b.LateSettling) return;
            double now = KnowledgeService.Instance.Now;
            bool active = b.LateActive;
            b.LateSettling = true;
            try
            {
                foreach (var pupil in b.LatePupils.Keys.ToArray())
                {
                    double start = b.LatePupils[pupil];
                    b.LatePupils[pupil] = now;
                    if (active) LateSchool.AddHours(pupil.GetComponent<BL_BeaverKnowledge>().Data, now - start, ShadowSettings.StudyGivesExpertise, b.Pay);
                }
            }
            finally { b.LateSettling = false; }
        }
        internal static void ConfigureNeed(BL_BeaverKnowledge beaver)
        {
            var needs = beaver.GetComponent<NeedManager>();
            if (needs == null || !needs.HasNeed("BL_Schooling")) return;
            if (ShadowSettings.Schools && beaver.GetComponent<Child>() != null) needs.EnableNeed("BL_Schooling");
            else needs.DisableNeed("BL_Schooling");
        }
        internal static void SettleKit(BL_BeaverKnowledge kit, double now)
        {
            var service = KnowledgeService.Instance;
            kit.Data.SchoolDays = Math.Min(SchoolMath.ScaledDays(6, service.ChildhoodDays), kit.Data.SchoolDays +
                kit.Data.School.Settle(now, ShadowSettings.StudyDayHours, ShadowSettings.Schools, Pay,
                    day => service.Stats.Record(day, kits: 1), kit.Data.SchoolDays));
        }
        internal static void GrowUp(BL_BeaverKnowledge kit)
        {
            if (!ShadowSettings.Schools) return;
            SettleKit(kit, KnowledgeService.Instance.Now);
            kit.Data.School.Track(KnowledgeService.Instance.Now, "");
            kit.Data.CompleteSchooling(true, KnowledgeService.Instance.ChildhoodDays);
        }
    }
    [HarmonyPatch(typeof(BlockObject), nameof(BlockObject.MarkAsFinished))]
    internal static class SchoolFinishedPatch
    {
        static void Postfix(BlockObject __instance)
        {
            try
            {
                if (!LibraryModStarter.MainThread) return;
                var b = __instance.GetComponent<BL_WingAttachment>();
                if (b?.Relevant != true) return;
                if (b.NoWings) SchoolRuntime.Refresh(b); else SchoolRuntime.Rebuild();
            }
            catch (Exception e) { ShadowLog.Once("school finished", e); }
        }
    }
    [HarmonyPatch(typeof(Workplace), "get_MaxWorkers")]
    internal static class SchoolWorkersPatch
    {
        static void Postfix(Workplace __instance, ref int __result)
        {
            if (SchoolRegistry.Workplaces.Count == 0) return;
            try { if (LibraryModStarter.MainThread && SchoolRegistry.Workplaces.TryGetValue(__instance, out var b) && b.IsSchool) __result = b.Teachers; }
            catch (Exception e) { ShadowLog.Once("school worker slots", e); }
        }
    }
    [HarmonyPatch(typeof(Enterable), "get_Capacity")]
    internal static class SchoolCapacityPatch
    {
        static void Postfix(Enterable __instance, ref int __result)
        {
            if (SchoolRegistry.Enterables.Count == 0) return;
            try
            {
                if (LibraryModStarter.MainThread && SchoolRegistry.Enterables.TryGetValue(__instance, out var b))
                {
                    if (b.IsLate) __result = HallRules.LateSeats(b.Kind) + 1;
                    else if (b.IsSchool && !b.External) __result = b.Kits + b.Teachers;
                }
            }
            catch (Exception e) { ShadowLog.Once("school capacity", e); }
        }
    }
    // Schools register in InitializeEntity, which the game runs before PostInitializeEntity.
    [HarmonyPatch(typeof(GoodConsumingBuilding), nameof(GoodConsumingBuilding.PostInitializeEntity))]
    internal static class SchoolLoadConsumptionPatch
    {
        static bool Prefix(GoodConsumingBuilding __instance, List<float> ____suppliesLeft)
        {
            if (SchoolRegistry.Consumers.Count == 0 || !LibraryModStarter.MainThread) return true;
            try { return SchoolMath.GameMayOpenGoods(SchoolRegistry.Consumers.TryGetValue(__instance, out var b) && (b.IsSchool || b.IsLate), ____suppliesLeft); }
            catch (Exception e) { ShadowLog.Once("school load consumption", e); return true; }
        }
    }
    // The stock goods component provides the normal hauling inventory. School debt is the only consumer.
    [HarmonyPatch(typeof(GoodConsumingBuilding), "Tick")]
    internal static class SchoolConsumptionPatch
    {
        static bool Prefix(GoodConsumingBuilding __instance, out int __state)
        {
            __state = -1;
            if ((SchoolRegistry.Consumers.Count == 0 && SchoolRegistry.LibraryConsumers.Count == 0) || !LibraryModStarter.MainThread) return true;
            try
            {
                if (SchoolRegistry.LibraryConsumers.TryGetValue(__instance, out var goodId))
                    __state = __instance.Inventory?.UnreservedAmountInStock(goodId) ?? 0;
                if (!SchoolRegistry.Consumers.TryGetValue(__instance, out var b) || !(b.IsSchool || b.IsLate)) return true;
                b.WatchPower();
                // Levels off: a late school is a plain reading place, with the stock's own consumption like the Library.
                if (b.IsLate && ShadowSettings.Schools && !ShadowSettings.StudyGivesExpertise) return true;
                return false;
            }
            catch (Exception e) { ShadowLog.Once("school passive consumption", e); return true; }
        }
        static void Postfix(GoodConsumingBuilding __instance, int __state)
        {
            if (__state < 0 || !LibraryModStarter.MainThread) return;
            try
            {
                if (!SchoolRegistry.LibraryConsumers.TryGetValue(__instance, out var goodId)) return;
                int used = Math.Max(0, __state - (__instance.Inventory?.UnreservedAmountInStock(goodId) ?? 0));
                if (used > 0 && KnowledgeService.Instance != null)
                    KnowledgeService.Instance.Stats.Record(KnowledgeService.Instance.Day, library: used);
            }
            catch (Exception e) { ShadowLog.Once("library passive consumption stats", e); }
        }
    }
    [HarmonyPatch(typeof(Timberborn.Attractions.AttractionNeedBehavior), "ActionPosition")]
    internal static class SchoolAdmissionPatch
    {
        static void Postfix(Timberborn.Attractions.AttractionNeedBehavior __instance, NeedManager __0, ref UnityEngine.Vector3? __result)
        {
            if (SchoolRegistry.NeedBehaviors.Count == 0) return;
            try
            {
                if (!LibraryModStarter.MainThread || !SchoolRegistry.NeedBehaviors.TryGetValue(__instance, out var b)) return;
                if (b.External)
                {
                    // Adults are never limited; with Schools OFF the building is a plain building for kits too.
                    if (!ShadowSettings.Schools || __0.GetComponent<Child>() == null) return;
                    bool partnerInside = __0.GetComponent<Enterer>()?.CurrentBuilding == b.SchoolEnterable;
                    var spec = b.PartnerSpec;
                    int capacity = PartnerSchoolMath.KitCapacity(spec.KitSeats, spec.KitsPerTeacher, b.TeachersPresent);
                    if (!PartnerSchoolMath.AdmitKit(ShadowSettings.Schools, partnerInside, b.KidCount.Inside, capacity)) __result = null;
                    return;
                }
                if (b.Kind == "BL_WingPlayground")
                {
                    if (!ShadowSettings.Schools || b.Owner.Length == 0 || __0.GetComponent<Child>() == null) __result = null;
                    return;
                }
                if (b?.IsLate == true)
                {
                    var adult = __0.GetComponent<BL_BeaverKnowledge>();
                    if (!ShadowSettings.Schools || adult?.Valid != true || !LateSchool.Admit(ShadowSettings.StudyGivesExpertise,
                        __0.GetComponent<Child>() != null, adult.Data.RetrainCredit, __0.GetComponent<Enterer>()?.CurrentBuilding == b.SchoolEnterable,
                        b.LatePupils.Count, HallRules.LateSeats(b.Kind), b.TeachersPresent, b.Powered)) __result = null;
                    return;
                }
                if (b?.IsSchool != true) return;
                if (!ShadowSettings.Schools || __0.GetComponent<Child>() == null) { __result = null; return; }
                var e = b.SchoolEnterable;
                bool inside = __0.GetComponent<Enterer>()?.CurrentBuilding == e;
                if (!inside && b.KidCount.Inside >= b.Kits) __result = null;
            }
            catch (Exception e) { ShadowLog.Once("school admission", e); }
        }
    }
    [HarmonyPatch(typeof(Timberborn.Attractions.Attraction), "GetEfficiencyAdjustedEffects")]
    internal static class SchoolEffectsPatch
    {
        static void Postfix(Timberborn.Attractions.Attraction __instance, List<Timberborn.Effects.ContinuousEffect> __0)
        {
            if (SchoolRegistry.Attractions.Count == 0) return;
            try
            {
                if (!LibraryModStarter.MainThread || !SchoolRegistry.Attractions.TryGetValue(__instance, out var b)) return;
                if (b.External)
                {
                    if (!ShadowSettings.Schools)
                        for (int i = __0.Count - 1; i >= 0; --i)
                            if (__0[i].NeedId == "BL_Schooling") __0.RemoveAt(i);
                    return;
                }
                if (b.Kind == "BL_WingPlayground")
                { if (!ShadowSettings.Schools || b.Owner.Length == 0) __0.Clear(); return; }
                if (b?.IsSchool != true) return;
                if (!ShadowSettings.Schools) __0.Clear();
                else if (!b.Has("Playground"))
                    for (int i = __0.Count - 1; i >= 0; --i)
                        if (__0[i].NeedId == "Campfire") __0.RemoveAt(i);
            }
            catch (Exception e) { ShadowLog.Once("school playground effects", e); }
        }
    }
}
