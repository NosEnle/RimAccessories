using static RimAccessories.Controls;
using System.IO;

namespace RimAccessories;
internal sealed class SettingsPage
{
    int tab, last = -1;
    string query = "", mod = "", layer = "", group = "", race;
    bool showChanged = true, showOriginal = true;
    readonly HashSet<string> selected = new();
    readonly List<string> filtered = new(), visible = new();
    readonly Dictionary<string, string> headers = new();
    readonly Dictionary<string, Rule> recommendations = new();
    Vector2 scroll;
    Dictionary<string, Amount> copy;
    void Clear()
    {
        selected.Clear();
        mod = layer = group = query = "";
        scroll = default;
        last = -1;
    }

    public void Draw(Rect area)
    {
        var font = Text.Font;
        Text.Font = GameFont.Small;
        Widgets.BeginGroup(area);
        try
        {
            string[] pages =
            {
                T("RA_Gear", "Gear"),
                T("RA_Slots", "Slots"),
                T("RA_Races", "Races"),
                T("RA_Profiles", "Profiles")
            };
            float w = area.width, h = area.height;
            for (int i = 0; i < pages.Length; i++)
            {
                if (B(i * w / 4, 0, w / 4 - 4, pages[i]))
                {
                    tab = i;
                    scroll = default;
                    last = -1;
                }

                if (tab == i)
                    Widgets.DrawBoxSolid(new Rect(i * w / 4, 31, w / 4 - 4, 2), Mint);
            }

            switch (tab)
            {
                case 0:
                    Gear(w, h);
                    break;
                case 1:
                    Slots(w, h);
                    break;
                case 2:
                    Species(w, h);
                    break;
                case 3:
                    Profiles(w, h);
                    break;
            }
        }
        finally
        {
            Widgets.EndGroup();
            Text.Font = font;
        }
    }

    static string ModName(ThingDef d) => d.modContentPack?.Name ?? "Core";
    static string LayerLabel(ApparelLayerDef d) => d.label + " · " + d.defName;
    static string BodyLabel(BodyPartGroupDef d) => d.label + " · " + d.defName;
    static IEnumerable<string> Layers(ThingDef d) => d.apparel.layers.Where(v => v != null).Select(LayerLabel);
    static IEnumerable<string> Groups(ThingDef d) => Coverage.Of(d).Groups.Select(BodyLabel).DefaultIfEmpty(Coverage.Unknown);
    void Filter(float x, float y, float w, string prompt, string value, IEnumerable<string> items, Action<string> change)
    {
        if (!B(x, y, w, value == "" ? prompt : value))
            return;
        Menu(items.Distinct().OrderBy(a => a).Prepend("").Select(s => new FloatMenuOption(s == "" ? prompt : s, () =>
        {
            change(s);
            last = -1;
            scroll = default;
        })));
    }

    void Refresh()
    {
        if (last == Revision)
            return;
        last = Revision;
        filtered.Clear();
        visible.Clear();
        recommendations.Clear();
        selected.RemoveWhere(k => !Items.ContainsKey(k) || FreeWeapon(k));
        foreach (var kv in Items)
        {
            var d = kv.Value;
            if (query != "" && !(d.label ?? "").Contains(query, StringComparison.OrdinalIgnoreCase) && !d.defName.Contains(query, StringComparison.OrdinalIgnoreCase))
                continue;
            if (mod != "" && ModName(d) != mod || layer != "" && !Layers(d).Contains(layer) || group != "" && !Groups(d).Contains(group))
                continue;
            filtered.Add(kv.Key);
            if (PendingRecommendation(kv.Key) is Rule r)
                recommendations[kv.Key] = r;
        }

        headers.Clear();
        void Section(bool edited, bool expanded)
        {
            visible.Add(edited ? "+" : "-");
            if (!expanded)
                return;
            var groups = filtered.Where(k => (RuleFor(Items[k]) != null) == edited)
                .GroupBy(k => Coverage.Of(Items[k]).Key).OrderBy(g => g.Key, StringComparer.Ordinal);
            foreach (var region in groups)
            {
                string header = "#" + headers.Count;
                headers.Add(header, Coverage.Of(Items[region.First()]).Label + "   ·   " + region.Count());
                visible.Add(header);
                visible.AddRange(region.OrderBy(k => Items[k].label, StringComparer.CurrentCulture));
            }
        }
        Section(true, showChanged);
        Section(false, showOriginal);
    }

