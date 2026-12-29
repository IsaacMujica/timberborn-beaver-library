using System;
using System.Reflection;
namespace BeaverLibrary
{
    internal static class EngineeringLinkLogic
    {
        internal static Func<object, bool> FindDrives(Type type)
        {
            var m = type?.GetMethod("Drives", BindingFlags.Public | BindingFlags.Static);
            if (m == null || m.ReturnType != typeof(bool) || m.GetParameters().Length != 1) return null;
            return o => (bool)m.Invoke(null, new[] { o });
        }
        internal static bool FullShift(bool checkbox, bool motorDriven) => checkbox || motorDriven;
    }
}
