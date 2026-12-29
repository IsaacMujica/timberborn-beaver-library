using System;
using Timberborn.BaseComponentSystem;
using Timberborn.EntitySystem;
using Timberborn.Persistence;
using Timberborn.TemplateSystem;
using Timberborn.WorldPersistence;
using Timberborn.Workshops;
namespace BeaverLibrary
{
    // The mod appends BL_ManualIronTeeth to the IT Wood Workshop. Stock Manufactory saves the current recipe id only when a
    // workshop has more than one recipe, and Awake auto-selects only when it has exactly one. So a Wood Workshop from a
    // save made before this mod loads with two recipes, no saved id and no recipe. On the first load without our marker,
    // select the stock recipe; after that the saved choice (or a deliberate "none") is kept.
    public sealed class BL_RecipeKeeper : BaseComponent, IPersistentEntity, IPostLoadableEntity
    {
        private static readonly ComponentKey Key = new ComponentKey("BL_RecipeKeeper");
        private static readonly PropertyKey<bool> SeenKey = new PropertyKey<bool>("Seen");
        private bool _seen;

        public void Save(IEntitySaver saver) => saver.GetComponent(Key).Set(SeenKey, true);
        public void Load(IEntityLoader loader)
        { if (loader.TryGetComponent(Key, out var data) && data.Has(SeenKey)) _seen = data.Get(SeenKey); }

        public void PostLoadEntity()
        {
            if (_seen) return;
            try
            {
                string template = GetComponent<TemplateSpec>()?.TemplateName;
                if (template != RecipeKeeperLogic.Template) return;
                var manufactory = GetComponent<Manufactory>();
                if (manufactory == null) return;
                var ids = new string[manufactory.ProductionRecipes.Length];
                for (int i = 0; i < ids.Length; ++i) ids[i] = manufactory.ProductionRecipes[i].Id;
                string pick = RecipeKeeperLogic.Choose(_seen, template, manufactory.HasCurrentRecipe, ids);
                if (pick == null) return;
                foreach (var recipe in manufactory.ProductionRecipes)
                    if (recipe.Id == pick) { manufactory.SetRecipe(recipe); return; }
            }
            catch (Exception e) { ShadowLog.Once("IT Wood Workshop recipe restore", e); }
        }
    }
}
