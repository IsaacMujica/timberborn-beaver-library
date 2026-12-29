using System;
namespace BeaverLibrary
{
    /// <summary>
    /// Reads Beaver Engineering 0.4.0.0's BeaverEngineering.Api.Motors.Drives(BaseComponent workplace) by reflection.
    /// Resolved once and cached; missing type/method means always false. Never throws.
    /// </summary>
    internal static class EngineeringLink
    {
        private static bool _resolved;
        private static Func<object, bool> _drives;
        internal static Func<object, bool> FindDrives(Type type) => EngineeringLinkLogic.FindDrives(type);
        internal static bool Drives(object workplace)
        {
            if (workplace == null) return false;
            try
            {
                if (!_resolved)
                {
                    _resolved = true;
                    foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        var type = assembly.GetType("BeaverEngineering.Api.Motors", false);
                        if (type == null) continue;
                        _drives = FindDrives(type);
                        break;
                    }
                }
                return _drives != null && _drives(workplace);
            }
            catch (Exception e)
            {
                _drives = null;
                _resolved = true;
                try { ShadowLog.Once("engineering link", e); }
                catch { }
                return false;
            }
        }
    }
}
