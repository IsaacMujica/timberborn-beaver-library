using System;
using System.Collections.Generic;
using BeaverLibrary;
static class StatEffectsTests
{
    internal static void Run(Action<bool, string> check)
    {
        float[] percent = { 0, .01f, .04f, .09f };
        for (int k = 0; k <= 3; ++k)
        {
            check(StatEffects.Percent(k) == percent[k], "stat percent " + k);
            float delta = StatEffects.CarryDelta(k, 14);
            check((int)(14 * Math.Round(1f + delta, 2)) == 14 + k, "float stock carry " + k);
            check((int)(14 * Math.Round(1d + delta, 2)) == 14 + k, "double stock carry " + k);
            if (k != 0)
            {
                float previous = BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(delta) - 1);
                check((int)(14 * Math.Round(1f + previous, 2)) < 14 + k || (int)(14 * Math.Round(1d + previous, 2)) < 14 + k, "minimal safe carry float " + k);
            }
        }
        // Expected table independent of the implementation's points-squared formula.
        for (int level = 0; level <= 10; ++level)
        for (int strength = 0; strength <= 3; ++strength)
            check(Math.Abs(StatEffects.InjuryFactor(level, strength) - (1 - level * .05) * (1 - percent[strength])) < 1e-7,
                "injury table L" + level + " S" + strength);
        // Beaver Kit's Bonuses.Set replaces a key's value; the ledger's remove-then-add must end on the wanted value.
        var kit = new Dictionary<string, float>();
        var kitLedger = new AppliedStatBonuses();
        var kitStats = new BeaverStats { Intelligence = 2, Strength = 1, Stamina = 3 };
        foreach (var on in new[] { true, true, false, true })
        {
            kitLedger.Set(kitStats, on, 14, (id, d) => kit[id] = d, (id, _) => kit[id] = 0);
            check(Math.Abs((kit.TryGetValue("WorkingSpeed", out var w) ? w : 0) - (on ? .04f : 0)) < 1e-7
                && Math.Abs((kit.TryGetValue("MovementSpeed", out var m) ? m : 0) - (on ? .09f : 0)) < 1e-7, "kit replace semantics " + on);
            kitStats.Intelligence = 2;
        }
        foreach (var stats in new[] { new BeaverStats(), new BeaverStats { Intelligence = 3, Strength = 2 },
            new BeaverStats { Intelligence = 3, Strength = 2, Stamina = 1 }, new BeaverStats { Intelligence = 2, Strength = 2, Stamina = 2 } })
            check(stats.Keystone == (stats.Total == 6), "Keystone total " + stats.Total);

        var totals = new Dictionary<string, float>(); int adds = 0, removes = 0;
        float Total(string id) => totals.TryGetValue(id, out var value) ? value : 0;
        void Add(string id, float d) { totals[id] = Total(id) + d; ++adds; }
        void Remove(string id, float d) { totals[id] = Total(id) - d; ++removes; }
        var data = new KnowledgeData { Stats = new BeaverStats { Intelligence = 2, Strength = 2, Stamina = 2 } };
        data.Start(0);
        var statsLedger = new AppliedStatBonuses(); var expertise = new AppliedWorkSpeed();
        void Sync(bool enabled = true) => statsLedger.Set(data.Stats, enabled, 14, Add, Remove);
        Sync(false); check(adds == 0 && removes == 0, "all effects off touches no stock bonus");
        expertise.Set(.25f, d => Add("WorkingSpeed", d), d => Remove("WorkingSpeed", d));
        Sync(); Sync();
        check(adds == 6 && removes == 0, "five stats and expertise applied once");
        check(Math.Abs(Total("WorkingSpeed") - .29f) < 1e-7, "intelligence and expertise sources coexist");
        check(Total("GrowthSpeed") == .04f && Total("LifeExpectancy") == .04f, "kit stamina includes growth and life");
        data.Stats.Intelligence = 3; data.Stats.Strength = 1; Sync();
        check(adds == 8 && removes == 2, "changed sources replace only their exact deltas");
        expertise.Set(0, d => Add("WorkingSpeed", d), d => Remove("WorkingSpeed", d));
        check(Math.Abs(Total("WorkingSpeed") - .09f) < 1e-7, "removing expertise preserves intelligence");
        Sync(false); Sync(false);
        foreach (var pair in totals) check(Math.Abs(pair.Value) < 1e-7, "disable removes stat source " + pair.Key);
        Sync();
        // Runtime ledgers aren't serialized. A new game bonus manager and ledger both begin empty.
        data = KnowledgeData.Decode(data.Encode()); totals.Clear(); statsLedger = new AppliedStatBonuses(); Sync();
        int reloadedAdds = adds; Sync(); check(adds == reloadedAdds, "reload reapplies each source once");
        check(Math.Abs(Total("WorkingSpeed") - .09f) < 1e-7, "reload retains saved stat amounts");
        // An adult can already have initialized with a different roll before the factory postfix.
        var childStats = data.Stats;
        var adultData = KnowledgeData.Decode(data.Encode());
        var adultTotals = new Dictionary<string, float>(); var adultLedger = new AppliedStatBonuses();
        void AdultAdd(string id, float d) => adultTotals[id] = (adultTotals.TryGetValue(id, out var v) ? v : 0) + d;
        void AdultRemove(string id, float d) => adultTotals[id] -= d;
        adultLedger.Set(new BeaverStats { Intelligence = 1, Stamina = 1 }, true, 14, AdultAdd, AdultRemove);
        adultLedger.Set(adultData.Stats, true, 14, AdultAdd, AdultRemove);
        statsLedger.Set(childStats, false, 14, Add, Remove);
        statsLedger.Set(childStats, false, 14, Add, Remove); // child deletion after transfer
        foreach (var pair in totals) check(Math.Abs(pair.Value) < 1e-7, "transfer removes child " + pair.Key);
        check(Math.Abs(adultTotals["WorkingSpeed"] - .09f) < 1e-7, "adult replaces temporary intelligence roll");
        check(adultTotals["GrowthSpeed"] == .04f && adultTotals["LifeExpectancy"] == .04f, "adult receives stamina once");
        adultLedger.Set(null, false, 0, AdultAdd, AdultRemove);
        foreach (var pair in adultTotals) check(Math.Abs(pair.Value) < 1e-7, "adult deletion clears " + pair.Key);
        totals.Clear(); adultTotals.Clear(); statsLedger = new AppliedStatBonuses(); adultLedger = new AppliedStatBonuses();
        statsLedger.Set(childStats, true, 0, Add, Remove);
        check(Total("CarryingCapacity") == 0 && Total("GrowthSpeed") == .04f, "kit without carrier still gets stamina");
        adultLedger.Set(adultData.Stats, true, 14, AdultAdd, AdultRemove);
        statsLedger.Set(childStats, false, 0, Add, Remove);
        check((int)(14 * Math.Round(1f + adultTotals["CarryingCapacity"], 2)) == 15, "new adult receives carry using adult spec");
        check(Total("GrowthSpeed") == 0, "carrierless child cleanup");
        totals.Clear(); statsLedger = new AppliedStatBonuses();
        Add("WorkingSpeed", .2f); // stock wellbeing
        expertise.Set(.25f, d => Add("WorkingSpeed", d), d => Remove("WorkingSpeed", d));
        Sync(); Sync(false);
        check(Math.Abs(Total("WorkingSpeed") - .45f) < 1e-7, "disabling stats preserves expertise and stock wellbeing");
        Console.WriteLine("Stats: separate sources, toggles/change/delete/reload/kit transfer, carry k=0..3, injury L0..10/S0..3, scopes, Keystone");
    }
}