    void Gear(float w, float h)
    {
        if (B(0, 44, 122, T("RA_ScanGear", "Scan gear")))
        {
            int added = Scan();
            Clear();
            Save();
            Say(T("RA_GearFound", "Gear found") + "  " + Items.Count + " · " + T("RA_NeckAdded", "New neck assignments") + "  " + added);
        }

        string q = Widgets.TextField(new Rect(130, 44, w - 245, 30), query, 80);
        if (q != query)
        {
            query = q;
            scroll = default;
            last = -1;
        }

        if (q == "")
            L(140, 44, w - 262, T("RA_NameDefname", "Name / defName"), Muted);
        if (B(w - 108, 44, 108, T("RA_Clear", "Clear")))
            Clear();
        Filter(0, 82, w / 3 - 4, T("RA_AllMods", "All mods"), mod, Items.Values.Select(ModName), s => mod = s);
        Filter(w / 3, 82, w / 3 - 4, T("RA_AllLayers", "All layers"), layer, Items.Values.SelectMany(Layers), s => layer = s);
        Filter(2 * w / 3, 82, w / 3 - 4, T("RA_AllRegions", "All regions"), group, Items.Values.SelectMany(Groups), s => group = s);
        Refresh();
        bool all = filtered.Count > 0 && filtered.All(k => FreeWeapon(k) || selected.Contains(k));
        float bw = w / 4;
        if (B(0, 120, bw - 4, all ? T("RA_Deselect", "Deselect") : T("RA_SelectFiltered", "Select filtered")))
        {
            foreach (string id in filtered)
            {
                if (FreeWeapon(id)) continue;
                if (all)
                    selected.Remove(id);
                else
                    selected.Add(id);
            }
        }

        if (B(bw, 120, bw - 4, T("RA_EditSelected", "Edit selected") + " " + selected.Count))
            EditorWindow.EditRule(selected.ToArray());
        if (B(bw * 2, 120, bw - 4, T("RA_ResetSelected", "Reset selected")) && selected.Count > 0)
        {
            var targets = selected.ToArray();
            Confirm(T("RA_RestoreOriginalRules", "Restore original rules?") + " ×" + targets.Length, () =>
            {
                foreach (var id in targets)
                    Active.Restore(id);
                Save();
            });
        }

        if (B(bw * 3, 120, bw - 4, T("RA_ApplySuggested", "Apply suggested")))
        {
            var candidates = recommendations.Keys.Where(k => selected.Count == 0 || selected.Contains(k)).ToArray();
            if (candidates.Length == 0)
                Say(T("RA_NoSuggestionsInThisSelection", "No suggestions in this selection"));
            else
                Confirm(T("RA_ApplySuggestionsToUnchangedFilteredGear", "Apply suggestions to unchanged filtered gear? With a selection, only selected rows are affected.") + " ×" + candidates.Length, () =>
                {
                    foreach (var k in candidates)
                        ApplyDefault(k);
                    Save();
                });
        }

        bool showStock = Current.ProgramState == ProgramState.Playing && Find.CurrentMap != null;
        if (showStock && B(w - 204, 156, 94, StockBrowser.Title))
            StockBrowser.Open(Find.CurrentMap);
        L(0, 156, w - (showStock ? 210 : 110), Active.Name + "   ·   " + filtered.Count + " / " + Items.Count + "   ·   " + T("RA_GreenConfiguredBlueSuggested", "Green = configured, blue = suggested"), Muted);
        if (B(w - 105, 156, 105, T("RA_ClearPicks", "Clear picks")))
            selected.Clear();
        if (Items.Count == 0)
        {
            L(4, 205, w - 10, T("RA_ScanGearToBeginRescanningKeeps", "Scan gear to begin. Rescanning keeps your overrides."), Mint);
            return;
        }

        Rows(new Rect(0, 194, w, h - 194), ref scroll, visible.Count, 50, (i, y, rw) =>
        {
            string key = visible[i];
            if (key == "+" || key == "-")
            {
                bool changed = key == "+", open = changed ? showChanged : showOriginal;
                if (B(0, y + 6, rw, (open ? "▼ " : "▶ ") + (changed ? T("RA_Configured", "Configured") : T("RA_Original", "Original")) + "  " + filtered.Count(k => (RuleFor(Items[k]) != null) == changed)))
                {
                    if (changed)
                        showChanged = !showChanged;
                    else
                        showOriginal = !showOriginal;
                    last = -1;
                }

                return;
            }

            if (headers.TryGetValue(key, out var heading))
            {
                L(8, y + 10, rw - 16, heading, Mint);
                return;
            }

            var d = Items[key];
            bool weapon = FreeWeapon(key);
            var rule = RuleFor(d);
            bool mine = rule != null;
            if (!weapon && B(0, y + 9, 33, selected.Contains(key) ? "✓" : "□"))
            {
                if (!selected.Add(key))
                    selected.Remove(key);
            }

            Widgets.ThingIcon(new Rect(39, y + 6, 36, 36), d);
            float mid = rw * .51f;
            L(81, y, mid - 87, d.LabelCap.ToString(), null, 24);
            L(81, y + 22, mid - 87, ModName(d), Muted, 23);
            string hint = weapon ? T("RA_FreeWeapon", "Weapon · no slot or waist conflict") :
                mine ? Desc(rule) : recommendations.TryGetValue(key, out var rec) ? "→ " + Desc(rec) :
                Active.Reset.Contains(key) || NativeDefault(key) ? T("RA_UseOriginal", "Use original rules") : "—";
            L(mid, y, rw - mid - 79, hint, mine ? Mint : new Color(.56f, .78f, 1), 24);
            L(mid, y + 22, rw - mid - 79, string.Join(" / ", d.apparel.layers.Select(l => l?.label)) + " · " + Coverage.Of(d).Label, Muted, 23);
            TooltipHandler.TipRegion(new Rect(38, y, 40, 44), d.defName + "\n" + ModName(d) + "\n" + string.Join(", ", Layers(d)) + "\n" + string.Join(", ", Groups(d)));
            if (!weapon && B(rw - 74, y + 9, 72, T("RA_Edit", "Edit")))
                EditorWindow.EditRule(new[] { key });
        });
    }

