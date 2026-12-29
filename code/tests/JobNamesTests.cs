using System;
using System.Collections.Generic;
using BeaverLibrary;
static class JobNamesTests
{
    public static void Run(Action<bool, string> check)
    {
        check(JobNames.Humanise("HH_RationWorks.IronTeeth") == "Ration Works", "other mod's gone template: prefix and faction stripped");
        check(JobNames.Humanise("LumberMill.Folktails") == "Lumber Mill", "stock template humanised");
        check(JobNames.Humanise("BL_WingPlayground.Folktails") == "Wing Playground", "own template humanised");
        check(JobNames.Humanise("XMLReader") == "XML Reader", "acronym kept together");
        check(JobNames.Humanise("Farm_House") == "Farm House", "lower-case prefix is not stripped");
        check(JobNames.Humanise("Inventor") == "Inventor", "plain name unchanged");
        int lookups = 0;
        var keys = new Dictionary<string, string> { ["LumberMill.Folktails"] = "Building.LumberMill.DisplayName", ["NoText.IronTeeth"] = "Building.NoText.DisplayName" };
        var texts = new Dictionary<string, string> { ["Building.LumberMill.DisplayName"] = "Lumber Mill (loc)" };
        var names = new JobNames(t => { ++lookups; return keys.TryGetValue(t, out var k) ? k : null; }, k => texts.TryGetValue(k, out var v) ? v : k);
        check(names.Get("LumberMill.Folktails") == "Lumber Mill (loc)", "live template: localized display name");
        check(names.Get("LumberMill.Folktails") == "Lumber Mill (loc)" && lookups == 1, "cached per template");
        check(names.Get("HH_RationWorks.IronTeeth") == "Ration Works", "gone template: humanised, never raw");
        check(names.Get("NoText.IronTeeth") == "No Text", "missing loc entry: humanised, not the key");
        check(names.Get(null) == "" && names.Get("") == "", "empty job: empty name");
        foreach (var raw in new[] { "HH_RationWorks.IronTeeth", "LumberMill.Folktails", "NoText.IronTeeth" })
            check(!names.Get(raw).Contains(".") && !names.Get(raw).Contains("_"), "never a raw id: " + raw);
    }
}
