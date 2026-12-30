using System.Linq;
using Timberborn.BaseComponentSystem;
using Timberborn.CoreUI;
using Timberborn.EntityPanelSystem;
using Timberborn.Localization;
using UnityEngine.UIElements;
namespace BeaverLibrary
{
    public sealed class SchoolFragment : IEntityPanelFragment
    {
        private readonly ILoc _loc;
        private readonly VisualElementLoader _loader;
        private VisualElement _root;
        private Label _text;
        private BL_WingAttachment _building;
        public SchoolFragment(ILoc loc, VisualElementLoader loader) { _loc = loc; _loader = loader; }
        public VisualElement InitializeFragment()
        {
            _root = new NineSliceVisualElement();
            _root.AddToClassList("entity-sub-panel");
            _root.AddToClassList("bg-sub-box--green");
            _text = KnowledgeFragment.StockRow(_loader, _root); _root.ToggleDisplayStyle(false); return _root;
        }
        public void ShowFragment(BaseComponent entity) { _building = entity.GetComponent<BL_WingAttachment>(); UpdateFragment(); }
        public void ClearFragment() { _building = null; _root.ToggleDisplayStyle(false); }
        public void UpdateFragment()
        {
            _root.ToggleDisplayStyle(_building?.Relevant == true);
            if (_building?.Relevant != true) return;
            if (_building.IsLate)
            {
                _text.text = _loc.T("BL.Job.Gnawfessor") + ": " + _building.TeachersPresent + " / 1 · " + _loc.T("BL.Late.Adults") + ": "
                    + _building.LatePupils.Count + " / " + HallRules.LateSeats(_building.Kind);
                return;
            }
            if (!_building.IsSchool) { _text.text = _loc.T(_building.Owner.Length == 0 ? "BL.School.NotAttached" : "BL.School.Attached"); return; }
            if (_building.External)
            {
                var spec = _building.PartnerSpec;
                _text.text = _loc.T("BL.Job.Gnawfessor") + ": " + _building.TeachersPresent + " · " + _loc.T("BL.School.Kits") + ": "
                    + PartnerSchoolMath.KitCapacity(spec.KitSeats, spec.KitsPerTeacher, _building.TeachersPresent);
                return;
            }
            _text.text = _loc.T("BL.Job.Gnawfessor") + ": " + _building.Teachers + " · " + _loc.T("BL.School.Kits") + ": " + _building.Kits;
            if (HallRules.IsHall(_building.Kind)) return;  // halls have no wings
            _text.text += "\n" + string.Format(_loc.T("BL.School.WingFloors"), _building.GroundWings, SchoolMath.WingRules.MaxGround, _building.UpperWings, SchoolMath.WingRules.MaxUpper);
            foreach (var wing in _building.Wings.OrderBy(w => w.Kind)) _text.text += "\n" + _loc.T("Building." + wing.Kind + ".DisplayName");
        }
    }
}
