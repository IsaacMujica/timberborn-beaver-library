using Bindito.Core;
using Timberborn.BaseComponentSystem;
using Timberborn.EntitySystem;
using Timberborn.Persistence;
using Timberborn.WorldPersistence;
namespace BeaverLibrary
{
    public sealed class BL_FullShift : BaseComponent, IPersistentEntity
    {
        private static readonly ComponentKey Key = new ComponentKey("BL_FullShift");
        private static readonly PropertyKey<bool> EnabledKey = new PropertyKey<bool>("Enabled");
        public bool IsFullShift { get; private set; }
        public void Set(bool value) { if (LibraryModStarter.MainThread) IsFullShift = value; }
        public void Save(IEntitySaver saver) => saver.GetComponent(Key).Set(EnabledKey, IsFullShift);
        public void Load(IEntityLoader loader)
        { if (loader.TryGetComponent(Key, out var data) && data.Has(EnabledKey)) IsFullShift = data.Get(EnabledKey); }
    }
}
