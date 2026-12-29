using System;
using System.IO;
using System.Text.RegularExpressions;
// Unload after a kit grows up (0.8.6: "remove stats on unload" / "remove speed on unload" NREs). The game-side types
// cannot run here, so this pins the source contract: Unload never touches beaver bonuses, and the Kit grow-up handler
// removes the kit's bonuses and forgets the kit before the game deletes it.
static class UnloadContractTests
{
    static string Source(string file) => File.ReadAllText(SourcePath(file));
    static string SourcePath(string file)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, "library-mod", "code", "src", file);
            if (File.Exists(path)) return path;
            path = Path.Combine(dir.FullName, "src", file);
            if (File.Exists(path)) return path;
        }
        throw new FileNotFoundException(file);
    }
    static string Body(string source, string signature)
    {
        int start = source.IndexOf(signature, StringComparison.Ordinal);
        if (start < 0) return "";
        int open = source.IndexOf('{', start), depth = 0;
        for (int i = open; i < source.Length; ++i)
        {
            if (source[i] == '{') ++depth;
            else if (source[i] == '}' && --depth == 0) return source.Substring(open, i - open + 1);
        }
        return "";
    }
    internal static void Run(Action<bool, string> check)
    {
        string unload = Body(Source("KnowledgeService.cs"), "public void Unload()");
        string code = Regex.Replace(unload, @"//[^\n]*", "");
        check(unload.Length > 0, "unload contract: KnowledgeService.Unload found");
        check(!code.Contains("RefreshStats") && !code.Contains("RemoveSpeed") && !code.Contains("BonusManager"),
            "unload contract: Unload does not touch beaver bonuses (destroyed kits threw NREs)");
        check(code.Contains("_beavers.Clear()"), "unload contract: Unload still clears the beaver set");
        check(code.TrimStart('{', ' ', '\r', '\n').StartsWith("Unloading = true;"), "unload contract: Unloading flag is set first in Unload");
        string beaver = Source("BL_BeaverKnowledge.cs");
        foreach (var m in new[] { "internal void RefreshStats(", "internal void RefreshGoal(", "internal void RemoveSpeed()" })
            check(Body(beaver, m).Contains("Service.Unloading"), "unload contract: " + m + " skips bonus calls while unloading");
        check(Body(Source("KnowledgeService.cs"), "internal void Sync(").Contains("Unloading"), "unload contract: Sync skips while unloading");
        string grew = Body(Source("KnowledgeService.cs"), "internal void GrewUp(");
        int remove = grew.IndexOf("source.RefreshStats(true)", StringComparison.Ordinal);
        int speed = grew.IndexOf("source.RemoveSpeed()", StringComparison.Ordinal);
        int forget = grew.IndexOf("Forget(source)", StringComparison.Ordinal);
        int register = grew.IndexOf("Register(target)", StringComparison.Ordinal);
        int sync = grew.IndexOf("Sync(target)", StringComparison.Ordinal);
        check(register >= 0 && sync > register && remove > sync,
            "grow-up contract: adult registered, then synced (stat and speed bonuses applied) before the kit is dropped");
        check(remove >= 0 && speed > remove && forget > speed,
            "unload contract: grow-up removes kit stats and speed, then forgets the kit");
        // Kit guard: only KitCalls names Beaver Kit types, so a missing BeaverKit.dll never breaks a JIT elsewhere.
        string kit = Source("Kit.cs");
        int calls = kit.IndexOf("internal static class KitCalls", StringComparison.Ordinal);
        check(calls > 0 && !kit.Substring(0, calls).Contains("global::BeaverKit") && !kit.Substring(0, calls).Contains("using BeaverKit"),
            "kit guard: class Kit itself never names a Beaver Kit type");
        foreach (var f in System.IO.Directory.GetFiles(System.IO.Path.GetDirectoryName(SourcePath("Kit.cs")), "*.cs", System.IO.SearchOption.AllDirectories))
            if (System.IO.Path.GetFileName(f) != "Kit.cs")
                check(!Regex.IsMatch(System.IO.File.ReadAllText(f), @"\bBeaverKit\.|using BeaverKit;"), "kit guard: no Beaver Kit type outside Kit.cs: " + System.IO.Path.GetFileName(f));
        foreach (var gone in new[] { "WorkerHoursPatch", "WorkerDecisionPatch", "WorkerHoursAwakePatch", "WorkshopInjuryScopePatch",
            "InjuryProbabilityPatch", "KeystoneTitlePatch", "AdultFromChildPatch", "CreatedAdultPatch", "StartingBeaversPatch" })
            foreach (var f in System.IO.Directory.GetFiles(System.IO.Path.GetDirectoryName(SourcePath("Kit.cs")), "*.cs", System.IO.SearchOption.AllDirectories))
                check(!System.IO.File.ReadAllText(f).Contains(gone), "kit move: replaced patch " + gone + " is gone from " + System.IO.Path.GetFileName(f));
    }
}
