using Bindito.Core;
using ModSettings.Common;
using ModSettings.Core;
using Timberborn.Modding;
using Timberborn.SettingsSystem;
namespace BeaverLibrary.Settings
{
    public sealed class SettingsConfigurator : Configurator
    {
        protected override void Configure() => Bind<LibrarySettings>().AsSingleton();
    }
    public sealed class LibrarySettings : ModSettingsOwner
    {
        public LibrarySettings(ISettings settings, ModSettingsOwnerRegistry registry, ModRepository repository) : base(settings, registry, repository) { }
        protected override string ModId => "Isaac.BeaverLibrary";
        public override ModSettingsContext ChangeableOn => ModSettingsContext.All;
        public ModSetting<bool> ExpertiseTracking { get; } = new ModSetting<bool>(ReleaseDefaults.Tracking, ModSettingDescriptor.CreateLocalized("BL.Setting.Tracking"));
        public ModSetting<bool> DebugLog { get; } = new ModSetting<bool>(ReleaseDefaults.DebugLog, ModSettingDescriptor.CreateLocalized("BL.Setting.DebugLog"));
        public ModSetting<bool> LibraryStudy { get; } = new ModSetting<bool>(ReleaseDefaults.StudyGivesExpertise, ModSettingDescriptor.CreateLocalized("BL.Setting.Study"));
        public ModSetting<bool> ExpertsClockOffEarly { get; } = new ModSetting<bool>(ReleaseDefaults.ExpertsClockOffEarly, ModSettingDescriptor.CreateLocalized("BL.Setting.ClockOff"));
        public ModSetting<bool> StatsGiveBonuses { get; } = new ModSetting<bool>(ReleaseDefaults.StatsGiveBonuses, ModSettingDescriptor.CreateLocalized("BL.Setting.Stats"));
        public ModSetting<bool> InjuryScaling { get; } = new ModSetting<bool>(ReleaseDefaults.InjuryScaling, ModSettingDescriptor.CreateLocalized("BL.Setting.Injury"));
        public ModSetting<bool> KeystoneTitle { get; } = new ModSetting<bool>(ReleaseDefaults.KeystoneTitle, ModSettingDescriptor.CreateLocalized("BL.Setting.Keystone"));
        public ModSetting<bool> Schools { get; } = new ModSetting<bool>(ReleaseDefaults.Schools, ModSettingDescriptor.CreateLocalized("BL.Setting.Schools"));
        public ModSetting<int> StudyDayHours { get; } = new ModSetting<int>(ReleaseDefaults.StudyDayHours, ModSettingDescriptor.CreateLocalized("BL.Setting.StudyDayHours"));
        protected override void OnAfterLoad()
        {
            StatsGiveBonuses.ValueChanged += (_, _) => Apply(); InjuryScaling.ValueChanged += (_, _) => Apply(); KeystoneTitle.ValueChanged += (_, _) => Apply();
            Schools.ValueChanged += (_, _) => Apply(); StudyDayHours.ValueChanged += (_, _) => Apply();
            Apply(); ExpertsClockOffEarly.ValueChanged += (_, _) => Apply(); LibraryStudy.ValueChanged += (_, _) => Apply(); ExpertiseTracking.ValueChanged += (_, _) => Apply(); DebugLog.ValueChanged += (_, _) => Apply();
        }
        private void Apply() => ShadowSettings.Set(ExpertiseTracking.Value, DebugLog.Value, LibraryStudy.Value, ExpertsClockOffEarly.Value,
            StatsGiveBonuses.Value, InjuryScaling.Value, KeystoneTitle.Value, Schools.Value, System.Math.Max(1, System.Math.Min(24, StudyDayHours.Value)));
    }
}