    void Slots(float w, float h)
    {
        if (B(0, 45, 126, T("RA_NewSlot", "+ New slot")))
            EditorWindow.EditSlot(null);
        if (B(134, 45, 166, T("RA_RestorePresets", "Restore presets")))
        {
            Active.Deleted.Clear();
            Seed(Active);
            Save();
        }

        L(315, 45, w - 315, T("RA_UseArrowsToReorder", "Use arrows to reorder"), Muted);
        L(0, 87, 117, T("RA_PanelWidth", "Panel width"));
        Pref.Width = Step(117, 87, Pref.Width, 800, 160, 10);
        L(245, 87, 120, T("RA_CellSize", "Cell size"));
        Pref.Size = Step(365, 87, Pref.Size, 96, 36, 2);
        Rows(new Rect(0, 133, w, h - 135), ref scroll, Active.Slots.Count, 52, (i, y, rw) =>
        {
            var s = Active.Slots[i];
            var n = Active.Get(s);
            L(6, y, rw - 245, s.Title + "  ·  " + n.Total, Mint, 25);
            L(6, y + 21, rw - 245, s.Free ? T("RA_Universal", "Universal") : s.Part + "  " + n.Units + " × " + n.Limbs + (s.Child == "" ? "" : "  / " + s.Child), Muted, 26);
            void Move(int to)
            {
                if (to < 0 || to >= Active.Slots.Count)
                    return;
                Active.Slots.RemoveAt(i);
                Active.Slots.Insert(to, s);
                Save();
            }

            if (B(rw - 230, y + 9, 34, "↑"))
                Move(i - 1);
            if (B(rw - 192, y + 9, 34, "↓"))
                Move(i + 1);
            if (B(rw - 154, y + 9, 70, T("RA_Edit", "Edit")))
                EditorWindow.EditSlot(s);
            if (B(rw - 80, y + 9, 79, T("RA_Delete", "Delete")))
                Confirm(s.Title + " " + T("RA_DeleteSlotAffectedGear", "· Delete slot? Affected gear") + "  " + Active.Rules.Count(x => x.Value.Costs.ContainsKey(s.Id)), () =>
                {
                    Active.Delete(s.Id);
                    Save();
                });
        });
    }

