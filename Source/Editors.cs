using static RimAccessories.Controls;

namespace RimAccessories;
internal static class Controls
{
    public static readonly Color Mint = new(.53f, .86f, .78f), Warn = new(1f, .52f, .43f), Muted = new(.76f, .79f, .82f);
    public static bool B(float x, float y, float w, string text, string tip = null, float h = 30)
    {
        var r = new Rect(x, y, w, h);
        if (tip != null || Text.CalcSize(text).x > w - 8)
            TooltipHandler.TipRegion(r, tip ?? text);
        return Widgets.ButtonText(r, text.Truncate(Math.Max(10, w - 10)));
    }

    public static void L(float x, float y, float w, string t, Color? c = null, float h = 30, TextAnchor align = TextAnchor.MiddleLeft)
    {
        var r = new Rect(x, y, w, h);
        var old = Text.Anchor;
        var col = GUI.color;
        Text.Anchor = align;
        GUI.color = c ?? col;
        if (Text.CalcSize(t).x > w)
        {
            TooltipHandler.TipRegion(r, t);
            t = t.Truncate(w);
        }

        Widgets.Label(r, t);
        Text.Anchor = old;
        GUI.color = col;
    }

    public static void Confirm(string msg, Action run) => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(msg, run));
    public static void Say(string msg) => Messages.Message(msg, MessageTypeDefOf.NeutralEvent, false);
    public static void Menu(IEnumerable<FloatMenuOption> opts)
    {
        var list = opts.ToList();
        if (list.Count > 0)
            Find.WindowStack.Add(new FloatMenu(list));
        else
            Say(T("RA_NoChoicesAvailable", "No choices available"));
    }

    public static int Step(float x, float y, int v, int max, int min = 0, int by = 1)
    {
        if (B(x, y, 29, "−"))
            v -= by;
        L(x + 30, y, 42, v.ToString(), null, 30, TextAnchor.MiddleCenter);
        if (B(x + 73, y, 29, "+"))
            v += by;
        return Math.Clamp(v, min, max);
    }

    public static void Rows(Rect rect, ref Vector2 scroll, int count, float height, Action<int, float, float> draw)
    {
        float w = rect.width - 20;
        var view = new Rect(0, 0, w, Math.Max(1, count * height));
        scroll.y = Math.Clamp(scroll.y, 0, Math.Max(0, view.height - rect.height));
        Widgets.BeginScrollView(rect, ref scroll, view);
        try
        {
            int end = Math.Min(count, (int)((scroll.y + rect.height) / height) + 2);
            for (int i = (int)(scroll.y / height); i < end; i++)
            {
                if (i % 2 == 1)
                    Widgets.DrawLightHighlight(new Rect(0, i * height, w, height));
                draw(i, i * height, w);
            }
        }
        finally
        {
            Widgets.EndScrollView();
        }
    }

    public static string Desc(Rule r) => r == null ? "—" : string.Join(" + ", r.Costs.Select(c => (Active.FindSlot(c.Key)?.Title ?? c.Key) + " ×" + c.Value));
    public static void Save()
    {
        AccessoriesMod.Instance.WriteSettings();
    }
}

internal sealed class EditorWindow : Window
{
    private readonly Action<Rect, Action> body;
    private readonly Vector2 size;
    public override Vector2 InitialSize => size;

    public EditorWindow(float w, float h, Action<Rect, Action> draw)
    {
        size = new(w, h);
        body = draw;
        doCloseX = true;
        forcePause = true;
        absorbInputAroundWindow = true;
    }

    public override void DoWindowContents(Rect rect) => body(rect, () => Close());
    public static void Open(float w, float h, Action<Rect, Action> draw) => Find.WindowStack.Add(new EditorWindow(w, h, draw));
    public static void Name(string title, string initial, Action<string> done)
    {
        string value = initial;
        Open(420, 182, (r, close) =>
        {
            L(0, 0, r.width - 30, title, Mint);
            value = Widgets.TextField(new Rect(0, 40, r.width, 32), value, 48);
            if (B(r.width - 120, 94, 120, T("RA_Ok", "OK")) && value.Trim().Length > 0)
            {
                done(value.Trim());
                close();
            }
        });
    }

