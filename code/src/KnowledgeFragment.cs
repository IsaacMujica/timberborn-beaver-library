using System;
using System.Globalization;
using System.Linq;
using Timberborn.BaseComponentSystem;
using Timberborn.Characters;
using Timberborn.CoreUI;
using Timberborn.Debugging;
using Timberborn.EntityPanelSystem;
using Timberborn.Localization;
using Timberborn.EntitySystem;
using Timberborn.TemplateSystem;
using Timberborn.WorkSystem;
using UnityEngine;
using UnityEngine.UIElements;
namespace BeaverLibrary
{
    public sealed class KnowledgeFragment : IEntityPanelFragment
    {
        private readonly VisualElementLoader _loader;
        private readonly ILoc _loc;
        private VisualElement _root;
        private static readonly Color DotOn = new Color(0.93f, 0.85f, 0.55f), DotOff = new Color(0.45f, 0.45f, 0.45f);
        private static readonly Color Dim = new Color(0.75f, 0.75f, 0.70f);
        private Label _job, _xp, _late, _note, _noBooks, _clockOff;
        private VisualElement _bar, _barFill, _tiles;
        private StatTile _intelligence, _strength, _stamina;
        private sealed class StatTile { internal VisualElement Root; internal VisualElement[] Dots; internal Label Value; }
        private BL_BeaverKnowledge _beaver;
        private readonly DevModeManager _devMode;
        private VisualElement _dev;
        public KnowledgeFragment(VisualElementLoader loader, ILoc loc, DevModeManager devMode) { _loader = loader; _loc = loc; _devMode = devMode; }
        public VisualElement InitializeFragment()
        {
            _root = new NineSliceVisualElement { name = "BL-Skills" };
            _root.AddToClassList("entity-sub-panel");
            _root.AddToClassList("bg-sub-box--green");
            _root.style.minHeight = 0; _root.style.height = StyleKeyword.Auto; _root.style.flexGrow = 0; _root.style.flexShrink = 0;
            _root.style.paddingTop = _root.style.paddingBottom = 8; _root.style.alignItems = Align.Stretch;
            _root.style.paddingLeft = _root.style.paddingRight = 12;
            var title = StockLabel("BL-Skills-Title", 15, true); title.text = _loc.T("BL.Skills.Title"); _root.Add(title);
            _root.Add(_job = StockLabel("BL-Skills-Job", 14, true, wrap: true));
            _job.style.width = Length.Percent(100);
            _bar = new VisualElement { name = "BL-Skills-BarRow" }; _bar.style.marginTop = 4; _root.Add(_bar);
            var track = new VisualElement { name = "BL-Skills-Bar" }; track.style.flexShrink = 0;
            track.style.height = 7; track.style.backgroundColor = new Color(0, 0, 0, 0.35f); Box(track, 0, 3);
            track.style.overflow = Overflow.Hidden; _bar.Add(track);
            _barFill = new VisualElement { name = "BL-Skills-BarFill" }; _barFill.style.height = Length.Percent(100);
            _barFill.style.width = Length.Percent(0); _barFill.style.backgroundColor = new Color(0.42f, 0.58f, 0.32f); Box(_barFill, 0, 3); track.Add(_barFill);
            _bar.Add(_xp = StockLabel("BL-Skills-XpText", 12, false, Dim)); _xp.style.marginTop = 2;
            _root.Add(_late = StockLabel("BL-Skills-Late", 12, false, Dim, true)); _late.style.marginTop = 2; _late.ToggleDisplayStyle(false);
            _root.Add(_note = StockLabel("BL-Skills-Keystone", 12, false, DotOn)); _note.style.marginTop = 2; _note.ToggleDisplayStyle(false);
            _tiles = new VisualElement { name = "BL-Skills-Tiles" }; _tiles.style.flexDirection = FlexDirection.Row; _tiles.style.flexShrink = 0;
            _tiles.style.marginLeft = _tiles.style.marginRight = 0; _tiles.style.marginTop = 8; _root.Add(_tiles);
            _intelligence = AddTile("Int"); _strength = AddTile("Str"); _stamina = AddTile("Sta");
            _root.Add(_noBooks = StockLabel("BL-Skills-NoBooks", 12, false, Dim, true)); _noBooks.style.marginTop = 4; _noBooks.ToggleDisplayStyle(false);
            _root.Add(_clockOff = StockLabel("BL-Skills-ClockOff", 12, false, Dim, true)); _clockOff.style.marginTop = 4; _clockOff.ToggleDisplayStyle(false);
            // Dev-only test buttons (game dev mode + DebugLog): never shown in normal play.
            _dev = new VisualElement { name = "BL-Skills-Dev" }; _dev.style.flexDirection = FlexDirection.Row;
            _dev.Add(new Button(() => Dev("level")) { text = "Lv+" });
            foreach (var stat in new[] { "STR", "INT", "STA" }) { var s = stat; _dev.Add(new Button(() => Dev(s)) { text = s + "+" }); }
            _dev.ToggleDisplayStyle(false); _root.Add(_dev);
            _root.ToggleDisplayStyle(false); return _root;
        }
        // A label outside a stock row that keeps the stock row's text classes.
        private Label StockLabel(string name, int size, bool bold, Color? color = null, bool wrap = false)
        {
            var stock = StockRow(_loader, _root); var label = new Label { name = name };
            foreach (var style in stock.GetClasses().ToList()) label.AddToClassList(style);
            label.style.whiteSpace = wrap ? WhiteSpace.Normal : WhiteSpace.NoWrap; label.style.fontSize = size;
            label.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal; label.style.unityTextAlign = TextAnchor.UpperLeft;
            label.style.marginLeft = label.style.marginRight = 0; label.style.paddingLeft = label.style.paddingRight = 0;
            // The stock row class fixes its label at 150 px, wider than a tile and narrower than the job line.
            label.style.width = StyleKeyword.Auto; label.style.minWidth = 0; label.style.maxWidth = StyleKeyword.None; label.style.flexShrink = 0;
            if (color.HasValue) label.style.color = color.Value;
            _root.RemoveAt(_root.childCount - 1); return label;
        }
        private StatTile AddTile(string stat)
        {
            var root = new VisualElement { name = "BL-Skills-Tile-" + stat };
            root.style.flexGrow = 1; root.style.flexShrink = 1; root.style.flexBasis = 0; root.style.minWidth = 0; root.style.alignItems = Align.Stretch;
            root.style.backgroundColor = new Color(0, 0, 0, 0.25f);
            root.style.paddingLeft = root.style.paddingRight = root.style.paddingTop = root.style.paddingBottom = 4;
            Box(root, 0, 3); if (_tiles.childCount > 0) root.style.marginLeft = 8;
            var label = StockLabel("BL-Skills-TileName-" + stat, 12, false, Dim); label.text = _loc.T("BL.Stat." + stat.ToUpperInvariant()); root.Add(label);
            var dots = new VisualElement { name = "BL-Skills-Dots-" + stat }; dots.style.flexDirection = FlexDirection.Row; dots.style.flexShrink = 0; dots.style.justifyContent = Justify.FlexStart; root.Add(dots);
            var dotElements = new VisualElement[3];
            for (int i = 0; i < 3; ++i)
            {
                var dot = new VisualElement { name = "BL-Skills-Dot-" + stat + "-" + (i + 1) }; dot.style.width = dot.style.height = 8; Box(dot, 2, 4);
                dot.style.marginLeft = 0; dot.style.marginRight = 4; dots.Add(dot); dotElements[i] = dot;
            }
            var value = StockLabel("BL-Skills-TileValue-" + stat, 13, true, wrap: true); root.Add(value);
            _tiles.Add(root); return new StatTile { Root = root, Dots = dotElements, Value = value };
        }
        private static void Box(VisualElement e, int margin, int radius)
        {
            e.style.marginLeft = e.style.marginRight = e.style.marginTop = e.style.marginBottom = margin;
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = radius;
        }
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
            bool lessons = data.LateLessons > 0 && data.LateLessons < LateSchool.CourseLessons;
            _late.ToggleDisplayStyle(data.RetrainCredit || lessons);
            if (data.RetrainCredit) _late.text = string.Format(CultureInfo.CurrentCulture, _loc.T("BL.Late.Retrained"), LateSchool.CreditLevel(LateSchool.BestLevel(data.Jobs)));
            else if (lessons) _late.text = string.Format(CultureInfo.CurrentCulture, _loc.T("BL.Late.Lessons"), data.LateLessons, LateSchool.CourseLessons);
            string jobTemplate = workplace != null ? data.Current.Job : data.LastJob;
            double xp = data.Find(jobTemplate)?.Xp ?? 0;
            int level = XpMath.Level(xp);
            string rank = level == 0 ? "Novice" : level <= 3 ? "Apprentice" : level <= 6 ? "Journeyman" : level <= 9 ? "Master" : "Grandmaster";
            string jobName = string.IsNullOrEmpty(jobTemplate) || jobTemplate == "General" ? "General" : _beaver.Service.JobNames.Get(jobTemplate);
            var school = workplace?.GetComponent<BL_WingAttachment>();
            if (school?.IsSchool == true || school?.IsLate == true) jobName = _loc.T("BL.Job.Gnawfessor");
            if (jobName == "General") jobName = _loc.T("BL.Shadow.General");
            _job.text = workplace == null ? _loc.T("BL.Skills.NoJob") : jobName + " · " + _loc.T("BL.Level." + rank);
            _bar.ToggleDisplayStyle(workplace != null);
            if (workplace != null)
            {
                // The bar shows the same share as its text (XP / next level), so it is not empty at the start of a level.
                bool frozen = level >= 7; // top level: no further rank; age 30+ only stops idle loss, which the panel does not show
                double next = XpMath.Threshold(Math.Min(level + 1, 10));
                _xp.text = frozen ? _loc.T("BL.Skills.TopLevel")
                    : string.Format(CultureInfo.CurrentCulture, _loc.T("BL.Skills.Xp"), (int)Math.Floor(xp), (int)Math.Floor(next));
                float ratio = frozen ? 1 : Mathf.Clamp01((float)(xp / next)); _barFill.style.width = Length.Percent(ratio * 100f);
            }
            _note.text = _loc.T(stats.Keystone ? "BL.Stat.Keystone" : "BL.Shadow.Off");
            _note.ToggleDisplayStyle(stats.Keystone || !ShadowSettings.Tracking);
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
        private void SetStat(StatTile tile, string stat, int value)
        {
            value = Mathf.Clamp(value, 0, 3);
            tile.Value.text = _loc.T("BL.Stat." + stat + "." + value);
            for (int i = 0; i < 3; ++i)
            {
                bool on = i < value; tile.Dots[i].EnableInClassList("bl-dot--on", on); tile.Dots[i].EnableInClassList("bl-dot--off", !on);
                tile.Dots[i].style.backgroundColor = on ? DotOn : DotOff;
            }
            tile.Root.tooltip = _loc.T("BL.Stat." + stat) + ": " + value + " / 3";
            void Bonus(string key, int amount) { if (amount != 0) tile.Root.tooltip += "\n" + string.Format(CultureInfo.CurrentCulture, _loc.T(key), amount); }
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
