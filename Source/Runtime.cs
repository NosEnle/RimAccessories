using System.Runtime.CompilerServices;
using Verse.AI;

namespace RimAccessories;
internal sealed class History
{
    internal List<int> Order = new(), ToStore = new();
    internal int Rev = -1;
    internal bool Dirty = true, Pending, Warned;
    internal Loadout View;
    internal void UpdateList(IEnumerable<int> ids)
    {
        var worn = ids.ToList();
        Order.RemoveAll(i => !worn.Contains(i));
        foreach (int id in worn)
            if (!Order.Contains(id))
                Order.Add(id);
    }

    internal Loadout Get(Pawn p)
    {
        if (!Dirty && Rev == Revision && View != null)
            return View;
        var v = new Loadout();
        var worn = p.apparel.WornApparel;
        UpdateList(worn.Select(a => a.thingIDNumber));
        foreach (var s in Active.Slots)
            v.Caps[s.Id] = Anatomy.Cap(p, s);
        foreach (var id in Order)
        {
            var item = worn.Find(a => a.thingIDNumber == id);
            if (item != null && RuleFor(item.def)is Rule r)
            {
                v.Add(item, Keys[item.def], r);
                if (r.Append && !ApparelUtility.HasPartsToWear(p, item.def))
                    v.MissingCoverage.Add(Keys[item.def]);
            }
        }

        Pending = v.Entries.Any(x => v.Over(x.key, x.rule));
        if (!Pending)
            Warned = false;
        View = v;
        Dirty = false;
        Rev = Revision;
        return v;
    }
}

internal static class Runtime
{
    static readonly ConditionalWeakTable<Pawn, History> Data = new();
    internal static History State(Pawn p) => Data.GetOrCreateValue(p);
    internal static void Mark(Pawn p)
    {
        if (p != null && Data.TryGetValue(p, out var h))
            h.Dirty = true;
    }

    internal static void Record(Pawn p, Apparel a, bool add)
    {
        if (!Ready || !Human(p) || Scribe.mode != LoadSaveMode.Inactive)
            return;
        var h = State(p);
        if (add && h.Order.Count == 0)
            h.UpdateList(p.apparel.WornApparel.Select(x => x.thingIDNumber));
        h.Order.Remove(a.thingIDNumber);
        if (add)
            h.Order.Add(a.thingIDNumber);
        h.Dirty = true;
        Api.Notify(p, a, add);
    }

    internal static bool Forced(Pawn p, Apparel a) => p.outfits?.forcedHandler?.IsForced(a) == true;
    internal static bool Protected(Pawn p, Apparel a) => p.apparel.IsLocked(a) || Forced(p, a) || a.def.destroyOnDrop;
    internal static bool Manage(Pawn p) => Human(p) && p.Spawned && !p.Dead && (p.IsColonistPlayerControlled || p.IsSlaveOfColony || p.IsPrisonerOfColony);
    internal static bool Free(Pawn p) => Manage(p) && !p.Drafted && !p.Downed && !p.InMentalState && p.Awake() && !p.stances.FullBodyBusy && !p.IsBurning() && p.CurJobDef != JobDefOf.Wear && p.CurJobDef != JobDefOf.RemoveApparel && p.CurJobDef != JobDefOf.ForceTargetWear && p.CurJob?.playerForced != true;
    internal static bool Allow(Pawn p, ThingDef def)
    {
        var r = RuleFor(def);
        return r == null || !Human(p) || PawnGenerator.IsBeingGenerated(p) || State(p).Get(p).Fits(r, Keys[def]);
    }

    internal static bool Stow(Pawn p, Apparel a)
    {
        if (a.def.destroyOnDrop || p.inventory?.innerContainer == null || !p.apparel.Wearing(a))
            return false;
        if (!p.apparel.GetDirectlyHeldThings().TryTransferToContainer(a, p.inventory.innerContainer, false))
            return false;
        var h = State(p);
        h.ToStore.Add(a.thingIDNumber);
        h.Dirty = true;
        return true;
    }

    internal static void Tick(Pawn p)
    {
        if (!Ready || !Human(p) || !p.Spawned || p.Dead)
            return;
        if (Active.Rules.Count == 0 && !Data.TryGetValue(p, out _))
            return;
        var h = State(p);
        if (Active.Rules.Count == 0 && h.ToStore.Count == 0)
            return;
        if (h.Rev == Revision && !h.Dirty && !h.Pending && h.ToStore.Count == 0)
            return;
        if (!Free(p))
            return;
        // Release only our own transferred item, never unload the rest of the inventory.
        if (p.inventory != null)
            for (int i = h.ToStore.Count - 1; i >= 0; i--)
            {
                var bag = p.inventory.innerContainer;
                Thing t = bag.FirstOrDefault(a => a.thingIDNumber == h.ToStore[i]);
                if (t == null || bag.TryDrop(t, p.Position, p.Map, ThingPlaceMode.Near, out Thing dropped))
                    h.ToStore.RemoveAt(i);
            }

        if (Active.Rules.Count == 0)
            return;
        var v = h.Get(p);
        if (!h.Pending)
            return;
        var a = v.Victim(x => Protected(p, x), out bool any);
        if (a != null && Stow(p, a))
        {
            h.Warned = false;
            return;
        }

        if (any && !h.Warned)
        {
            h.Warned = true;
            Messages.Message(p.LabelShort + ": " + v.Issue(p) + " · " + T("RA_LockedOrCannotSafelyRemove", "Locked or cannot safely remove"), p, MessageTypeDefOf.CautionInput, false);
        }
    }
}
