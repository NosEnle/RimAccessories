using Verse.AI;
using HarmonyLib;
using static RimAccessories.Controls;

namespace RimAccessories;
[HarmonyPatch(typeof(InspectTabBase), "DoTabGUI")]
internal static class SidePanel
{
    // A repeated category owns its last row even when that row is partial.
    internal static void EndRow(ref int column, ref float y, int step)
    {
        if (column == 0)
            return;
        column = 0;
        y += step;
    }

    const int WindowId = 751309062;
    static readonly Func<InspectTabBase, Rect> Bounds = AccessTools.MethodDelegate<Func<InspectTabBase, Rect>>(AccessTools.PropertyGetter(typeof(InspectTabBase), "TabRect"));
    static Vector2 scroll;
    static int lastPawn = -1;
    static readonly Color[] Quality =
    {
        new(.53f, .49f, .45f),
        new(.75f, .68f, .6f),
        new(.74f, .77f, .8f),
        new(.45f, .9f, .55f),
        new(.36f, .69f, 1),
        new(.82f, .5f, 1),
        new(1, .68f, .22f)
    };
    static void Postfix(InspectTabBase __instance)
    {
        if (!Ready || __instance is not ITab_Pawn_Gear && __instance.labelKey != "TabGear")
            return;
        var p = Find.Selector?.SingleSelectedThing as Pawn;
        if (!Human(p) || p.Dead)
            return;
        Rect tab = Bounds(__instance);
        float x = tab.xMax + 2, w = Math.Min(UI.screenWidth - x, Pref.Width), y = Math.Max(0, tab.y), h = Math.Min(UI.screenHeight, tab.yMax) - y;
        if (h < 125)
            return;
        // Keep a scrollable strip on extremely narrow screens.
        if (w < 90)
        {
            w = Math.Min(112, UI.screenWidth);
            x = UI.screenWidth - w;
        }

        if (lastPawn != p.thingIDNumber)
        {
            scroll = default;
            lastPawn = p.thingIDNumber;
        }

        Find.WindowStack.ImmediateWindow(WindowId, new Rect(x, y, w, h), WindowLayer.GameUI, () =>
        {
            if (!p.Destroyed && Human(p))
                Draw(p, w, h);
        }, true, false, 1f);
    }

