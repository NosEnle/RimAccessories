namespace RimAccessories;
internal static class Anatomy
{
    internal static int Count(Amount n, IEnumerable<int> available)
    {
        int i = 0, total = 0;
        foreach (var x in available)
        {
            if (i == n.Limbs)
                break;
            total += Math.Clamp(x, 0, n.Units);
            i++;
        }

        return total;
    }

    static bool Restored(HediffSet set, BodyPartRecord part)
    {
        // Only an ancestor prosthesis above a missing descendant restores it.
        for (var b = part; b != null; b = b.parent)
            if (set.HasDirectlyAddedPartFor(b))
                return true;
        return false;
    }

    static bool Present(HediffSet set, BodyPartRecord part)
    {
        if (Restored(set, part))
            return true;
        for (var b = part; b != null; b = b.parent)
            if (set.PartIsMissing(b))
                return false;
        return true;
    }

    static IEnumerable<BodyPartRecord> Below(BodyPartRecord root)
    {
        foreach (var b in root.parts)
        {
            yield return b;
            foreach (var c in Below(b))
                yield return c;
        }
    }

    static IEnumerable<int> Available(Pawn p, Slot s, int units)
    {
        var set = p.health.hediffSet;
        foreach (var part in p.RaceProps.body.AllParts)
        {
            if (part.def.defName != s.Part || !Present(set, part))
                continue;
            if (s.Child.NullOrEmpty() || Restored(set, part))
            {
                yield return units;
                continue;
            }

            var children = Below(part).Where(b => b.def.defName == s.Child).ToList();
            // Races without explicit fingers use the intact hand as the unit.
            yield return children.Count == 0 && s.Id == "RA_Ring" ? units : children.Count(b => Present(set, b));
        }
    }

    internal static int Cap(Pawn p, Slot s)
    {
        var n = Active.Get(s, p.def.defName);
        if (n.Total == 0)
            return 0;
        if (Api.CapacityProviders.TryGetValue(s.Id, out var fn))
        {
            try
            {
                return Math.Clamp(fn(p, n.Units, n.Limbs), 0, n.Total);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[RimAccessories] " + e, 774023);
            }
        }

        if (s.Free)
            return n.Total;
        return Count(n, Available(p, s, n.Units).OrderByDescending(x => x));
    }
}

internal sealed class Loadout
{
    internal readonly HashSet<string> MissingCoverage = new();
    internal readonly Dictionary<string, int> Caps = new(), Used = new(), Copies = new();
    internal readonly List<(Apparel item, string key, Rule rule)> Entries = new();
    internal static void Add(Dictionary<string, int> counts, string key, int delta) => counts[key] = counts.GetValueOrDefault(key) + delta;
    internal bool Fits(Rule r, string key)
    {
        if (r.Limit > 0 && Copies.GetValueOrDefault(key) >= r.Limit)
            return false;
        foreach (var kv in r.Costs)
            if (Used.GetValueOrDefault(kv.Key) + kv.Value > Caps.GetValueOrDefault(kv.Key))
                return false;
        return true;
    }

    internal void Add(Apparel a, string key, Rule r)
    {
        Entries.Add((a, key, r));
        Add(Copies, key, 1);
        foreach (var kv in r.Costs)
            Add(Used, kv.Key, kv.Value);
    }

    internal bool Excess(string id) => Used.GetValueOrDefault(id) > Caps.GetValueOrDefault(id);
    internal bool Over(string key, Rule r) => MissingCoverage.Contains(key) || (r.Limit > 0 && Copies[key] > r.Limit) || r.Costs.Keys.Any(Excess);
    internal Apparel Victim(Func<Apparel, bool> locked, out bool any)
    {
        any = false;
        for (int i = Entries.Count - 1; i >= 0; i--)
        {
            var x = Entries[i];
            if (!Over(x.key, x.rule))
                continue;
            any = true;
            if (!locked(x.item))
                return x.item;
        }

        return null;
    }

    internal string Issue(Pawn p)
    {
        var reasons = new List<string>();
        if (MissingCoverage.Count > 0)
            reasons.Add(T("RA_MissingOriginalCoverage", "Missing original coverage ×") + Entries.Count(e => MissingCoverage.Contains(e.key)));
        foreach (var kv in Used)
            if (Excess(kv.Key))
            {
                var s = Active.FindSlot(kv.Key);
                reasons.Add(s.Title + " +" + (kv.Value - Caps[kv.Key]) + " · " + (Caps[kv.Key] < Active.Get(s, p.def.defName).Total ? T("RA_MissingPart", "Missing part") : T("RA_SlotLimit", "Slot limit")));
            }

        foreach (var x in Entries.DistinctBy(x => x.key))
            if (x.rule.Limit > 0 && Copies[x.key] > x.rule.Limit)
                reasons.Add(x.item.def.LabelCap + " +" + (Copies[x.key] - x.rule.Limit) + " · " + T("RA_CopyLimit", "Copy limit"));
        return string.Join(" / ", reasons);
    }
}
