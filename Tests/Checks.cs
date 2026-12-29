using System;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Collections.Generic;
using System.Xml.Linq;
using HarmonyLib;
using Verse;
using Verse.AI;
using RimWorld;
using RimAccessories;
using static RimAccessories.Hub;

static class Checks
{
    static int total;
    static T Blank<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
    static void Field(object o, string k, object v) => AccessTools.Field(o.GetType(), k).SetValue(o, v);
    static void CheckFixture(bool result, string id)
    {
        if (!result)
            throw new Exception(id);
    }

    static void Check(bool yes, string test)
    {
        if (!yes)
            throw new Exception(test);
        Console.WriteLine("OK  " + test);
        total++;
    }

    public static int Main(string[] args)
    {
        AssemblyLoadContext.Default.Resolving += (context, n) =>
        {
            string path = Path.Combine(args[0], n.Name + ".dll");
            return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
        };
        try
        {
            Run(args[1], args[2]);
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 1;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool CheckEquipped(Apparel a, Pawn p) => a.PawnCanWear(p, true);
    static Func<ThingDef, ThingDef, bool> harAllow;
    // Invoke HAR's real policy without its renderer-dependent startup.
    static void Policy(ApparelProperties __instance, Pawn pawn, ref bool __result)
    {
        __result &= harAllow(DefDatabase<ThingDef>.AllDefsListForReading.First(d => d.apparel == __instance), pawn.def);
    }

    static ThingDef Gear(string id, params string[] layers)
    {
        var d = Blank<ThingDef>();
        d.defName = id;
        d.label = id;
        d.thingClass = typeof(Apparel);
        d.apparel = Blank<ApparelProperties>();
        d.apparel.layers = layers.Select(x =>
        {
            var l = Blank<ApparelLayerDef>();
            l.defName = x;
            return l;
        }).ToList();
        d.apparel.bodyPartGroups = new();
        return d;
    }

    static Apparel Item(ThingDef d, int id)
    {
        var a = Blank<Apparel>();
        a.def = d;
        a.thingIDNumber = id;
        return a;
    }

    // Isolate the game's stat calculation from map and renderer initialization.
    static bool TestMaxHitPoints(ref int __result)
    {
        __result = 100;
        return false;
    }

    static void CheckWearPolicy(Harmony h, Pawn wearer, ThingDef ring, ThingDef excluded, ThingDef unassigned)
    {
        var item = Item(ring, 101);
        var other = Item(ring, 102);
        var allowed = new ApparelPolicy();
        var blocked = new ApparelPolicy();
        Field(allowed.filter, "allowedDefs", new HashSet<ThingDef> { ring });
        Check(PolicyGate.Allows(wearer, item), "no outfit tracker leaves original checks intact");
        wearer.outfits = new Pawn_OutfitTracker(wearer);
        void Switch(ApparelPolicy policy) => Field(wearer.outfits, "curApparelPolicy", policy);
        Switch(blocked);
        Check(PolicyGate.Allows(wearer, Item(excluded, 103)), "excluded clothing stays under vanilla control");
        Check(JobGiver_OptimizeApparel.ApparelScoreGain(wearer, item, new()) < 0,
            "disallowed ring rejected at scoring even with free slots");
        var auto = new JobDriver_Wear { pawn = wearer, job = new Job { targetA = item } };
        Check(!auto.TryMakePreToilReservations(false), "disallowed automatic order cannot reserve gear");
        var helper = Blank<Pawn>();
        var assisted = new JobDriver_ForceTargetWear { pawn = helper, job = new Job { targetA = wearer, targetB = item } };
        Check(!assisted.TryMakePreToilReservations(false), "assisted automatic order checks recipient policy");

        // Run the patched iterator factories without starting a map or moving the pawn.
        List<Func<JobCondition>> Conditions(JobDriver driver)
        {
            AccessTools.Method(driver.GetType(), "MakeNewToils").Invoke(driver, null);
            return (List<Func<JobCondition>>)AccessTools.Field(typeof(JobDriver), "globalFailConditions").GetValue(driver);
        }
        var manual = new JobDriver_Wear { pawn = wearer, job = new Job { targetA = item, playerForced = true } };
        Check(Conditions(manual).Count == 0, "manual orders retain vanilla force-wear behavior");
        var prefix = AccessTools.Method(typeof(ReservationGate), "Prefix");
        bool DeferToVanilla(JobDriver driver) => (bool)prefix.Invoke(null, new object[] { driver, false });
        var order = new JobDriver_Wear { pawn = wearer, job = new Job { targetA = Item(unassigned, 104) } };
        Check(!DeferToVanilla(order), "unassigned scanned gear still respects the apparel policy");
        order.job.playerForced = true;
        Check(DeferToVanilla(order), "manual order passes the policy gate before reservation");
        var rule = RuleFor(ring);
        rule.Limit = 1;
        Check(!DeferToVanilla(manual), "manual order still respects the copy limit");
        rule.Limit = 0;
        Switch(allowed);
        var check = Conditions(auto).Single();
        var checkAssisted = Conditions(assisted).Single();
        Check(check() == JobCondition.Ongoing && checkAssisted() == JobCondition.Ongoing,
            "allowed automatic orders can proceed");
        Switch(blocked);
        Check(check() == JobCondition.Incompletable && checkAssisted() == JobCondition.Incompletable,
            "changing apparel policy stops in-flight automatic orders");
        Switch(allowed);
        var oldComps = ring.comps;
        ring.comps = new() { new CompProperties(typeof(CompQuality)) };
        void Quality(Apparel a, QualityCategory q)
        {
            var comp = Blank<CompQuality>();
            Field(comp, "qualityInt", q);
            Field(a, "compQuality", comp);
        }
        Quality(item, QualityCategory.Poor);
        Quality(other, QualityCategory.Excellent);
        Field(allowed.filter, "allowedQualities", new QualityRange(QualityCategory.Good, QualityCategory.Legendary));
        Check(allowed.filter.Allows(ring) && check() == JobCondition.Incompletable && PolicyGate.Allows(wearer, other),
            "same definition with different quality uses the actual item filter");
        var getter = AccessTools.PropertyGetter(typeof(Thing), nameof(Thing.MaxHitPoints));
        var stub = AccessTools.Method(typeof(Checks), nameof(TestMaxHitPoints));
        h.Patch(getter, prefix: new HarmonyMethod(stub));
        try
        {
            ring.useHitPoints = true;
            Field(allowed.filter, "allowedQualities", QualityRange.All);
            Field(allowed.filter, "allowedHitPointsPercents", new FloatRange(0.5f, 1f));
            Field(item, "hitPointsInt", 49);
            Field(other, "hitPointsInt", 50);
            Check(check() == JobCondition.Incompletable && PolicyGate.Allows(wearer, other),
                "vanilla durability range excludes 49 percent and accepts 50 percent");
        }
        finally
        {
            h.Unpatch(getter, stub);
            ring.useHitPoints = false;
        }
        ring.comps = oldComps;
        wearer.outfits = null;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Run(string root, string alien)
    {
        AccessTools.Field(typeof(DeepProfiler), "enabled").SetValue(null, false);
        Current.Game = Blank<Game>();
        Current.Game.playSettings = Blank<PlaySettings>();
        var h = new Harmony("rimaccessories.test");
        h.PatchAll(typeof(Api).Assembly);
        Console.WriteLine("Harmony methods: " + h.GetPatchedMethods().Count());
        Check(h.GetPatchedMethods().Count() >= 22, "patch targets resolved");
        RuntimeHelpers.RunClassConstructor(typeof(GearActions).TypeHandle);
        RuntimeHelpers.RunClassConstructor(typeof(SidePanel).TypeHandle);
        Check(AccessTools.Field(typeof(GearActions), "WearOption").GetValue(null) != null, "vanilla equip action bound");
        foreach (var file in Directory.GetFiles(root, "*.xml", SearchOption.AllDirectories))
            XDocument.Load(file);
        var defs = XDocument.Load(Path.Combine(root, "1.7/Defs/Slots.xml"));
        foreach (var e in defs.Root.Elements())
        {
            var d = Blank<SlotDef>();
            d.defName = (string)e.Element("defName");
            d.part = (string)e.Element("part");
            d.child = (string)e.Element("child");
            d.units = (int)e.Element("units");
            d.limbs = (int)e.Element("limbs");
            DefDatabase<SlotDef>.Add(d);
        }

        var ring = Gear("GoldRing", "Ring");
        var hands = Blank<BodyPartGroupDef>();
        hands.defName = "Hands";
        ring.apparel.bodyPartGroups.Add(hands);
        var layered = Gear("Armor", "Shell", "Belt");
        var wrist = Gear("Magic", "OuterClothing", "Belt");
        Pref = new Preferences();
        foreach (var d in new[]
        {
            ring,
            layered,
            wrist
        }

        )
            DefDatabase<ThingDef>.Add(d);
        Init();
        Check(Active.Slots.Count == 9 && Active.Slots.All(s => s.Default == new Amount(1, 1)), "all nine slots default to one per single part");
        Check(Keys.Count == 0, "no automatic scan");
        Scan();
        Check(Keys.Count == 2 && !Keys.ContainsKey(layered) && Keys.ContainsKey(wrist), "mixed exclusion / distinct layer ids");
        Check(Recommend(Key(ring)).Costs.ContainsKey("RA_Ring") && Active.Rules.Count == 0, "suggestions require acceptance");
        var rule = new Rule
        {
            Costs = new()
            {
                {
                    "RA_Ring",
                    1
                }
            }
        };
        Active.Assign(Key(ring), rule);
        Scan();
        Check(RuleFor(ring) != null, "rescan keeps overrides");
        var slot = Active.FindSlot("RA_Ring");
        Check(new Amount(9, 19).Clamp(slot) == new Amount(5, 10), "ring limits");
        Check(new Amount(4, 4).Clamp(Active.FindSlot("RA_Ear")).Total == 12, "per limb 3, no total clamp");
        Check(new Amount(50, 5).Clamp(new Slot()).Total == 10, "universal limit");
        var p = Blank<Pawn>();
        p.def = Blank<ThingDef>();
        p.def.defName = "Human";
        p.def.race = Blank<RaceProperties>();
        p.def.race.intelligence = Intelligence.Humanlike;
        FleshTypeDefOf.Mechanoid = Blank<FleshTypeDef>();
        p.def.race.body = Blank<BodyDef>();
        var parts = new List<BodyPartRecord>();
        Field(p.RaceProps.body, "cachedAllParts", parts);
        p.health = Blank<Pawn_HealthTracker>();
        var set = Blank<HediffSet>();
        Field(p.health, "hediffSet", set);
        set.hediffs = new();
        p.apparel = Blank<Pawn_ApparelTracker>();
        p.apparel.pawn = p;
        var container = Blank<ThingOwner<Apparel>>();
        Field(p.apparel, "wornApparel", container);
        var worn = new List<Apparel>();
        Field(container, "innerList", worn);
        BodyPartRecord Part(string name, BodyPartRecord parent = null)
        {
            var x = Blank<BodyPartRecord>();
            x.def = Blank<BodyPartDef>();
            x.def.defName = name;
            x.parts = new();
            x.parent = parent;
            parent?.parts.Add(x);
            parts.Add(x);
            return x;
        }

        var arms = new[]
        {
            Part("Arm"),
            Part("Arm")
        };
        foreach (var a in arms)
        {
            var hand = Part("Hand", a);
            for (int j = 0; j < 5; j++)
                Part("Finger", hand);
        }

        void Lose(BodyPartRecord b)
        {
            var x = Blank<Hediff_MissingPart>();
            x.pawn = p;
            x.Part = b;
            set.hediffs.Add(x);
        }

        int cap() => Anatomy.Cap(p, slot);
        Check(cap() == 1, "default one ring with two intact hands");
        slot.Default = new Amount(5, 2);
        Check(cap() == 10, "10 fingers");
        Lose(arms[0].parts[0].parts[0]);
        Check(cap() == 9, "missing finger");
        slot.Default = new Amount(3, 2);
        Check(cap() == 6, "per-hand slack");
        foreach (var b in arms[0].parts[0].parts.Skip(1).Take(3))
            Lose(b);
        Check(cap() == 4, "no cross-hand compensation");
        Lose(arms[0]);
        Lose(arms[0].parts[0]);
        Check(cap() == 3, "no double count");
        var added = Blank<Hediff_AddedPart>();
        added.pawn = p;
        added.Part = arms[0];
        set.hediffs.Add(added);
        Check(cap() == 6, "prosthetic restores hand");
        set.hediffs.Clear();
        Check(cap() == 6, "regenerated");
        Active.Paste("Human", Active.Snapshot(null));
        slot.Default = new Amount(1, 2);
        Check(cap() == 6, "race independent");
        Active.Races.Clear();
        Check(cap() == 2, "global inherited");
        var first = Item(ring, 10);
        var last = Item(ring, 20);
        var middle = Item(ring, 30);
        worn.AddRange(new[] { first, middle, last });
        var state = Runtime.State(p);
        var view = state.Get(p);
        Check(view.Victim(a => false, out bool any) == last && any, "LIFO");
        Check(view.Victim(a => a == last, out any) == middle && any, "locked skips newest");
        Check(view.Victim(a => true, out any) == null && any, "all locked");
        worn.Reverse();
        state.Dirty = true;
        Check(state.Get(p).Victim(a => false, out _) == last, "preserve order after sorting");
        Check(!view.Fits(rule, Key(ring)), "no overbooking");
        Check(!p.apparel.CanWearWithoutDroppingAnything(ring), "patched game capacity rejection");
        slot.Default = new Amount(5, 2);
        Touch();
        Check(p.apparel.CanWearWithoutDroppingAnything(ring), "patched game allows replacement layering");
        Check(Api.Remaining(p, slot.Id) == 7, "API remaining");
        CheckWearPolicy(h, p, ring, layered, wrist);
        rule.Limit = 3;
        Check(!state.Get(p).Fits(rule, Key(ring)), "copies");
        rule.Limit = 0;
        rule.Costs["RA_Pack"] = 2;
        Check(!state.Get(p).Fits(rule, Key(ring)), "all costs must fit");
        rule.Append = true;
        Active.Assign(Key(wrist), rule);
        Active.Paste("Other", Active.Snapshot(null));
        var xml = Format.Write(Active).ToString();
        var copied = Format.Read(Format.Parse(xml));
        Check(copied.Rules[Key(wrist)].Append && copied.Races.ContainsKey("Other") && copied.Rules[Key(wrist)].Costs.Count == 2, "profile round trip");
        copied.Delete("RA_Pack");
        Check(copied.Rules[Key(wrist)].Costs.Count == 1, "partial deletion");
        copied.Delete("RA_Ring");
        Check(copied.Rules.Count == 0, "final deletion restores default");
        bool rejected = false;
        try
        {
            Format.Read(Format.Parse("<RimAccessories version='99'/>"));
        }
        catch (InvalidDataException)
        {
            rejected = true;
        }

        Check(rejected, "future format rejected");
        // Exercise the actual Verse serializer on isolated data.
        string tmp = Path.Combine(AppContext.BaseDirectory, "settings.xml");
        Check(!Pref.WelcomeSent, "first launch has no welcome receipt");
        Current.Game.uniqueIDsManager = Blank<UniqueIDsManager>();
        LetterDefOf.NeutralEvent = Blank<LetterDef>();
        LetterDefOf.NeutralEvent.letterClass = typeof(StandardLetter);
        int delivered = 0, writes = 0;
        ChoiceLetter welcomeLetter = null;
        void Send(Preferences prefs) => Welcome.Deliver(prefs, l => { delivered++; welcomeLetter = l; }, () => writes++);
        Send(Pref);
        Check(welcomeLetter is StandardLetter && welcomeLetter.def == LetterDefOf.NeutralEvent &&
            welcomeLetter.Text.ToString().Contains("Scan gear") && welcomeLetter.Text.ToString().Contains("Mod settings"),
            "native neutral letter contains the setup path");
        Send(Pref);
        Check(Pref.WelcomeSent && delivered == 1 && writes == 1, "send only once in one session");
        Pref.Expanded.Add("RA_Ring");
        Scribe.saver.InitSaving(tmp, "settings");
        Pref.ExposeData();
        Scribe.saver.FinalizeSaving();
        var reloaded = new Preferences();
        Scribe.loader.InitLoading(tmp);
        reloaded.ExposeData();
        Scribe.loader.FinalizeLoading();
        Check(reloaded.Profiles.Count == 1 && reloaded.Expanded.Contains("RA_Ring") && reloaded.Active.Rules[Key(wrist)].Costs.Count == 2 && reloaded.Known.Count == 2, "Verse settings save and reload");
        Send(reloaded);
        Check(reloaded.WelcomeSent && delivered == 1 && writes == 1, "welcome receipt survives Verse reload");
        Check(!Format.Write(Active).ToString().Contains("welcomeSent"), "shared profiles do not contain the receipt");
        var rp = Active.Rules[Key(ring)];
        rp.Limit = 0;
        ring.apparel.developmentalStageFilter = DevelopmentalStage.Adult;
        Check(first.PawnCanWear(p, true), "valid adult");
        if (File.Exists(alien))
        {
            var har = AssemblyLoadContext.Default.LoadFromAssemblyPath(alien);
            Type rr = har.GetType("AlienRace.RaceRestrictionSettings", true);
            var blocked = (HashSet<ThingDef>)AccessTools.Field(rr, "apparelRestricted").GetValue(null);
            blocked.Add(ring);
            harAllow = AccessTools.Method(rr, "CanWear").CreateDelegate<Func<ThingDef, ThingDef, bool>>();
            var patch = AccessTools.Method(typeof(Checks), nameof(Policy));
            h.Patch(AccessTools.Method(typeof(ApparelProperties), "PawnCanWear", new[] { typeof(Pawn), typeof(bool) }), postfix: new HarmonyMethod(patch));
            Check(!CheckEquipped(first, p), "HAR rejects restricted ring on human");
            blocked.Clear();
            Check(CheckEquipped(first, p), "HAR permits allowed item");
        }

        var originalRings = Active.Rules[Key(ring)];
        var testHuman = XDocument.Load(Path.Combine(Environment.GetCommandLineArgs()[1], "Data/Core/Defs/Bodies/Bodies_Humanlike.xml"));
        var top = testHuman.Root.Elements("BodyDef").First(x => (string)x.Element("defName") == "Human").Element("corePart");
        parts.Clear();
        void LoadBody(XElement e, BodyPartRecord parent = null)
        {
            var bp = Part((string)e.Element("def"), parent);
            if (e.Element("parts")is XElement kids)
                foreach (var x in kids.Elements("li"))
                    LoadBody(x, bp);
        }

        LoadBody(top);
        Check(Active.Slots.All(s => Anatomy.Cap(p, s) == s.Default.Total), "all nine presets on game Human body XML");
        Check(Anatomy.Cap(p, Active.FindSlot("RA_Shield")) == 1, "one shield by default");
        Active.FindSlot("RA_Shield").Default = new Amount(1, 2);
        Check(Anatomy.Cap(p, Active.FindSlot("RA_Shield")) == 2, "shield pair");
        var oldArm = parts.First(x => x.def.defName == "Arm");
        Lose(oldArm);
        Check(cap() == 5 && Anatomy.Cap(p, Active.FindSlot("RA_Shield")) == 1, "real Human arm removal");
        set.hediffs.Clear();
        Api.RegisterCapacity("RA_Ring", (pawn, units, limbs) => 3);
        Check(Api.Capacity(p, "RA_Ring") == 3, "external provider");
        Api.CapacityProviders.Clear();
        Api.RegisterMapping(wrist, new Dictionary<string, int> { { "RA_Ring", 2 } });
        Check(Recommend(Key(wrist)).Costs["RA_Ring"] == 2 && RuleFor(wrist).Append, "API recommendation never overrides user");
        var temp = Active.Snapshot(null);
        var special = new Slot
        {
            Id = "token",
            Default = new Amount(4, 1)
        };
        Active.Slots.Add(special);
        Lose(oldArm);
        Check(Anatomy.Cap(p, special) == 4, "unbound capacity");
        var idKey = Key(ring);
        Keys.Remove(ring);
        Items.Remove(idKey);
        Check(RuleFor(ring) == null && Active.Rules.ContainsKey(idKey), "missing item retains rule");
        Scan();
        Check(RuleFor(ring) == originalRings, "reenabled item");
        var artificial = new Loadout();
        artificial.Caps["RA_Ring"] = 10;
        artificial.Add(last, idKey, originalRings);
        artificial.MissingCoverage.Add(idKey);
        Check(artificial.Victim(x => false, out _) == last, "lost original coverage in append mode");
        p.inventory = Blank<Pawn_InventoryTracker>();
        var bag = new ThingOwner<Thing>(null);
        Field(p.inventory, "innerContainer", bag);
        Field(last, "holdingOwner", container);
        Field(last, "mapIndexOrState", (sbyte)-1);
        last.stackCount = 1;
        Check(Runtime.Stow(p, last) && bag.Contains(last) && !container.Contains(last) && state.ToStore.SequenceEqual(new[] { 20 }), "transfer the same instance to inventory");
        Check(!Runtime.Stow(p, last) && bag.Count == 1, "no duplicate transfer");
        var body = p.def.race.body;
        body.defName = "TestHuman";
        DefDatabase<BodyDef>.Add(body);

        var forehead = Blank<BodyPartGroupDef>();
        forehead.defName = "Forehead";
        foreach (var part in parts)
        {
            part.groups = new();
            if (part.def.defName == "Hand")
                part.groups.Add(hands);
            if (part.def.defName == "Head")
                part.groups.Add(forehead);
        }

        AccessTools.Field(typeof(ApparelProperties), "apparelRelevantGroups").SetValue(null, new[] { hands, forehead });
        var necklace = Gear("gem", "Ring");
        var crown = Gear("crown", "Ring");
        necklace.apparel.layers = crown.apparel.layers = ring.apparel.layers;
        necklace.apparel.bodyPartGroups.Add(hands);
        crown.apparel.bodyPartGroups.Add(forehead);

        Check(!ApparelUtility.CanWearTogether(necklace, ring, body), "native overlap");
        Check(Pairs.Together(necklace, crown, p), "native disjoint coverage");
        Check(Pairs.Together(necklace, ring, p), "replace bypasses original overlap");
        originalRings.Append = true;
        Check(!Pairs.Together(necklace, ring, p), "append retains native overlap");
        originalRings.Append = false;
        var post = AccessTools.Method(typeof(SaveOrder), "Postfix").CreateDelegate<Action<Pawn_ApparelTracker>>();
        string save = Path.Combine(AppContext.BaseDirectory, "order.xml");
        Scribe.saver.InitSaving(save, "save");
        post(p.apparel);
        Scribe.saver.FinalizeSaving();
        state.Order.Clear();
        state.ToStore.Clear();
        Scribe.loader.InitLoading(save);
        post(p.apparel);
        Scribe.loader.FinalizeLoading();
        Check(state.Order.SequenceEqual(new[] { 10, 30 }) && state.ToStore.SequenceEqual(new[] { 20 }), "Verse per-pawn wear order and pending unload round trip");
        int column = 2;
        float y = 35;
        SidePanel.EndRow(ref column, ref y, 57);
        Check(column == 0 && y == 92, "earring pair ends before the next slot");
        SidePanel.EndRow(ref column, ref y, 57);
        Check(column == 0 && y == 92, "no extra row after a full row");

        var neck = Blank<BodyPartGroupDef>();
        neck.defName = "Neck";
        var scarf = Gear("RK_Muffler", "OuterClothing");
        var crystal = Gear("Milira_PsionicAmplifyPendant", "Middle");
        var suit = Gear("TestSuit", "Middle", "Belt");
        var harness = Gear("TestHarness", "Belt");
        suit.apparel.bodyPartGroups.Add(hands);
        harness.apparel.bodyPartGroups.Add(hands);
        foreach (var def in new[] { scarf, crystal, suit, harness })
        {
            def.apparel.bodyPartGroups.Add(neck);
            DefDatabase<ThingDef>.Add(def);
        }
        ThingDef Race(string id, Type type, ThingCategory category)
        {
            var d = Blank<ThingDef>();
            d.defName = id;
            d.label = id;
            d.thingClass = type;
            d.category = category;
            d.race = p.def.race;
            DefDatabase<ThingDef>.Add(d);
            Pref.Species.Add(Key(d));
            return d;
        }
        var alive = Race("LiveHuman", typeof(Pawn), ThingCategory.Pawn);
        Race("Corpse_LiveHuman", typeof(Corpse), ThingCategory.Item);
        Race("UnnaturalCorpse_LiveHuman", typeof(Corpse), ThingCategory.Item);
        Race("CustomDeadBody", typeof(Corpse), ThingCategory.Pawn);
        Init();
        Check(Races.SequenceEqual(new[] { alive }), "old race cache excludes corpse variants");
        Check(Scan() == 2 && Pref.Species.SequenceEqual(new[] { Key(alive) }), "scan indexes only live pawn definitions");
        Check(RuleFor(scarf)?.Costs["RA_Neck"] == 1, "Ratkin scarf auto assigned to neck");
        Check(RuleFor(crystal)?.Costs["RA_Neck"] == 1 && RuleFor(crystal).Append, "psychic crystal on Middle auto assigned with original coverage");
        Check(!Include(suit) && RuleFor(suit) == null, "excluded armor covering neck is still excluded");
        Check(RuleFor(harness) == null && Recommend(Key(harness)) == null, "ambiguous multi-region harness stays native");
        Active.Assign(Key(scarf), new Rule { Costs = new() { ["RA_Wrist"] = 1 } });
        Active.Restore(Key(crystal));
        var beforeScan = Format.Write(Active).ToString();
        Check(Scan() == 0 && RuleFor(crystal) == null && RuleFor(scarf).Costs.ContainsKey("RA_Wrist"), "manual rule and explicit reset survive scan");
        Check(!ApplyDefault(Key(crystal)) && !ApplyDefault(Key(scarf)) && Format.Write(Active).ToString() == beforeScan,
            "rescan and regular apply leave edited and explicitly restored settings intact");
        Active.Delete("RA_Neck");
        Check(Scan() == 0 && Active.FindSlot("RA_Neck") == null, "deleted category stays deleted");

        var fresh = new Profile();
        Seed(fresh);
        fresh.FindSlot("RA_Ring").Default = new Amount(5, 2);
        fresh.FindSlot("RA_Wrist").Default = new Amount(2, 2);
        fresh.Paste(null, SlotsXml.Select(Preset).ToDictionary(s => s.Id, s => s.Default));
        Check(fresh.Slots.Count == 9 && fresh.Slots.All(s => fresh.Get(s) == new Amount(1, 1)), "reset restores one per single part");
        var map = Blank<Map>();
        Field(Current.Game, "maps", new List<Map> { map });
        map.info = Blank<MapInfo>();
        Field(map.info, "sizeInt", new IntVec3(4, 1, 1));
        map.cellIndices = new CellIndices(4, 1);
        map.fogGrid = Blank<FogGrid>();
        map.thingGrid = Blank<ThingGrid>();
        Field(map.thingGrid, "map", map);
        map.haulDestinationManager = Blank<HaulDestinationManager>();
        map.listerBuildings = Blank<ListerBuildings>();
        Field(map.listerBuildings, "allBuildingsColonist", new List<Building>());
        var groups = new List<SlotGroup>();
        Field(map.haulDestinationManager, "allGroupsInOrder", groups);
        var zoneManager = Blank<ZoneManager>();
        Field(zoneManager, "map", map);
        var grid = Enumerable.Range(0, 4).Select(i => new List<Thing>()).ToArray();
        Field(map.thingGrid, "thingGrid", grid);
        for (int i = 0; i < 4; i++)
        {
            var cell = new IntVec3(i, 0, 0);
            var obj = Item(i == 2 ? suit : ring, 901 + i);
            obj.def.category = ThingCategory.Item;
            obj.def.thingCategories = new() { Blank<ThingCategoryDef>() };
            Field(obj, "positionInt", cell);
            grid[i].Add(obj);
            if (i == 3) break;
            var zone = Blank<Zone_Stockpile>();
            Field(zone, "zoneManager", zoneManager);
            Field(zone, "label", "Zone " + i);
            Field(zone, "cells", new List<IntVec3> { cell });
            var group = Blank<SlotGroup>();
            Field(group, "parent", zone);
            groups.Add(group);
        }
        var stock = Stock.Read(map);
        Check(stock.Entries.Count == 2 && stock.Entries.Any(x => x.Source == "Zone 0") &&
            stock.Entries.Any(x => x.Source == "Zone 1"), "all stockpile zones and distinct identical items");
        Check(!stock.Entries.Any(x => x.Location.x >= 2), "excluded armor and non-storage ground ignored");
        Check(stock.Entries.Count(x => StockBrowser.Matches(x, "zone 1")) == 1 &&
            stock.Entries.All(x => StockBrowser.Matches(x, "goldring")), "storage and item search");
        stock.Add(grid[0][0], "Shelf", default);
        Check(stock.Entries.Count == 2, "same instance visible through two sources counted once");
        var slotStock = new Stock("RA_Ring");
        slotStock.Add(grid[0][0], "Shelf", default);
        slotStock.Add(Item(scarf, 905), "Shelf", default);
        Check(slotStock.Entries.Count == 1 && slotStock.Entries[0].Item.def == ring, "empty slot picker filters inventory");
        Check(Stock.StorageBuilding(Blank<Building_Storage>()) && Stock.StorageBuilding(Blank<Building_OutfitStand>()),
            "shelves and outfit stands qualify");
        var stand = Blank<Building_OutfitStand>();
        var standContents = new ThingOwner<Thing>(stand);
        Field(stand, "innerContainer", standContents);
        standContents.InnerListForReading.Add(Item(ring, 908));
        stock.ReadContainer(stand, "Stand");
        Check(stock.Entries.Count == 3 && stock.Entries.Last().Source == "Stand", "outfit stand held apparel read once");
        string storageDll = Environment.GetCommandLineArgs().ElementAtOrDefault(4);
        if (File.Exists(storageDll))
        {
            var lib = AssemblyLoadContext.Default.LoadFromAssemblyPath(storageDll);
            var unit = (Building)RuntimeHelpers.GetUninitializedObject(lib.GetType("MagicStorage.Building_StorageUnit", true));
            var owner = ((IThingHolder)unit).GetDirectlyHeldThings();
            var storedRing = Item(ring, 909);
            Field(storedRing, "mapIndexOrState", (sbyte)-1);
            ((ThingOwner<Thing>)owner).InnerListForReading.Add(storedRing);
            stock.ReadContainer(unit, "Magic storage");
            Check(stock.Entries.Last().Item == storedRing && stock.Entries.Last().Holder == unit && !storedRing.Spawned,
                "Magic Storage reads unspawned apparel from actual unit class");
        }
        ThingDef Covered(string id, string layer, params string[] regions)
        {
            var def = Gear(id, layer);
            foreach (string region in regions)
            {
                var g = Blank<BodyPartGroupDef>();
                g.defName = region;
                g.label = region == "Neck" ? "颈部" : region;
                def.apparel.bodyPartGroups.Add(g);
            }
            return def;
        }
        var smokePack = Covered("Apparel_SmokepopBelt", "Belt", "Waist");
        smokePack.label = "烟罐背包";
        var favor = Covered("HVI_RingOfFavor", "Ring", "Neck");
        var mask = Covered("Mask", "MaskLayer", "Eyes", "Mouth", "Eyes");
        var joint = Covered("Accessory", "Unknown", "Waist", "Neck");
        var reverse = Covered("Accessory2", "DifferentLayer", "Neck", "Waist", "Neck");
        var noCoverage = Covered("necklace", "Ring");
        Rule Suggest(ThingDef def) => Coverage.Of(def).Suggest(def, fresh);
        Check(Suggest(smokePack).Costs.Keys.SequenceEqual(new[]{"RA_Pack"}), "backpack name beats generic waist coverage");
        Check(Suggest(favor).Costs.Keys.SequenceEqual(new[]{"RA_Ring"}), "ring layer beats borrowed neck coverage");
        Check(Suggest(mask).Costs.Count == 1 && Suggest(mask).Costs["RA_Face"] == 1, "eyes and mouth share one face cost");
        Check(Suggest(joint) == null && Suggest(mask).Append, "ambiguous coverage gets no recommendation, masks retain original constraints");
        Check(Coverage.Of(joint).Key == Coverage.Of(reverse).Key, "grouping ignores order, duplicates and apparel layer");
        Check(Coverage.Of(noCoverage).Key == "?" && Suggest(noCoverage) == null, "missing coverage never guessed by name");
        var boot = Covered("unknown", "Belt", "Feet");
        fresh.Slots.Add(new Slot { Id = "user_boot", Part = "Foot", Default = new Amount(1, 2) });
        Check(Suggest(boot).Costs.ContainsKey("user_boot"), "unique custom part recognized");
        var inventory = new Stock();
        foreach (var def in new[] { smokePack, favor, joint, reverse, noCoverage })
            inventory.Add(Item(def, 950 + inventory.Entries.Count), "Shelf", default);
        var byRegion = StockBrowser.GroupRows(inventory.Entries, "", "").ToList();
        Check(byRegion.Count == 4 && byRegion.Sum(g => g.Count()) == 5, "inventory coverage groups do not duplicate items");
        Check(StockBrowser.GroupRows(inventory.Entries, "Waist", "").Sum(g => g.Count()) == 3 &&
              StockBrowser.GroupRows(inventory.Entries, "Neck", "").Sum(g => g.Count()) == 3,
              "multi-region items match both filters");
        Check(StockBrowser.GroupRows(inventory.Entries, "Waist", "颈部").Sum(g => g.Count()) == 2 &&
              StockBrowser.GroupRows(inventory.Entries, "?", "").Single().Count() == 1,
              "coverage label search and unspecified filter");
        Check(Reviewed.Items.Count == 666 && Reviewed.Items.Values.Count(v => v == Reviewed.Original) == 326 &&
              Reviewed.Items.Values.Count(v => v == Reviewed.Weapon) == 2 &&
              Reviewed.Items.Values.Count(v => fresh.FindSlot(v) != null) == 338, "reviewed catalog totals");
        Check(new[]{"fxz.ratkinanomaly.update:RA_DiamondsQuiver","fxz.ratkinanomaly.update:RA_SpadesCartridgeBag",
            "fxz.ratkinanomaly.update:RA_HeartsMagazine","rkk.ratknights.core:RKK_RangerQuiver"}
            .All(k => Reviewed.Items[k] == "RA_Belt"), "four quivers and ammunition items use the belt slot");
        Check(Reviewed.Items["natsuki.projecte:EE_SwiftwindRing"] == "RA_Ring" &&
            Reviewed.Items["ancot.kiirorace:Kiiro_AutoCrossBowPack"] == "RA_Pack" &&
            Reviewed.Items["ancot.kiirorace:Kiiro_GoggleII"] == "RA_Head", "ignore hidden edits, keep forehead correction");
        var waist = Blank<BodyPartGroupDef>();
        waist.defName = "Waist";
        foreach (var part in parts.Where(x => x.def.defName == "Head")) part.groups.Add(waist);
        AccessTools.Field(typeof(ApparelProperties), "apparelRelevantGroups").SetValue(null, new[] { hands, forehead, waist });
        var beltLayer = Blank<ApparelLayerDef>();
        beltLayer.defName = "Belt";
        ThingDef WaistGear(string package, string id)
        {
            var g = Gear(id, "Belt");
            g.apparel.layers[0] = beltLayer;
            g.apparel.bodyPartGroups.Add(waist);
            Keys[g] = package + ":" + id;
            Items[Keys[g]] = g;
            return g;
        }
        var dart = WaistGear("ancot.kiirorace", "Kiiro_Apparel_ThrowingCrossKnives");
        var knife = WaistGear("ancot.kiirorace", "Kiiro_Apparel_ThrowingKnives");
        var utility = WaistGear("other", "UtilityA");
        var beltItem = WaistGear("other", "UtilityB");
        var imitation = WaistGear("other", knife.defName);
        var mixedArmor = WaistGear("other", "UnrelatedArmor");
        mixedArmor.apparel.layers.Add(layered.apparel.layers[0]);
        var beltRule = new Rule { Costs = new() { ["RA_Belt"] = 1 } };
        Active.Assign(Keys[dart], beltRule);
        Active.Assign(Keys[knife], beltRule);
        Check(RuleFor(dart) == null && RuleFor(knife) == null && Recommend(Keys[dart]) == null &&
              Recommend(Keys[knife]) == null && Active.Rules.ContainsKey(Keys[dart]), "legacy Kiiro costs inactive without mutating profile");
        Check(!ApparelUtility.CanWearTogether(dart, knife, body) && Pairs.Together(dart, knife, p) &&
              Pairs.Together(knife, dart, p), "both weapon orders bypass vanilla waist overlap");
        Check(new[] { dart, knife }.All(a => Pairs.Together(a, utility, p) && Pairs.Together(utility, a, p)),
              "Kiiro weapons coexist with waist accessories in both orders");
        Check(!Pairs.Together(utility, beltItem, p) && !Pairs.Together(imitation, utility, p) &&
              !Pairs.Together(dart, mixedArmor, p) && !Pairs.Together(knife, knife, p),
              "ordinary waist conflicts, unrelated packages, armor and same weapon unaffected");
        worn.Clear();
        worn.Add(Item(utility, 1210));
        worn.Add(Item(knife, 1211));
        Runtime.Mark(p);
        Check(p.apparel.CanWearWithoutDroppingAnything(dart) && !p.apparel.CanWearWithoutDroppingAnything(beltItem),
              "patched tracker admits dart alongside knife and belt but rejects a conflicting second belt");
        worn[1] = Item(dart, 1212);
        Runtime.Mark(p);
        Check(p.apparel.CanWearWithoutDroppingAnything(knife) && !Api.Worn(p, "RA_Belt").Any(),
              "patched tracker admits knife second with no legacy belt cost");
        worn[0] = Item(knife, 1211);
        Runtime.Mark(p);
        Check(p.apparel.CanWearWithoutDroppingAnything(utility), "patched tracker admits waist gear after both weapons");
        var legacy = WaistGear("ancot.kiirorace", "Kiiro_SmokePopBelt");
        Active.Assign(Keys[legacy], beltRule);
        var doll = Covered("wugongwanou", "Overhead", "Neck");
        Items[Keys[doll] = "w.zhp:wugongwanou"] = doll;
        Active.Assign(Keys[doll], beltRule);
        Check(Recommend(Keys[doll]) == null && Recommend(Keys[legacy]).Costs.ContainsKey("RA_Pack"), "neck exception and translated pack override");
        var existing = Active;
        var profilesBefore = Pref.Profiles.Count;
        var quiver = WaistGear("fxz.ratkinanomaly.update", "RA_DiamondsQuiver");
        Check(PendingRecommendation(Keys[quiver])?.Costs["RA_Belt"] == 1 && ApplyDefault(Keys[quiver]) &&
              RuleFor(quiver).Costs["RA_Belt"] == 1 && Active == existing && Pref.Profiles.Count == profilesBefore,
              "reviewed belt recommendation applies directly to the current profile");
        var manual = new Rule { Append = true, Limit = 7, Costs = new() { ["RA_Wrist"] = 2, ["RA_Belt"] = 3 } };
        Active.Assign(Keys[legacy], manual);
        Check(!ApplyDefault(Keys[legacy]) && !ApplyDefault(Keys[doll]) && RuleFor(legacy).Limit == 7 &&
              RuleFor(legacy).Append && RuleFor(legacy).Costs.Count == 2 && RuleFor(legacy).Costs["RA_Belt"] == 3,
              "automatic path preserves manual mode, limit and multi-slot costs even for reviewed items");
        Check(ApplyDefault(Keys[legacy], true) && RuleFor(legacy).Costs["RA_Pack"] == 1 &&
              RuleFor(doll).Costs["RA_Belt"] == 1 && !ApplyDefault(Keys[knife], true),
              "confirmed editor action only changes requested gear and excludes weapons");
        Check(ApplyDefault(Keys[doll], true) && Active.Reset.Contains(Keys[doll]) && RuleFor(doll) == null &&
              !ApplyDefault(Keys[doll]) && !ApplyDefault("not.loaded:item", true), "confirmed original default restores native behavior");
        Active.Restore(Keys[legacy]);
        Check(!ApplyDefault(Keys[legacy]) && Active.Reset.Contains(Keys[legacy]) && ApplyDefault(Keys[legacy], true) &&
              !Active.Reset.Contains(Keys[legacy]) && RuleFor(legacy).Costs["RA_Pack"] == 1, "only editor can replace explicit reset");
        var removedNeck = Covered("RK_Muffler", "OuterClothing", "Neck");
        Items[Keys[removedNeck] = "solaris.ratkinracemod:RK_Muffler"] = removedNeck;
        Active.Assign(Keys[removedNeck], beltRule);
        Check(!ApplyDefault(Keys[removedNeck], true) && RuleFor(removedNeck).Costs.ContainsKey("RA_Belt") &&
              Active.FindSlot("RA_Neck") == null, "deleted target slot never erases or redirects an existing assignment");
        var novelPack = Covered("OtherThing", "BackPack", "Shoulders");
        var novelGoggles = Covered("UntestedGoggles", "EyeCover", "Eyes");
        novelGoggles.label = "战术护目镜（额头）";
        Check(Suggest(novelPack).Costs.ContainsKey("RA_Pack") && Suggest(novelGoggles).Costs.ContainsKey("RA_Head") &&
              Suggest(Covered("ExoskeletonShield", "ExosuitLayer_Attach", "Torso")) == null &&
              Suggest(Covered("Tool", "Belt", "Waist")) == null, "unlisted gear uses shape, layer and coverage conservatively");
        var gearList = Path.Combine(root, "Tests", "LocalFixture.tsv");
        if (File.Exists(gearList))
        {
            Pref = new Preferences();
            Pref.Profiles.Add(fresh);
            Items.Clear();
            Keys.Clear();
            fresh.FindSlot("RA_Belt").Default = new Amount(2, 1);
            fresh.Paste("OtherHuman", fresh.Snapshot(null));
            int included = 0, excluded = 0;
            var inventorySnapshot = new Stock();
            foreach (var line in File.ReadLines(gearList))
            {
                var cells = line.Split('\t');
                var gear = Gear(cells[0], cells[1].Split(','));
                foreach (string group in cells[3].Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    var g = Blank<BodyPartGroupDef>();
                    g.defName = group;
                    gear.apparel.bodyPartGroups.Add(g);
                }
                CheckFixture(Include(gear) == (cells[2] == "1"), cells[0]);
                if (Include(gear))
                {
                    if (cells.Length >= 6)
                    {
                        Items[Keys[gear] = cells[4]] = gear;
                        var candidate = PendingRecommendation(cells[4]);
                        CheckFixture(Reviewed.Items[cells[4]] == cells[5] &&
                            (cells[5] is "!" or "-" ? candidate == null :
                                candidate?.Costs.Count == 1 && candidate.Costs[cells[5]] == 1), cells[4]);
                        CheckFixture(ApplyDefault(cells[4]) == (candidate != null), cells[4]);
                    }
                    included++;
                    inventorySnapshot.Add(Item(gear, 1000 + included), "test", default);
                }
                else
                    excluded++;
            }

            Check(included == 666 && excluded == 2197, "local 2863-definition layer fixture");
            var converted = Format.Read(Format.Write(Active));
            Check(converted.Rules.Count == 338 && converted.Reset.Count == 0 &&
                converted.Get(converted.FindSlot("RA_Belt"),"OtherHuman").Units == 2 &&
                  Pref.Profiles.Count == 1 && Active == fresh &&
                  Reviewed.Items.All(kv => kv.Value is "-" or "!" ? !converted.Rules.ContainsKey(kv.Key) :
                    converted.Rules[kv.Key].Costs[kv.Value] == 1), "regular apply and XML round trip match all reviewed outcomes without new profile");
            Check(!Items.Keys.Any(k => ApplyDefault(k)), "reapplying all 666 recommendations is idempotent");
            var previous = Path.Combine(root, "Tests", "LocalProfile.xml");
            if (File.Exists(previous))
            {
                var baseline = Format.Read(Format.Parse(File.ReadAllText(previous)));
                Pref.Profiles[0] = Format.Read(Format.Write(baseline));
                var neckAssignments = AssignNewNeckwear();
                var applied = Items.Keys.Count(k => ApplyDefault(k));
                Console.WriteLine($"Profile simulation: {baseline.Rules.Count} saved, {baseline.Reset.Count} restored, {neckAssignments} new neck, {applied} other suggestions applied");
                var snapshot = Format.Write(Active);
                Check(AssignNewNeckwear() == 0 && !Items.Keys.Any(k => ApplyDefault(k)) &&
                    XNode.DeepEquals(Format.Write(Active), snapshot) && baseline.Reset.SetEquals(Active.Reset) &&
                    Pref.Profiles.Count == 1, "repeat scans preserve restored gear and do not create profiles");
                foreach (var key in Active.Rules.Keys.Except(baseline.Rules.Keys).ToArray())
                    Active.Rules.Remove(key);
                Check(XNode.DeepEquals(Format.Write(Active), Format.Write(baseline)),
                    "all existing rules, amounts, custom slots and race overrides survive default scan and apply");
            }
            var categories = StockBrowser.GroupRows(inventorySnapshot.Entries, "", "").ToList();
            Console.WriteLine($"Local categories: {categories.Count}, items: {categories.Sum(c => c.Count())}");
            Check(categories.Sum(g => g.Count()) == included &&
                categories.All(g => g.All(e => Coverage.Of(e.Item.def).Key == g.Key)), "all local candidates have a single coverage group");
        }

        Console.WriteLine("PASS " + total);
    }
}
