using Timberborn.EntitySystem;
using Timberborn.Localization;
using Timberborn.TemplateSystem;
namespace BeaverLibrary
{
    // Game-side JobNames: the template's LabeledEntitySpec.DisplayNameLocKey through ILoc, as the game's own panels show it.
    public sealed class JobNameSource
    {
        public JobNames Names { get; }
        public JobNameSource(TemplateNameMapper templates, ILoc loc)
        {
            Names = new JobNames(t => templates.TryGetTemplate(t, out var spec) ? spec.GetSpec<LabeledEntitySpec>()?.DisplayNameLocKey : null, loc.T);
        }
    }
}
