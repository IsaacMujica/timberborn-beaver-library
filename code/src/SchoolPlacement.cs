using System;
using Timberborn.BlockSystem;
using Timberborn.Localization;
using Timberborn.TemplateSystem;

namespace BeaverLibrary
{
    public sealed class BL_WingPlacementRule : BuildingKit.PlacementRule
    {
        private readonly ILoc _loc;
        public BL_WingPlacementRule(ILoc loc) { _loc = loc; }

        protected override string GetRefusal(BlockObject preview)
        {
            try
            {
                var kind = (preview.GetComponent<TemplateSpec>()?.TemplateName ?? "").Split('.')[0];
                if (!kind.StartsWith("BL_Wing", StringComparison.Ordinal)) return null;
                var plot = SchoolRuntime.PlotOf(preview, "preview", kind, int.MaxValue);
                return SchoolRuntime.CanPlace(plot) ? null : _loc.T("BL.School.MustTouchAcademy");
            }
            catch (Exception e) { ShadowLog.Once("wing placement", e); return null; }
        }
    }
}
