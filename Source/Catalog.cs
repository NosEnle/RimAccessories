using HarmonyLib;

namespace RimAccessories;
public sealed class AccessoriesMod : Mod
{
    internal static AccessoriesMod Instance;
    private SettingsPage page;
    public AccessoriesMod(ModContentPack pack) : base(pack)
    {
        Instance = this;
        Pref = GetSettings<Preferences>();
        new Harmony("rimaccessories.core").PatchAll(typeof(AccessoriesMod).Assembly);
        LongEventHandler.ExecuteWhenFinished(Init);
    }

    public override string SettingsCategory() => "RimAccessories-边缘饰品";
    public override void DoSettingsWindowContents(Rect rect)
    {
        if (Ready)
            (page ??= new SettingsPage()).Draw(rect);
    }

    public override void WriteSettings()
    {
        base.WriteSettings();
        if (Ready)
            Touch();
    }
}

internal static class Hub
{
    internal static Preferences Pref;
    internal static Profile Active => Pref.Active;

    internal static bool Ready;
    internal static int Revision;
    internal static readonly Dictionary<ThingDef, string> Keys = new();
    internal static readonly Dictionary<string, ThingDef> Items = new();
    internal static readonly List<ThingDef> Races = new();
    internal static readonly Dictionary<string, Rule> Suggestions = new();
    internal static readonly List<SlotDef> SlotsXml = new();
    internal static string T(string key, string fallback) => LanguageDatabase.activeLanguage != null && Translator.TryTranslate(key, out var t) ? t.ToString() : fallback;
    internal static string Key(ThingDef d) => (d.modContentPack?.PackageId?.ToLowerInvariant() ?? "core") + ":" + d.defName;
    internal static ThingDef Resolve(string id)
    {
        int sep = id.IndexOf(':');
        var d = DefDatabase<ThingDef>.GetNamedSilentFail(id.Substring(sep + 1));
        return d != null && Key(d) == id ? d : null;
    }

    // Neck-only accessories occur on every layer, including Middle. A suit
    // covering the neck and torso must still pass the normal layer filter.
    internal static bool NeckOnly(ThingDef d) =>
        d?.apparel?.bodyPartGroups is { Count: > 0 } groups && groups.All(g => g?.defName == "Neck");

    internal static bool Include(ThingDef d) =>
        d?.apparel?.layers is { Count: > 0 } layers && d.IsApparel && layers.All(l => l != null) &&
        (NeckOnly(d) || !layers.Any(l => l.defName is "Overhead" or "Shell" or "OnSkin" or "Middle"));

    // Corpse defs share RaceProperties with the original pawn. Filter both
    // newly scanned definitions and cached IDs from older settings.
    internal static bool SelectableRace(ThingDef d) =>
        d?.category == ThingCategory.Pawn && typeof(Pawn).IsAssignableFrom(d.thingClass) &&
        !d.IsCorpse && d.race?.Humanlike == true && !d.race.IsMechanoid;

    internal static bool Human(Pawn p) => p?.def?.race?.Humanlike == true && !p.def.race.IsMechanoid && p.apparel != null;
    internal static bool FreeWeapon(string key) => Reviewed.Items.TryGetValue(key, out var result) && result == Reviewed.Weapon;

    // Even a legacy, imported belt assignment must not reserve capacity for these weapons.
    // Leave the player's stored profile intact when loading it.
    internal static Rule RuleFor(ThingDef d) => Ready && d != null && Keys.TryGetValue(d, out var key) &&
        Active.Rules.TryGetValue(key, out var r) && !FreeWeapon(key) ? r : null;
    internal static void Touch()
    {
        Revision++;
    }

    internal static void Init()
    {
        Ready = false;
        SlotsXml.Clear();
        SlotsXml.AddRange(DefDatabase<SlotDef>.AllDefsListForReading);
        if (Pref.Profiles.Count == 0)
            Pref.Profiles.Add(new Profile());
        foreach (var profile in Pref.Profiles)
            Seed(profile);
        RestoreCache();
        Ready = true;
        Touch();
    }

    internal static Slot Preset(SlotDef d)
    {
        var s = new Slot
        {
            Id = d.defName,
            Part = d.part ?? "",
            Child = d.child ?? ""
        };
        s.Default = new Amount(d.units, d.limbs).Clamp(s);
        return s;
    }

    internal static void Seed(Profile p)
    {
        foreach (var d in SlotsXml)
            if (p.FindSlot(d.defName) == null && !p.Deleted.Contains(d.defName))
                p.Slots.Add(Preset(d));
        foreach (var d in DefDatabase<RaceSlotDef>.AllDefsListForReading)
        {
            var s = p.FindSlot(d.slot);
            if (s == null || d.race.NullOrEmpty() || p.Reset.Contains("@" + d.race))
                continue;
            if (!p.Races.TryGetValue(d.race, out var t))
                p.Races[d.race] = t = new();
            t.TryAdd(s.Id, new Amount(d.units, d.limbs).Clamp(s));
        }
    }

    // Only the explicit settings button enumerates ThingDefs.
    internal static int Scan()
    {
        Pref.Known.Clear();
        Pref.Species.Clear();
        foreach (var d in DefDatabase<ThingDef>.AllDefsListForReading)
        {
            if (Include(d))
                Pref.Known.Add(Key(d));
            if (SelectableRace(d))
                Pref.Species.Add(Key(d));
        }

        RestoreCache();
        int assigned = AssignNewNeckwear();
        Touch();
        return assigned;
    }