    void Species(float w, float h)
    {
        string title = race == null ? T("RA_Global", "Global") : Races.Find(d => d.defName == race)?.LabelCap.ToString() ?? race;
        if (B(0, 46, w - 260, title))
            Menu(Races.Select(d => new FloatMenuOption(d.LabelCap + " · " + d.defName, () => race = d.defName)).Prepend(new FloatMenuOption(T("RA_Global", "Global"), () => race = null)));
        if (B(w - 254, 46, 120, T("RA_Copy", "Copy")))
            copy = Active.Snapshot(race);
        if (B(w - 128, 46, 128, T("RA_Paste", "Paste")) && copy != null)
            Confirm(T("RA_PasteInto", "Paste into") + " " + title + "?", () =>
            {
                Active.Paste(race, copy);
                Save();
            });
        bool own = race == null || Active.Races.ContainsKey(race);
        if (race != null && B(0, 85, w * .51f, own ? T("RA_IndependentInheritGlobal", "Independent · inherit global") : T("RA_InheritedEditSeparately", "Inherited · edit separately")))
        {
            if (own)
            {
                Active.Races.Remove(race);
                Active.Reset.Add("@" + race);
            }
            else
                Active.Paste(race, Active.Snapshot(null));
            Save();
            return;
        }

        if (B(w * .53f, 85, w * .47f, T("RA_ResetPresetValues", "Reset preset values")))
            Confirm(T("RA_ResetTheBuiltInSlotAmounts", "Reset the built-in slot amounts?"), () =>
            {
                var t = SlotsXml.Select(Preset).ToDictionary(s => s.Id, s => s.Default);
                Active.Paste(race, t);
                Save();
            });
        L(0, 124, w - 332, T("RA_Slot", "Slot"), Mint);
        L(w - 330, 124, 108, T("RA_PerPart", "Per part"), Mint);
        L(w - 206, 124, 105, T("RA_Parts", "Parts"), Mint);
        L(w - 80, 124, 62, T("RA_Total", "Total"), Mint);
        Rows(new Rect(0, 161, w, h - 163), ref scroll, Active.Slots.Count, 43, (i, y, rw) =>
        {
            var s = Active.Slots[i];
            var n = Active.Get(s, race);
            L(7, y, rw - 325, s.Title);
            if (!own)
            {
                L(rw - 277, y, 55, n.Units.ToString());
                if (!s.Free)
                    L(rw - 153, y, 55, n.Limbs.ToString());
            }
            else
            {
                var edited = new Amount(Step(rw - 310, y, n.Units, s.Max), s.Free ? 1 : Step(rw - 186, y, n.Limbs, 10));
                if (n != edited)
                {
                    if (race == null)
                        s.Default = edited;
                    else
                        Active.Races[race][s.Id] = edited;
                    Touch();
                }
            }

            L(rw - 54, y, 50, n.Total.ToString(), Mint);
        });
    }

