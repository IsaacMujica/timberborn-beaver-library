using System;
using BeaverLibrary;
static class RecipeKeeperTests
{
    internal static void Run(Action<bool, string> check)
    {
        var both = new[] { "TreatedPlank", "BL_ManualIronTeeth" };
        check(RecipeKeeperLogic.Choose(false, "WoodWorkshop.IronTeeth", false, both) == "TreatedPlank", "recipe keeper: first load selects TreatedPlank");
        check(RecipeKeeperLogic.Choose(true, "WoodWorkshop.IronTeeth", false, both) == null, "recipe keeper: flag present keeps none");
        check(RecipeKeeperLogic.Choose(false, "WoodWorkshop.IronTeeth", true, both) == null, "recipe keeper: existing recipe kept");
        check(RecipeKeeperLogic.Choose(false, "WoodWorkshop.Folktails", false, both) == null, "recipe keeper: Folktails untouched");
        check(RecipeKeeperLogic.Choose(false, "Fermenter.IronTeeth", false, both) == null, "recipe keeper: other templates untouched");
        check(RecipeKeeperLogic.Choose(false, "WoodWorkshop.IronTeeth", false, new[] { "BL_ManualIronTeeth" }) == null, "recipe keeper: no stock recipe, no pick");
    }
}