    static void Draw(Pawn p, float w, float h)
    {
        var old = Text.Font;
        var anchor = Text.Anchor;
        try
        {
            Text.Font = GameFont.Small;
            if (w >= 175)
                L(10, 3, w - 108, T("RA_Rimaccessories", "RimAccessories") + "  ·  " + p.LabelShort, Mint);
            if (B(w - 94, 2, 86, StockBrowser.Title))
                StockBrowser.Open(p.Map, Runtime.Manage(p) && p.IsColonistPlayerControlled ? p : null);
            if (Items.Count == 0)
            {
                Widgets.Label(new Rect(10, 45, w - 20, h - 50), T("RA_ChooseScanGearInTheMod", "Choose Scan gear in the mod settings first."));
                return;
            }

            var view = Runtime.State(p).Get(p);
            var worn = p.apparel.WornApparel.Where(a => Keys.ContainsKey(a.def)).ToList();
            var other = worn.Where(a => RuleFor(a.def) == null).ToList();
            var shared = new HashSet<Apparel>();
            var issue = view.Issue(p);
            var conflicted = new HashSet<Apparel>();
            foreach (var a in worn)
            {
                foreach (var b in p.apparel.WornApparel)
                {
                    if (a == b)
                        continue;
                    if (!Pairs.Together(a.def, b.def, p))
                    {
                        conflicted.Add(a);
                        break;
                    }
                }
            }

            if (conflicted.Count > 0)
                issue += " " + T("RA_OriginalCoverageConflict", "Original coverage conflict ×") + conflicted.Count;
            float top = 37;
            if (issue.Length > 0)
            {
                L(9, 32, w - 18, issue, Warn);
                top += 29;
            }

            int step = Pref.Size + 5, cols = Math.Clamp((Pref.Width - 35) / step, 1, 5);
            float cw = Math.Max(Pref.Width - 32, cols * step), y = 1;
            var cells = new List<(Rect rect, Slot slot, Apparel item, bool link, bool missing, bool excess)>();
            var headings = new List<(float top, string text)>();
            var bars = new List<(float top, string id, string text, bool over)>();
            int col = 0;
            void Finish() => EndRow(ref col, ref y, step);

            bool Bar(string id, string name, string count, bool warning)
            {
                Finish();
                bool open = Pref.Expanded.Contains(id);
                bars.Add((y, id, (open ? "▼ " : "▶ ") + name + "    " + count, warning));
                y += 34;
                return open;
            }

            void Tile(Slot slot, Apparel a, bool missing = false, bool over = false)
            {
                cells.Add((new Rect(2 + col * step, y, Pref.Size, Pref.Size), slot, a, a != null && !shared.Add(a), missing, over));
                if (++col == cols)
                {
                    col = 0;
                    y += step;
                }
            }

            foreach (var s in Active.Slots)
            {
                int total = Active.Get(s, p.def.defName).Total, cap = view.Caps[s.Id], used = view.Used.GetValueOrDefault(s.Id);
                if (total == 0 && used == 0)
                    continue;
                var entries = view.Entries.Where(z => z.rule.Costs.ContainsKey(s.Id)).ToList();
                bool over = used > cap || entries.Any(e => view.Over(e.key, e.rule) || conflicted.Contains(e.item));
                bool grouped = Math.Max(total, used) > 1;
                if (grouped && !Bar(s.Id, s.Title, used + "/" + cap + (total > cap ? "  " + T("RA_Missing", "Missing") + " " + (total - cap) : ""), over))
                    continue;
                int i = 0;
                foreach (var e in entries)
                    for (int j = 0; j < e.rule.Costs[s.Id]; j++)
                    {
                        Tile(s, e.item, i >= cap && i < total, i >= cap || view.Over(e.key, e.rule) || conflicted.Contains(e.item));
                        i++;
                    }

                for (; i < total; i++)
                    Tile(s, null, i >= cap);
                if (grouped)
                    Finish();
            }

            if (Bar("$other", T("RA_OtherGear", "Other gear"), other.Count.ToString(), other.Any(conflicted.Contains)))
                foreach (var group in other.GroupBy(a => Coverage.Of(a.def).Key).OrderBy(g => g.Key, StringComparer.Ordinal))
                {
                    Finish();
                    headings.Add((y, Coverage.Of(group.First().def).Label));
                    y += 28;
                    foreach (var a in group)
                        Tile(null, a, false, conflicted.Contains(a));
                }

            Finish();
            var outer = new Rect(6, top, w - 12, h - top - 7);
            Widgets.BeginScrollView(outer, ref scroll, new Rect(0, 0, cw, y + 3));
            try
            {
                foreach (var label in headings)
                    if (label.top >= scroll.y - 28 && label.top <= scroll.y + outer.height)
                        L(5, label.top, cw - 10, label.text, Muted, 26);
                foreach (var b in bars)
                {
                    if (b.top < scroll.y - 34 || b.top > scroll.y + outer.height)
                        continue;
                    var colOld = GUI.color;
                    if (b.over)
                        GUI.color = Warn;
                    bool click = B(0, b.top, cw - 1, b.text);
                    GUI.color = colOld;
                    if (click)
                    {
                        if (!Pref.Expanded.Remove(b.id))
                            Pref.Expanded.Add(b.id);
                        Save();
                    }
                }

                foreach (var c in cells)
                    if (c.rect.yMax >= scroll.y && c.rect.y < scroll.y + outer.height)
                        DrawCell(p, c.rect, c.slot, c.item, c.link, c.missing, c.excess);
            }
            finally
            {
                Widgets.EndScrollView();
            }
        }
        finally
        {
            Text.Font = old;
            Text.Anchor = anchor;
        }
    }