    public static void EditRule(string[] ids)
    {
        if (ids.Length == 0)
            return;
        Rule r = ids.Length == 1 && Active.Rules.TryGetValue(ids[0], out var old) ? old.Copy() : new Rule();
        var defaults = ids.Where(k => Items.ContainsKey(k) && (Recommend(k) != null || NativeDefault(k))).ToArray();
        string recommended = ids.Length == 1 && defaults.Length == 1
            ? Recommend(ids[0]) is Rule suggestion ? Desc(suggestion) : T("RA_UseOriginal", "Use original rules")
            : defaults.Length + " / " + ids.Length;
        Vector2 scroll = default;
        Open(595, 545, (rect, close) =>
        {
            float w = rect.width;
            L(0, 0, w - 34, ids.Length == 1 ? Items[ids[0]].LabelCap.ToString() : T("RA_ReplaceSettingsForSelection", "Replace settings for selection ×") + ids.Length, Mint);
            if (B(0, 40, w, r.Append ? T("RA_AppendKeepOriginalCoverage", "Append · keep original coverage") : T("RA_ReplaceUseTheSlotsBelowInstead", "Replace · use the slots below instead of original coverage")))
                r.Append = !r.Append;
            L(0, 82, w - 120, T("RA_CopyLimit0NoAdditionalLimit", "Copy limit (0 = no additional limit)"));
            r.Limit = Step(w - 107, 82, r.Limit, 100);
            L(0, 120, w, T("RA_SlotsPerItemSetTo0", "Slots per item · set to 0 to remove a cost"), Muted);
            Rows(new Rect(0, 157, w, rect.height - 220), ref scroll, Active.Slots.Count, 38, (i, y, rw) =>
            {
                var s = Active.Slots[i];
                int n = r.Costs.GetValueOrDefault(s.Id);
                L(6, y, rw - 122, s.Title, n > 0 ? Mint : Muted);
                int next = Step(rw - 108, y, n, 100);
                if (next > 0)
                    r.Costs[s.Id] = next;
                else
                    r.Costs.Remove(s.Id);
            });
            if (defaults.Length > 0 && B(0, rect.height - 40, w - 170, T("RA_UseDefault", "Use default recommendation") + "  ·  " + recommended))
            {
                Confirm(T("RA_ConfirmDefault", "Replace saved rules and unsaved edits for matching items with their individual defaults?") + " × " + defaults.Length, () =>
                {
                    foreach (var key in defaults)
                        ApplyDefault(key, replaceSaved: true);
                    Save();
                    close();
                });
            }
            if (B(w - 155, rect.height - 40, 155, T("RA_SaveRule", "Save rule")))
            {
                if (r.Costs.Count == 0)
                {
                    Say(T("RA_ChooseAtLeastOneSlot", "Choose at least one slot"));
                    return;
                }

                foreach (var id in ids)
                    Active.Assign(id, r);
                Save();
                close();
            }
        });
    }

    public static void EditSlot(Slot original)
    {
        var s = original?.Copy() ?? new Slot
        {
            Id = "user_" + Guid.NewGuid().ToString("N"),
            Default = new Amount(1, 1)
        };
        string title = original?.Title ?? "";
        bool locked = s.Id == "RA_Ring";
        void Choose(bool sub)
        {
            var list = DefDatabase<BodyPartDef>.AllDefsListForReading.OrderBy(d => d.label).Select(d => new FloatMenuOption(d.LabelCap + " · " + d.defName, () =>
            {
                if (sub)
                    s.Child = d.defName;
                else
                    s.Part = d.defName;
            })).ToList();
            list.Insert(0, new FloatMenuOption(sub ? T("RA_None", "None") : T("RA_Universal", "Universal"), () =>
            {
                if (!sub)
                    s.Part = "";
                s.Child = "";
            }));
            Menu(list);
        }

        Open(500, 396, (r, close) =>
        {
            float w = r.width;
            L(0, 0, w - 35, T("RA_CategoryName", "Category name"), Mint);
            title = Widgets.TextField(new Rect(0, 37, w, 32), title, 42);
            L(0, 84, 158, T("RA_BodyPart", "Body part"));
            if (B(162, 84, w - 162, s.Free ? T("RA_Universal", "Universal") : s.Part) && !locked)
                Choose(false);
            L(0, 126, 158, T("RA_ChildLimit", "Child limit"));
            if (B(162, 126, w - 162, s.Child.NullOrEmpty() ? T("RA_None", "None") : s.Child) && !locked && !s.Free)
                Choose(true);
            L(0, 171, w - 116, s.Free ? T("RA_TotalSlots", "Total slots") : T("RA_SlotsPerLimb", "Slots per limb"));
            int units = Step(w - 106, 171, s.Default.Units, s.Max);
            if (!s.Free)
                L(0, 211, w - 116, T("RA_DefaultLimbCount", "Default limb count"));
            int limbs = s.Free ? 1 : Step(w - 106, 211, s.Default.Limbs, 10);
            s.Default = new Amount(units, limbs);
            L(0, 251, w, T("RA_GlobalCapacity", "Global capacity") + "  " + s.Default.Total, Mint);
            if (B(w - 140, 302, 140, T("RA_SaveSlot", "Save slot")))
            {
                if (string.IsNullOrWhiteSpace(title) || Active.Slots.Any(a => a != original && a.Title == title.Trim()))
                {
                    Say(T("RA_NameMissingOrAlreadyInUse", "Name missing or already in use"));
                    return;
                }

                if (original?.Title != title.Trim())
                    s.Name = title.Trim();
                if (original == null)
                    Active.Slots.Add(s);
                else
                    Active.Slots[Active.Slots.IndexOf(original)] = s;
                Save();
                close();
            }
        });
    }
}