    internal static int AssignNewNeckwear()
    {
        int assigned = 0;
        if (Active.FindSlot("RA_Neck") != null)
        {
            foreach (var (key, item) in Items)
            {
                if (!NeckOnly(item) || Suggestions.ContainsKey(key) || PendingRecommendation(key) is not Rule rule ||
                    !rule.Costs.ContainsKey("RA_Neck"))
                    continue;
                // Only write the current profile on an explicit scan. Existing
                // user rules and explicit resets always win.
                Active.Assign(key, rule);
                assigned++;
            }
        }
        return assigned;
    }

    static void RestoreCache()
    {
        Coverage.Clear();
        Items.Clear();
        Keys.Clear();
        Races.Clear();
        foreach (var key in Pref.Known)
        {
            var d = Resolve(key);
            if (!Include(d))
                continue;
            Items[key] = d;
            Keys[d] = key;
        }

        foreach (var key in Pref.Species)
        {
            var d = Resolve(key);
            if (SelectableRace(d))
                Races.Add(d);
        }

        Races.Sort((a, b) => string.Compare(a.label, b.label, StringComparison.CurrentCulture));
        Suggestions.Clear();
        foreach (var d in DefDatabase<MappingDef>.AllDefsListForReading.OrderBy(v => v.priority))
        {
            if (d.item.NullOrEmpty() || d.costs == null)
                continue;
            var def = DefDatabase<ThingDef>.GetNamedSilentFail(d.item);
            if (def == null || !Keys.TryGetValue(def, out var key))
                continue;
            var r = new Rule
            {
                Limit = Math.Clamp(d.limit, 0, 100),
                Append = d.append
            };
            foreach (var c in d.costs)
                if (c != null && !c.slot.NullOrEmpty())
                    r.Costs[c.slot] = Math.Clamp(c.count, 1, 100);
            if (r.Costs.Count > 0)
                Suggestions[key] = r;
        }

        foreach (var x in Api.Mappings)
            Suggestions[x.Key] = x.Value;
    }

    internal static Rule Recommend(string k)
    {
        if (FreeWeapon(k) || !Items.TryGetValue(k, out var def))
            return null;
        if (Suggestions.TryGetValue(k, out var preset) && preset.Costs.Keys.All(v => Active.FindSlot(v) != null))
            return preset;
        return Coverage.Of(def).Suggest(def, Active, k);
    }

    // Old profiles don't distinguish accepted recommendations from manual edits.
    // Neither a scan nor the regular batch command may overwrite either kind.
    internal static Rule PendingRecommendation(string key) =>
        Active.Rules.ContainsKey(key) || Active.Reset.Contains(key) ? null : Recommend(key);

    internal static bool NativeDefault(string key) =>
        Reviewed.Items.TryGetValue(key, out var result) && result == Reviewed.Original;

    // Only a separately confirmed action in the editor can replace saved choices.
    internal static bool ApplyDefault(string key, bool replaceSaved = false)
    {
        var next = replaceSaved ? Recommend(key) : PendingRecommendation(key);
        if (next != null)
            Active.Assign(key, next);
        else if (replaceSaved && Items.ContainsKey(key) && NativeDefault(key))
            Active.Restore(key);
        else
            return false;
        return true;
    }
}

public static class Api
{
    internal static readonly Dictionary<string, Rule> Mappings = new();
    internal static readonly Dictionary<string, Func<Pawn, int, int, int>> CapacityProviders = new();
    public static event Action<Pawn, Apparel, bool> GearChanged;
    internal static void Notify(Pawn p, Apparel a, bool worn)
    {
        if (GearChanged == null)
            return;
        foreach (Action<Pawn, Apparel, bool> cb in GearChanged.GetInvocationList())
            try
            {
                cb(p, a, worn);
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[RimAccessories] " + e, 775102);
            }
    }

    public static void RegisterSlot(SlotDef d)
    {
        if (!Ready || d == null || d.defName.NullOrEmpty() || SlotsXml.Any(x => x.defName == d.defName))
            throw new ArgumentException("Use a unique slot after loading");
        SlotsXml.Add(d);
        foreach (var p in Pref.Profiles)
            Seed(p);
        Touch();
    }

    public static void RegisterMapping(ThingDef d, IDictionary<string, int> costs, bool append = false, int limit = 0)
    {
        if (!Include(d) || costs == null || costs.Count == 0 || costs.Any(c => c.Value < 1 || c.Value > 100))
            throw new ArgumentException("Invalid gear or cost");
        Mappings[Key(d)] = Suggestions[Key(d)] = new Rule
        {
            Costs = new(costs),
            Append = append,
            Limit = Math.Clamp(limit, 0, 100)
        };
        Touch();
    }

    public static void RegisterCapacity(string slot, Func<Pawn, int, int, int> fn)
    {
        CapacityProviders[slot] = fn ?? throw new ArgumentNullException();
        Touch();
    }

    public static int Capacity(Pawn p, string slot) => Ready && Human(p) && Active.FindSlot(slot)is Slot s ? Anatomy.Cap(p, s) : 0;
    public static int Remaining(Pawn p, string slot) => Math.Max(0, Capacity(p, slot) - Worn(p, slot).Sum(a => RuleFor(a.def).Costs[slot]));
    public static IEnumerable<Apparel> Worn(Pawn p, string slot) => Human(p) ? p.apparel.WornApparel.Where(a => RuleFor(a.def)?.Costs.ContainsKey(slot) == true).ToArray() : Array.Empty<Apparel>();
    public static void Invalidate(Pawn p) => Runtime.Mark(p);
}