    static void DrawCell(Pawn p, Rect r, Slot slot, Apparel a, bool link, bool missing, bool excess)
    {
        Color border = new(.35f, .44f, .5f);
        var old = Text.Font;
        Widgets.DrawBoxSolid(r, excess ? new Color(.39f, .10f, .09f) : missing ? new Color(.18f, .16f, .16f) : new Color(.13f, .19f, .23f));
        Text.Font = GameFont.Tiny;
        if (a != null)
        {
            if (a.TryGetQuality(out QualityCategory q))
                border = Quality[Math.Clamp((int)q, 0, 6)];
            if (!link)
                Widgets.ThingIcon(r.ContractedBy(4), a);
            else
                L(r.x, r.y, r.width, "↗", Mint, r.height, TextAnchor.MiddleCenter);
            if (a.def.useHitPoints)
            {
                float hp = (float)a.HitPoints / Math.Max(1, a.MaxHitPoints);
                Widgets.DrawBoxSolid(new Rect(r.x + 2, r.yMax - 5, (r.width - 4) * hp, 3), hp < .5f ? Warn : Mint);
            }

            string flags = (p.apparel.IsLocked(a) ? "L" : Runtime.Forced(p, a) ? "F" : "") + (a.WornByCorpse ? "†" : "") + (a.IsBurning() ? "!" : "");
            if (flags.Length > 0)
                L(r.x + 3, r.y, r.width - 5, flags, a.WornByCorpse ? Warn : Color.white, 18);
            var extra = slot == null ? string.Join(" / ", SettingsLabels(a.def)) : slot.Title + "\n" + Coverage.Of(a.def).Label;
            TooltipHandler.TipRegion(r, a.LabelCap + "\n" + extra + "\n" + a.HitPoints + " / " + a.MaxHitPoints + (link ? "\n" + T("RA_LinkedCost", "Linked cost") : "") + (missing ? "\n" + T("RA_MissingPart", "Missing part") : "") + (excess ? "\n" + T("RA_ExcessOrConflict", "Excess or conflict") : "") + (a.WornByCorpse ? "\n" + T("RA_Tainted", "Tainted") : "") + (Runtime.Forced(p, a) ? "\n" + T("RA_Forced", "Forced") : "") + (p.apparel.IsLocked(a) ? "\n" + T("RA_Locked", "Locked") : ""));
        }
        else
        {
            var msg = missing ? T("RA_MissingPart", "Missing part") : slot.Title;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(r.ContractedBy(2), msg);
            Text.Anchor = TextAnchor.UpperLeft;
            TooltipHandler.TipRegion(r, slot.Title + " · " + (missing ? msg : T("RA_ChooseGear", "Choose gear")));
        }

        Text.Font = old;
        var prev = GUI.color;
        GUI.color = excess ? Warn : border;
        Widgets.DrawBox(r, excess ? 2 : 1);
        GUI.color = prev;
        if (Mouse.IsOver(r))
            Widgets.DrawHighlight(r);
        if (Widgets.ButtonInvisible(r))
        {
            if (a != null)
                GearActions.Actions(p, a);
            else if (!missing && Runtime.Manage(p) && p.IsColonistPlayerControlled)
                GearActions.Choose(p, slot);
        }
    }

    static IEnumerable<string> SettingsLabels(ThingDef d)
    {
        foreach (var l in d.apparel.layers)
            if (l != null)
                yield return l.label ?? l.defName;
        if (d.apparel.bodyPartGroups != null)
            foreach (var g in d.apparel.bodyPartGroups)
                if (g != null)
                    yield return g.label ?? g.defName;
    }
}

