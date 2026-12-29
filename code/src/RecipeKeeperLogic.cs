using System.Collections.Generic;
namespace BeaverLibrary
{
    // Game-free rule for BL_RecipeKeeper: which recipe id to select on load, or null to leave the workshop as it is.
    internal static class RecipeKeeperLogic
    {
        internal const string Template = "WoodWorkshop.IronTeeth";
        internal const string StockRecipe = "TreatedPlank";
        internal static string Choose(bool seen, string template, bool hasRecipe, IEnumerable<string> recipeIds)
        {
            if (seen || hasRecipe || template != Template || recipeIds == null) return null;
            foreach (var id in recipeIds) if (id == StockRecipe) return id;
            return null;
        }
    }
}