    static string Folder => Path.Combine(GenFilePaths.ConfigFolderPath, "RimAccessories");

    void Select(int i)
    {
        Pref.CurrentIndex = i;
        race = null;
        copy = null;
        Clear();
        Save();
    }

    void Create(Profile p)
    {
        if (Pref.Profiles.Any(t => t.Name == p.Name))
            p.Name += " " + Guid.NewGuid().ToString("N").Substring(0, 5);
        Seed(p);
        Pref.Profiles.Add(p);
        Select(Pref.Profiles.Count - 1);
    }

    static void Safe(Action run)
    {
        try
        {
            run();
        }
        catch (Exception e)
        {
            Say(T("RA_ProfileError", "Profile error ·") + " " + e.Message);
        }
    }

    void Profiles(float w, float h)
    {
        float b = w / 4;
        if (B(0, 46, b - 4, T("RA_New", "New")))
            EditorWindow.Name(T("RA_NewProfile", "New profile"), "", s => Create(new Profile { Name = s }));
        if (B(b, 46, b - 4, T("RA_Duplicate", "Duplicate")))
            EditorWindow.Name(T("RA_ProfileName", "Profile name"), Active.Name + " 2", s =>
            {
                var p = Format.Read(Format.Write(Active));
                p.Name = s;
                Create(p);
            });
        if (B(b * 2, 46, b - 4, T("RA_Export", "Export")))
            Safe(() =>
            {
                Directory.CreateDirectory(Folder);
                string name = "RA-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 5) + ".xml";
                using var stream = new FileStream(Path.Combine(Folder, name), FileMode.CreateNew);
                Format.Write(Active).Save(stream);
                Say(T("RA_Exported", "Exported") + " " + name);
            });
        if (B(b * 3, 46, b - 4, T("RA_ImportXml", "Import XML")))
            Safe(() =>
            {
                Directory.CreateDirectory(Folder);
                Menu(Directory.GetFiles(Folder, "*.xml").OrderByDescending(x => x).Select(file => new FloatMenuOption(Path.GetFileName(file), () => Safe(() =>
                {
                    if (new FileInfo(file).Length > 16000000)
                        throw new InvalidDataException("16 MB");
                    var profile = Format.Read(Format.Parse(File.ReadAllText(file)));
                    Confirm(T("RA_ImportAndSwitchToANew", "Import and switch to a new profile?") + " " + profile.Name, () => Create(profile));
                }))));
            });
        L(0, 84, w, Folder, Muted);
        L(0, 117, w, T("RA_SharedAcrossSavesPutSharedXml", "Shared across saves. Put shared XML files in the folder above."), Mint);
        Rows(new Rect(0, 162, w, h - 164), ref scroll, Pref.Profiles.Count, 48, (i, y, rw) =>
        {
            var p = Pref.Profiles[i];
            L(5, y + 6, rw - 290, p.Name + " · " + p.Rules.Count, p == Active ? Mint : Muted);
            if (p == Active)
                L(rw - 280, y + 6, 90, T("RA_Active", "Active"), Mint);
            else if (B(rw - 280, y + 6, 88, T("RA_Switch", "Switch")))
                Confirm(T("RA_SwitchProfiles", "Switch profiles?") + " " + p.Name, () => Select(i));
            if (B(rw - 188, y + 6, 90, T("RA_Rename", "Rename")))
                EditorWindow.Name(T("RA_ProfileName", "Profile name"), p.Name, n =>
                {
                    p.Name = n;
                    Save();
                });
            if (Pref.Profiles.Count > 1 && B(rw - 94, y + 6, 92, T("RA_Delete", "Delete")))
                Confirm(T("RA_DeleteProfile", "Delete profile?") + " " + p.Name, () =>
                {
                    var current = Active;
                    Pref.Profiles.Remove(p);
                    Select(Math.Max(0, Pref.Profiles.IndexOf(current)));
                });
        });
    }
}
