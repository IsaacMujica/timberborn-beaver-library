using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using Bindito.Core;
using HarmonyLib;
using Timberborn.Beavers;
using Timberborn.EntityPanelSystem;
using Timberborn.EnterableSystem;
using Timberborn.ModManagerScene;
using Timberborn.TemplateInstantiation;
using Timberborn.WorkSystem;
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("BeaverLibrary.ModSettings")]
namespace BeaverLibrary
{
    internal static class ShadowLog
    {
        private static readonly HashSet<string> Logged = new HashSet<string>();
        internal static void Clear() => Logged.Clear();
        internal static void Once(string key, Exception error)
        {
            if (Logged.Add(key)) UnityEngine.Debug.LogError("[BeaverLibrary] " + key + ": " + error);
        }
    }
    internal static class PatchGate
    {
        private static readonly (Type Type, PatchGroup Group)[] Patches =
        {
            (typeof(SchoolWorkersPatch), PatchGroup.School), (typeof(SchoolCapacityPatch), PatchGroup.School),
            (typeof(SchoolConsumptionPatch), PatchGroup.School), (typeof(SchoolLoadConsumptionPatch), PatchGroup.School), (typeof(SchoolAdmissionPatch), PatchGroup.School),
            (typeof(SchoolEffectsPatch), PatchGroup.School)
        };
        private static Harmony _harmony;
        private static readonly Dictionary<Type, PatchClassProcessor> Processors = new Dictionary<Type, PatchClassProcessor>();
        private static readonly PatchToggles<Type> Toggles = new PatchToggles<Type>();
        internal static void Init(Harmony h)
        {
            if (!LibraryModStarter.MainThread) return;
            _harmony = h;
        }
        private static void Patch(Type type)
        {
            if (!Processors.TryGetValue(type, out var processor))
            {
                processor = _harmony.CreateClassProcessor(type);
                Processors.Add(type, processor);
            }
            processor.Patch();
        }
        internal static void Apply()
        {
            if (!LibraryModStarter.MainThread || _harmony == null) return;
            // Clock-off and injuries moved to Beaver Kit (Work.SetShare, Work.ScaleInjuries) in 1.0.0; only school patches toggle.
            bool school = PatchPlan.Wanted(PatchGroup.School);
            foreach (var entry in Patches)
                Toggles.Want(entry.Type, school,
                    Patch, type => Processors[type].Unpatch(), (type, e) => ShadowLog.Once(type.Name, e));
        }
    }
    public sealed class LibraryModStarter : IModStarter
    {
        private static int _mainThread;
        internal static string ModPath;
        internal static bool MainThread => Thread.CurrentThread.ManagedThreadId == _mainThread;
        public void StartMod(IModEnvironment environment)
        {
            _mainThread = Thread.CurrentThread.ManagedThreadId; ModPath = environment.ModPath;
            var harmony = new Harmony("Isaac.BeaverLibrary.Shadow");
            // Founders, grow-up and the Keystone title come from Beaver Kit events since 1.0.0 (Kit.cs).
            foreach (var type in new[] { typeof(SchoolFinishedPatch) })
            {
                try { harmony.CreateClassProcessor(type).Patch(); }
                catch (Exception e) { ShadowLog.Once(type.Name, e); }
            }
            PatchGate.Init(harmony);
            SchoolRegistry.Changed = PatchGate.Apply;
            ShadowSettings.OnMainThread = () => LibraryModStarter.MainThread;
            ShadowSettings.AfterSet = PatchGate.Apply;
            PatchGate.Apply();
        }
    }
    [Context("Game")]
    public sealed class LibraryGameConfigurator : Configurator
    {
        protected override void Configure()
        {
            Bind<KnowledgeService>().AsSingleton(); Bind<JobNameSource>().AsSingleton();
            Bind<BeaverLibrary.Api.KnowledgeStats>().AsSingleton();
            Bind<BeaverLibrary.Api.IKnowledgeStats>().ToProvider<StatsProvider>().AsSingleton();
            Bind<BL_WingAttachment>().AsTransient(); Bind<SchoolFragment>().AsSingleton();
            MultiBind<Timberborn.BlockSystem.IBlockObjectValidator>().To<BL_WingPlacementRule>().AsSingleton();
            Bind<BL_TeacherBehavior>().AsTransient();
            Bind<BL_BeaverKnowledge>().AsTransient(); Bind<BL_WorkplaceActivity>().AsTransient(); Bind<BL_LibraryActivity>().AsTransient();
            Bind<KnowledgeFragment>().AsSingleton();
            Bind<BL_FullShift>().AsTransient(); Bind<WorkGoalsFragment>().AsSingleton();
            Bind<BL_RecipeKeeper>().AsTransient();
            MultiBind<TemplateModule>().ToProvider<Templates>().AsSingleton();
            MultiBind<EntityPanelModule>().ToProvider<Panel>().AsSingleton();
            OptionalModSettings.Install(Install);
        }
        private sealed class StatsProvider : IProvider<BeaverLibrary.Api.IKnowledgeStats>
        {
            private readonly BeaverLibrary.Api.KnowledgeStats _stats;
            public StatsProvider(BeaverLibrary.Api.KnowledgeStats stats) { _stats = stats; }
            public BeaverLibrary.Api.IKnowledgeStats Get() => _stats;
        }
        private sealed class Templates : IProvider<TemplateModule>
        {
            public TemplateModule Get()
            {
                var builder = new TemplateModule.Builder();
                builder.AddDecorator<Beaver, BL_BeaverKnowledge>();
                builder.AddDecorator<Workplace, BL_WorkplaceActivity>();
                builder.AddDecorator<Workplace, BL_FullShift>();
                builder.AddDecorator<Workplace, BL_TeacherBehavior>();
                builder.AddDecorator<Enterable, BL_LibraryActivity>();
                builder.AddDecorator<Timberborn.BlockSystem.BlockObject, BL_WingAttachment>();
                builder.AddDecorator<Timberborn.Workshops.Manufactory, BL_RecipeKeeper>();
                return builder.Build();
            }
        }
        private sealed class Panel : IProvider<EntityPanelModule>
        {
            private readonly KnowledgeFragment _fragment;
            private readonly WorkGoalsFragment _goals;
            private readonly SchoolFragment _schools;
            public Panel(KnowledgeFragment fragment, WorkGoalsFragment goals, SchoolFragment schools) { _fragment = fragment; _goals = goals; _schools = schools; }
            public EntityPanelModule Get() { var builder = new EntityPanelModule.Builder(); builder.AddMiddleFragment(_fragment); builder.AddMiddleFragment(_goals); builder.AddMiddleFragment(_schools); return builder.Build(); }
        }
    }
    [Context("MainMenu")]
    public sealed class LibraryMenuConfigurator : Configurator
    {
        protected override void Configure() => OptionalModSettings.Install(Install);
    }
    internal static class OptionalModSettings
    {
        private static Assembly _assembly;
        internal static void Install(Action<IConfigurator> install)
        {
            try
            {
                bool present = false;
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "ModSettings.Common") present = true;
                if (!present) return;
                if (_assembly == null)
                {
                    AppDomain.CurrentDomain.AssemblyResolve += ResolveLoaded;
                    _assembly = Assembly.Load(System.IO.File.ReadAllBytes(System.IO.Path.Combine(LibraryModStarter.ModPath, "BeaverLibrary.ModSettings.bin")));
                }
                install((IConfigurator)Activator.CreateInstance(_assembly.GetType("BeaverLibrary.Settings.SettingsConfigurator", true)));
            }
            catch (Exception e) { ShadowLog.Once("optional Mod Settings", e); }
        }
        private static Assembly ResolveLoaded(object sender, ResolveEventArgs args)
        {
            string name = new AssemblyName(args.Name).Name;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == name) return a;
            return null;
        }
    }
}
