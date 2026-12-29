using System.Globalization;
using Timberborn.BaseComponentSystem;
using Timberborn.CoreUI;
using Timberborn.Debugging;
using Timberborn.EntityPanelSystem;
using Timberborn.Localization;
using Timberborn.EntitySystem;
using Timberborn.TemplateSystem;
using Timberborn.WorkSystem;
using UnityEngine.UIElements;
namespace BeaverLibrary
{
    public sealed class KnowledgeFragment : IEntityPanelFragment
    {
        private readonly VisualElementLoader _loader;
        private readonly ILoc _loc;
        private VisualElement _root;
        private Label _job, _intelligence, _strength, _stamina, _title, _noBooks, _clockOff;
        private BL_BeaverKnowledge _beaver;
        private readonly DevModeManager _devMode;
        private VisualElement _dev;
        public KnowledgeFragment(VisualElementLoader loader, ILoc loc, DevModeManager devMode) { _loader = loader; _loc = loc; _devMode = devMode; }
        public VisualElement InitializeFragment()
        {
            _root = new NineSliceVisualElement();
            _root.AddToClassList("entity-sub-panel");
            _root.AddToClassList("bg-sub-box--green");
            _title = Row("BL.Shadow.Title"); _job = Row("BL.Shadow.Job");
            _intelligence = Row("BL.Stat.INT"); _strength = Row("BL.Stat.STR"); _stamina = Row("BL.Stat.STA");
            _noBooks = Row("BL.Study.NoBooks"); _noBooks.ToggleDisplayStyle(false);
            _clockOff = Row("BL.Goals.ClockOff"); _clockOff.ToggleDisplayStyle(false);
            // Dev-only test buttons (game dev mode + DebugLog): never shown in normal play.
            _dev = new VisualElement(); _dev.style.flexDirection = FlexDirection.Row;
            _dev.Add(new Button(() => Dev("level")) { text = "Lv+" });
            foreach (var stat in new[] { "STR", "INT", "STA" }) { var s = stat; _dev.Add(new Button(() => Dev(s)) { text = s + "+" }); }
            _dev.ToggleDisplayStyle(false); _root.Add(_dev);
            _root.ToggleDisplayStyle(false); return _root;
        }
        private Label Row(string key) { var text = StockRow(_loader, _root); text.text = _loc.T(key); return text; }
        // One stock entity-panel row (its label keeps the game's own text style); shared by every Library fragment.
        internal static Label StockRow(VisualElementLoader loader, VisualElement parent)
        {
            var row = loader.LoadVisualElement("Game/EntityPanel/InventoryInformationalRow");
            var labels = row.Query<Label>().ToList();
            var text = row.Q<Label>("Text") ?? (labels.Count > 0 ? labels[0] : new Label());
            if (text.parent == null) row.Add(text);
            foreach (var label in labels) if (label != text) label.ToggleDisplayStyle(false);
            text.style.whiteSpace = WhiteSpace.Normal;
            parent.Add(row); return text;
        }
        public void ShowFragment(BaseComponent entity) { _beaver = entity.GetComponent<BL_BeaverKnowledge>(); KnowledgeService.Watched = _beaver; UpdateFragment(); }
        public void ClearFragment() { _beaver = null; KnowledgeService.Watched = null; _root.ToggleDisplayStyle(false); }
        public void UpdateFragment()
        {
            var data = _beaver?.Data; var stats = data?.Stats;
            _root.ToggleDisplayStyle(stats != null);
            if (stats == null) return;
            _noBooks.text = _loc.T(_beaver.Service.EmptyStudyLocKey(_beaver));
            _noBooks.ToggleDisplayStyle(_beaver.Service.NoStudyBooks(_beaver));
            var workplace = _beaver.GetComponent<Worker>()?.Workplace;
            bool clock = ShadowSettings.ExpertsClockOffEarly && workplace != null && !_beaver.IgnoresHours;
            _clockOff.ToggleDisplayStyle(clock);
            if (clock)
            {
                int minute = (int)System.Math.Round((_beaver.Goal.ClockOff % 24) * 60) % 1440;
                bool planned = _beaver.Goal.Job == data.Current.Job && _beaver.Service.Now >= _beaver.Goal.Start && _beaver.Service.Now < _beaver.Goal.End;
                _clockOff.text = workplace.GetComponent<BL_FullShift>()?.IsFullShift == true || !planned
                    ? _loc.T("BL.Goals.FullShift") : _loc.T("BL.Goals.ClockOff") + ": " + (minute / 60).ToString("00") + ":" + (minute % 60).ToString("00");
            }
            var job = data.Find(workplace != null ? data.Current.Job : data.LastJob);
            int level = XpMath.Level(job?.Xp ?? 0);
            string rank = level == 0 ? "Novice" : level <= 3 ? "Apprentice" : level <= 6 ? "Journeyman" : level <= 9 ? "Master" : "Grandmaster";
            _title.text = _loc.T(ShadowSettings.StudyGivesExpertise ? "BL.Study.Title" : "BL.Shadow.Title") + ": " + (stats.Keystone ? _loc.T("BL.Stat.Keystone") : _loc.T(ShadowSettings.Tracking ? "BL.Shadow.On" : "BL.Shadow.Off"));
            string jobTemplate = workplace != null ? data.Current.Job : data.LastJob;
            string jobName = string.IsNullOrEmpty(jobTemplate) || jobTemplate == "General" ? "General" : _beaver.Service.JobNames.Get(jobTemplate);
            if (workplace?.GetComponent<BL_WingAttachment>()?.IsSchool == true) jobName = _loc.T("BL.Job.Gnawfessor");
            if (jobName == "General") jobName = _loc.T("BL.Shadow.General");
            _job.text = _loc.T("BL.Shadow.Job") + ": " + jobName + " · " + _loc.T("BL.Level." + rank) + " " + level + " · "
                + (job?.Xp ?? 0).ToString("F1", CultureInfo.CurrentCulture) + " / " + XpMath.Threshold(level < 10 ? level + 1 : 10).ToString("F1", CultureInfo.CurrentCulture) + " XP";
            _dev.ToggleDisplayStyle(DevHelper.Visible(_devMode.Enabled, ShadowSettings.DebugLog));
            SetStat(_intelligence, "INT", stats.Intelligence); SetStat(_strength, "STR", stats.Strength); SetStat(_stamina, "STA", stats.Stamina);
        }
        private void Dev(string what) => KnowledgeService.Observe("dev helper", () =>
        {
            if (_beaver == null || !DevHelper.Visible(_devMode.Enabled, ShadowSettings.DebugLog)) return;
            var data = _beaver.Data; var stats = data.Stats;
            string job = _beaver.GetComponent<Worker>()?.Workplace != null ? data.Current.Job : data.LastJob;
            if (what == "level") DevHelper.SetLevel(data, job, DevHelper.NextLevel(XpMath.Level(data.Find(job)?.Xp ?? 0)), _beaver.Service.Now);
            else if (what == "STR") stats.Strength = DevHelper.NextStat(stats.Strength);
            else if (what == "INT") stats.Intelligence = DevHelper.NextStat(stats.Intelligence);
            else stats.Stamina = DevHelper.NextStat(stats.Stamina);
            _beaver.RefreshStats();
            UnityEngine.Debug.Log($"[BeaverLibrary] dev helper: {KnowledgeService.Id(_beaver)} job={job} level={XpMath.Level(data.Find(job)?.Xp ?? 0)} INT={stats.Intelligence} STR={stats.Strength} STA={stats.Stamina}");
            UpdateFragment();
        });
        private void SetStat(Label label, string stat, int value)
        {
            label.text = _loc.T("BL.Stat." + stat) + ": " + _loc.T("BL.Stat." + stat + "." + value);
            label.tooltip = _loc.T("BL.Stat." + stat) + ": " + value + " / 3";
            void Bonus(string key, int amount) { if (amount != 0) label.tooltip += "\n" + string.Format(CultureInfo.CurrentCulture, _loc.T(key), amount); }
            if (ShadowSettings.StatsGiveBonuses)
            {
                if (stat == "INT") Bonus("BL.Bonus.Work", value * value);
                if (stat == "STR" && _beaver.BaseLiftingCapacity > 0) Bonus("BL.Bonus.Carry", value);
                if (stat == "STA")
                {
                    Bonus("BL.Bonus.Move", value * value); Bonus("BL.Bonus.Life", value * value);
                    if (_beaver.GetComponent<Timberborn.Beavers.Child>() != null) Bonus("BL.Bonus.Growth", value * value);
                }
            }
            if (ShadowSettings.InjuryScaling && stat == "STR") Bonus("BL.Bonus.Injury", value * value);
        }
    }
}
