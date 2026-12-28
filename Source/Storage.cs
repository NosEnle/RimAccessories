using static RimAccessories.Controls;

namespace RimAccessories;

// A snapshot is built only on demand. A physical stack can be visible through
// a slot group, a building and the map's item list at the same time.
internal sealed class Stock
{
    internal sealed record Entry(Apparel Item, string Source, IntVec3 Location, Building Holder);
    internal readonly List<Entry> Entries = new();
    readonly HashSet<Apparel> seen = new(ReferenceEqualityComparer.Instance);
    readonly string slot;
    internal Stock(string slot = null) => this.slot = slot;

    internal void Add(Thing thing, string source, IntVec3 location, Building holder = null)
    {
        if (thing is not Apparel piece || piece.Destroyed || seen.Contains(piece) || !Include(piece.def))
            return;
        if (slot != null && RuleFor(piece.def)?.Costs.ContainsKey(slot) != true)
            return;
        seen.Add(piece);
        Entries.Add(new Entry(piece, source, location, holder));
    }

    internal static bool StorageBuilding(Building b) =>
        b is IStoreSettingsParent or IHaulSource or IApparelSource or IHaulDestination ||
        b.GetType().FullName is "MagicStorage.Building_StorageUnit" or "MagicStorage.Building_StorageCore";

    internal void ReadContainer(Building b, string source = null)
    {
        if (!StorageBuilding(b))
            return;
        var contents = (b as IThingHolder)?.GetDirectlyHeldThings();
        var searchable = (b as ISearchableContents)?.SearchableContents;
        if (contents == null && searchable == null)
            return;
        var label = source ?? b.LabelCap.ToString();
        if (contents != null)
            foreach (var t in contents)
                Add(t, label, b.Position, b);
        if (searchable != null && searchable != contents)
            foreach (var t in searchable)
                Add(t, label, b.Position, b);
    }

    internal static Stock Read(Map map, string slot = null)
    {
        var stock = new Stock(slot);
        foreach (var group in map.haulDestinationManager.AllGroupsListForReading)
        {
            if (group.parent is Building building && building.Faction != Faction.OfPlayer)
                continue;
            string label = group.parent.SlotYielderLabel();
            foreach (var thing in group.HeldThings)
                if (thing is Apparel && thing.Spawned && thing.Map == map && !thing.Position.Fogged(map))
                    stock.Add(thing, label, thing.Position);
        }
        foreach (var b in map.listerBuildings.allBuildingsColonist)
        {
            if (!b.Spawned || b.Map != map || b.Position.Fogged(map))
                continue;
            try { stock.ReadContainer(b); }
            catch (Exception ex)
            {
                Log.WarningOnce("[RimAccessories] Cannot read " + b.def.defName + ": " + ex.Message, b.def.shortHash + 739811);
            }
        }

        // Preserve loose items in the wear picker. The inventory view only
        // shows stored items, even when the general item list includes them.
        if (slot != null)
        {
            string ground = T("RA_OnGround", "On the ground");
            foreach (var thing in map.listerThings.ThingsInGroup(ThingRequestGroup.Apparel))
                if (thing is Apparel && thing.Spawned && thing.Map == map && !thing.Position.Fogged(map))
                    stock.Add(thing, ground, thing.Position);
        }
        stock.Entries.Sort((a, b) => string.Compare(a.Item.def.label, b.Item.def.label, StringComparison.CurrentCulture));
        return stock;
    }
}