internal static class GearActions
{
    internal static void Actions(Pawn p, Apparel a)
    {
        bool ok() => Runtime.Manage(p) && p.apparel.Wearing(a) && !a.Destroyed;
        var choices = new List<FloatMenuOption>
        {
            new(T("RA_Information", "Information"), () => Find.WindowStack.Add(new Dialog_InfoCard(a)))
        };
        if (ok())
        {
            if (!p.apparel.IsLocked(a))
            {
                if (p.outfits?.forcedHandler != null)
                    choices.Add(new(Runtime.Forced(p, a) ? T("RA_ClearForced", "Clear forced") : T("RA_ForceWear", "Force wear"), () =>
                    {
                        if (ok())
                            p.outfits.forcedHandler.SetForced(a, !Runtime.Forced(p, a));
                    }));
                if (!a.def.destroyOnDrop && !p.Downed && !p.InMentalState)
                {
                    choices.Add(new(T("RA_MoveToInventory", "Move to inventory"), () =>
                    {
                        if (ok() && !p.apparel.IsLocked(a))
                            Runtime.Stow(p, a);
                    }));
                    choices.Add(new(T("RA_Drop", "Drop"), () =>
                    {
                        if (ok() && !p.apparel.IsLocked(a))
                            p.apparel.TryDrop(a);
                    }));
                }
            }
            else
                choices.Add(new(T("RA_Locked", "Locked"), null));
        }

        Menu(choices);
    }

    // Use the game's wear option, including other mods' patches, rather than
    // creating an apparel instance or teleporting one to a pawn.
    static readonly Func<FloatMenuOptionProvider_Wear, Thing, FloatMenuContext, FloatMenuOption> WearOption = AccessTools.MethodDelegate<Func<FloatMenuOptionProvider_Wear, Thing, FloatMenuContext, FloatMenuOption>>(AccessTools.DeclaredMethod(typeof(FloatMenuOptionProvider_Wear), "GetSingleOptionFor", new[] { typeof(Thing), typeof(FloatMenuContext) }));
    internal static void Choose(Pawn p, Slot slot)
    {
        if (p.Downed || p.InMentalState || !p.Spawned || !p.IsColonistPlayerControlled)
            return;
        StockBrowser.Open(p.Map, p, slot);
    }

    internal static void TryWear(Pawn p, Apparel a, Slot slot, Action close)
    {
        string unavailable = T("RA_Unavailable", "Cannot wear or reach this item.");
        if (!Runtime.Manage(p) || !p.IsColonistPlayerControlled || p.Downed || p.InMentalState ||
            a.Destroyed || a.MapHeld != p.Map || a.PositionHeld.Fogged(p.Map) || a.IsForbidden(p) ||
            (slot != null && RuleFor(a.def)?.Costs.ContainsKey(slot.Id) != true) ||
            !Runtime.Allow(p, a.def) || !a.PawnCanWear(p, true) || !EquipmentUtility.CanEquip(a, p) ||
            !ApparelUtility.HasPartsToWear(p, a.def) || p.apparel.WouldReplaceLockedApparel(a))
        {
            Say(unavailable);
            return;
        }

        var provider = new FloatMenuOptionProvider_Wear();
        var current = AccessTools.Field(typeof(FloatMenuMakerMap), "currentProvider");
        var previous = current.GetValue(null);
        try
        {
            current.SetValue(null, provider);
            var context = new FloatMenuContext(new List<Pawn> { p }, a.PositionHeld.ToVector3Shifted(), p.Map);
            if (context.FirstSelectedPawn == null || !provider.SelectedPawnValid(p, context))
            {
                Say(unavailable);
                return;
            }
            if (a.Spawned)
            {
                var opt = WearOption(provider, a, context);
                if (opt == null || opt.Disabled || opt.action == null)
                {
                    Say(opt?.Label ?? unavailable);
                    return;
                }
                close();
                opt.action();
                return;
            }

            // Let JobDriver_Wear request the piece from the source. Never
            // remove items from a third-party container by hand.
            if (a.ParentHolder is Building b && b is IApparelSource source && source.ApparelSourceEnabled &&
                b.Faction == p.Faction && !b.IsForbidden(p) && !b.IsBurning() &&
                p.CanReserveAndReach(b, PathEndMode.Touch, Danger.Deadly) &&
                p.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Wear, a)))
                close();
            else
                Say(unavailable);
        }
        finally
        {
            current.SetValue(null, previous);
        }
    }
}
