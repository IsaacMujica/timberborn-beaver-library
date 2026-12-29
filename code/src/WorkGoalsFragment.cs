using System;
using System.Globalization;
using System.Text;
using Timberborn.BaseComponentSystem;
using Timberborn.CoreUI;
using Timberborn.EntityPanelSystem;
using Timberborn.Localization;
using Timberborn.Workshops;
using Timberborn.WorkSystem;
using UnityEngine.UIElements;
namespace BeaverLibrary
{
    public sealed class WorkGoalsFragment : IEntityPanelFragment
    {
        private readonly ILoc _loc;
        private VisualElement _root;
        private Toggle _fullShift;
        private Label _workers, _goal;
        private Workplace _workplace;
        private BL_FullShift _shift;
        private readonly VisualElementLoader _loader;
        public WorkGoalsFragment(ILoc loc, VisualElementLoader loader) { _loc = loc; _loader = loader; }
        public VisualElement InitializeFragment()
        {
            // Stock checkbox look: the game's own haul-priority fragment (Timberborn.HaulingUI), with our text on its Toggle.
            _root = new NineSliceVisualElement();
            _root.AddToClassList("entity-sub-panel");
            _root.AddToClassList("bg-sub-box--green");
            var stock = _loader.LoadVisualElement("Game/EntityPanel/HaulCandidateFragment");
            _fullShift = stock.Q<Toggle>();
            if (_fullShift == null) { _fullShift = new Toggle(); _root.Add(_fullShift); } else _root.Add(stock);
            _fullShift.text = _loc.T("BL.Goals.FullShift");
            _goal = KnowledgeFragment.StockRow(_loader, _root); _workers = KnowledgeFragment.StockRow(_loader, _root);
            _fullShift.RegisterValueChangedCallback(e => { if (_shift != null) _shift.Set(e.newValue); });
            _root.ToggleDisplayStyle(false); return _root;
        }
        public void ShowFragment(BaseComponent entity)
        { _workplace = entity.GetComponent<Workplace>(); _shift = entity.GetComponent<BL_FullShift>(); UpdateFragment(); }
        public void ClearFragment() { _workplace = null; _shift = null; _root.ToggleDisplayStyle(false); }
        public void UpdateFragment()
        {
            bool visible = ShadowSettings.ExpertsClockOffEarly && _workplace != null && _shift != null;
            _root.ToggleDisplayStyle(visible); if (!visible) return;
            _fullShift.SetValueWithoutNotify(_shift.IsFullShift);
            var text = new StringBuilder(_loc.T("BL.Goals.Levels") + ": ");
            int count = 0;
            foreach (var worker in _workplace.AssignedWorkers)
            {
                var b = worker.GetComponent<BL_BeaverKnowledge>();
                if (b == null || b.IgnoresHours) continue;
                if (count++ > 0) text.Append(", ");
                text.Append(XpMath.Level(b.Data.Find(b.Data.Current.Job)?.Xp ?? 0));
            }
            _workers.text = text.ToString();
            var recipe = _workplace.GetComponent<Manufactory>()?.CurrentRecipe;
            double hours = KnowledgeService.Instance?.ShiftHours ?? 0;
            text.Clear(); text.Append(_loc.T("BL.Goals.Today")).Append(": ");
            if (recipe != null && recipe.CycleDurationInHours > 0 && recipe.Products.Length > 0)
            {
                foreach (var product in recipe.Products)
                {
                    if (text[text.Length - 1] != ' ') text.Append(" · ");
                    text.Append((hours / recipe.CycleDurationInHours * product.Amount).ToString("0.#", CultureInfo.CurrentCulture))
                        .Append(' ').Append(_loc.T("Good." + product.Id + ".PluralDisplayName"));
                }
            }
            else text.Append(hours.ToString("0.#", CultureInfo.CurrentCulture)).Append(' ').Append(_loc.T("BL.Goals.Hours"));
            text.Append(" (").Append(_loc.T("BL.Goals.PerWorker")).Append(')');
            _goal.text = text.ToString();
        }
    }
}