internal static class StockBrowser
{
    internal static string Title => T("RA_Stock", "Stock");
    internal static void Open(Map map, Pawn pawn = null, Slot slot = null)
    {
        if (map == null)
            return;
        Vector2 scroll = default;
        string query = "", previous = null;
        var rows = Stock.Read(map, slot?.Id).Entries;
        var filtered = new List<(string heading, Stock.Entry row)>();
        string region = "", regionLabel = T("RA_AllRegions", "All regions");
        int count = rows.Count;
        string title = T("RA_ColonyStock", "Colony storage") + (slot == null ? "" : " · " + slot.Title + " · " + pawn.LabelShort);
        EditorWindow.Open(730, 548, (rect, close) =>
        {
            float w = rect.width;
            L(0, 0, w - 36, title + "   " + count + " / " + rows.Count, Mint);
            string text = Widgets.TextField(new Rect(0, 38, w - 310, 31), query, 100);
            if (text.Length == 0)
                L(8, 38, w - 326, T("RA_StockSearch", "Item name, defName or storage area"), Muted);
            if (B(w - 302, 38, 180, regionLabel))
            {
                void Pick(string id, string label)
                {
                    region = id;
                    regionLabel = label;
                    previous = null;
                }
                string all = T("RA_AllRegions", "All regions");
                var choices = new List<FloatMenuOption> { new(all, () => Pick("", all)) };
                var regions = rows.Select(e => Coverage.Of(e.Item.def)).ToList();
                foreach (var group in regions.SelectMany(c => c.Groups).DistinctBy(g => g.defName).OrderBy(Coverage.Name))
                {
                    string label = Coverage.Name(group) + " · " + group.defName;
                    choices.Add(new FloatMenuOption(label, () => Pick(group.defName, label)));
                }
                if (regions.Any(c => c.Groups.Length == 0))
                    choices.Add(new FloatMenuOption(Coverage.Unknown, () => Pick("?", Coverage.Unknown)));
                Menu(choices);
            }
            if (B(w - 115, 38, 115, T("RA_Refresh", "Refresh")))
            {
                rows = Stock.Read(map, slot?.Id).Entries;
                previous = null;
            }
            query = text;
            if (query != previous)
            {
                previous = query;
                filtered.Clear();
                count = 0;
                foreach (var group in GroupRows(rows, region, query.Trim()))
                {
                    count += group.Count();
                    filtered.Add((Coverage.Of(group.First().Item.def).Label + "   ·   " + group.Count(), null));
                    foreach (var entry in group)
                        filtered.Add((null, entry));
                }
                scroll = default;
            }
            if (filtered.Count == 0)
            {
                L(0, 87, w, T("RA_StockEmpty", "No matching apparel found."), Muted);
                return;
            }
            Rows(new Rect(0, 78, w, rect.height - 80), ref scroll, filtered.Count, 56, (i, y, rw) =>
            {
                var (heading, row) = filtered[i];
                if (heading != null)
                {
                    L(8, y + 13, rw - 16, heading, Mint);
                    return;
                }
                var a = row.Item;
                if (a.Destroyed)
                    return;
                float buttons = pawn == null ? 100 : 207;
                Widgets.ThingIcon(new Rect(4, y + 6, 42, 42), a);
                L(54, y + 1, rw - 60 - buttons, a.LabelCap.ToString() + "   " + Desc(RuleFor(a.def)), null, 26);
                L(54, y + 26, rw - 60 - buttons, row.Source + "  (" + row.Location.x + ", " + row.Location.z + ")", Muted, 25);
                TooltipHandler.TipRegion(new Rect(2, y, 48, 55), a.def.defName + "\n" + a.HitPoints + " / " + a.MaxHitPoints);
                if (B(rw - buttons, y + 12, 98, T("RA_Information", "Information")))
                    Find.WindowStack.Add(new Dialog_InfoCard(a));
                if (pawn == null)
                    return;
                if (!a.Spawned && a.ParentHolder is not IApparelSource)
                {
                    L(rw - 102, y + 12, 102, T("RA_WithdrawFirst", "Withdraw first"), Muted);
                    return;
                }
                if (B(rw - 102, y + 12, 102, T("RA_Wear", "Wear")))
                    GearActions.TryWear(pawn, a, slot, close);
            });
        });
    }

    internal static IEnumerable<IGrouping<string, Stock.Entry>> GroupRows(IEnumerable<Stock.Entry> entries, string region, string q) =>
        entries.Where(e => Coverage.Of(e.Item.def).Matches(region) && Matches(e, q))
            .GroupBy(e => Coverage.Of(e.Item.def).Key)
            .OrderBy(group => group.Key, StringComparer.Ordinal);

    internal static bool Matches(Stock.Entry row, string q) =>
        q.Length == 0 || row.Item.def.defName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
        row.Item.def.label?.Contains(q, StringComparison.CurrentCultureIgnoreCase) == true ||
        row.Source?.Contains(q, StringComparison.CurrentCultureIgnoreCase) == true ||
        Coverage.Of(row.Item.def).Label.Contains(q, StringComparison.CurrentCultureIgnoreCase) ||
        Coverage.Of(row.Item.def).Key.Contains(q, StringComparison.OrdinalIgnoreCase);
}
