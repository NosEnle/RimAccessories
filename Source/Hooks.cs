using HarmonyLib;
using System.Reflection;
using System.Reflection.Emit;
using Verse.AI;

namespace RimAccessories;
// Keep the pawn at the vanilla pair-check call sites. Global generation, previews
// and unrelated BodyDef-only checks therefore keep their original semantics.
[HarmonyPatch]
internal static class Pairs
{
    static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (var name in new[]
        {
            "Wear",
            "WouldReplaceLockedApparel",
            "CanWearWithoutDroppingAnything"
        }

        )
            yield return AccessTools.Method(typeof(Pawn_ApparelTracker), name);
        foreach (var t in new[]
        {
            typeof(JobDriver_Wear),
            typeof(JobDriver_ForceTargetWear)
        }

        )
            foreach (var name in new[]
            {
                "Notify_Starting",
                "TryUnequipSomething",
                "GetCurrentWearSound"
            }

            )
                yield return AccessTools.Method(t, name);
        yield return AccessTools.Method(typeof(JobGiver_OptimizeApparel), "ApparelScoreGain");
        yield return AccessTools.Method(typeof(JobDriver_UseOutfitStand), "Notify_Starting");
        yield return AccessTools.Method(typeof(ApparelUtility), "GetApparelReplacedByNewApparel");
    }

    static bool WaistWeapon(ThingDef def) =>
        def?.defName is "Kiiro_Apparel_ThrowingCrossKnives" or "Kiiro_Apparel_ThrowingKnives" &&
        FreeWeapon(Keys.TryGetValue(def, out var key) ? key : Key(def));

    static bool WaistAccessory(ThingDef def) => Include(def) &&
        def.apparel.bodyPartGroups?.Any(g => g?.defName == "Waist") == true;

    internal static bool Together(ThingDef a, ThingDef b, Pawn p)
    {
        if (Ready && Human(p) &&
            (RuleFor(a)?.Append == false || RuleFor(b)?.Append == false ||
             (a != b && ((WaistWeapon(a) && (WaistWeapon(b) || WaistAccessory(b))) ||
                         (WaistWeapon(b) && WaistAccessory(a))))) &&
            !PawnGenerator.IsBeingGenerated(p))
            return true;
        return ApparelUtility.CanWearTogether(a, b, p.RaceProps.body);
    }

    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        var list = instructions.ToList();
        int n = 0;
        for (int i = 2; i < list.Count; i++)
        {
            if (!list[i].Calls(AccessTools.Method(typeof(ApparelUtility), "CanWearTogether")) || !list[i - 1].LoadsField(AccessTools.Field(typeof(RaceProperties), "body")) || !list[i - 2].Calls(AccessTools.PropertyGetter(typeof(Pawn), "RaceProps")))
                continue;
            for (int j = i - 2; j < i; j++)
            {
                list[j].opcode = OpCodes.Nop;
                list[j].operand = null;
            }

            list[i].operand = AccessTools.Method(typeof(Pairs), nameof(Together));
            n++;
        }

        if (n == 0)
            Log.Warning("[RimAccessories] Unrecognized pair check: " + __originalMethod);
        return list;
    }
}

[HarmonyPatch(typeof(Pawn_ApparelTracker), "Wear")]
internal static class Admit
{
    static bool Prefix(Pawn_ApparelTracker __instance, Apparel __0)
    {
        var p = __instance.pawn;
        if (__0 == null || !Ready || !Human(p) || PawnGenerator.IsBeingGenerated(p) || RuleFor(__0.def) == null)
            return true;
        if (Runtime.Allow(p, __0.def) && __0.PawnCanWear(p, true) && EquipmentUtility.CanEquip(__0, p) && ApparelUtility.HasPartsToWear(p, __0.def))
            return true;
        // Some integrations detach an item before asking to equip it.
        if (!__0.Destroyed && !__0.Spawned && __0.ParentHolder == null && p.Spawned)
        {
            if (p.inventory?.innerContainer.TryAdd(__0, false) != true)
                GenPlace.TryPlaceThing(__0, p.Position, p.Map, ThingPlaceMode.Near);
        }

        return false;
    }
}

[HarmonyPatch(typeof(Pawn_ApparelTracker), "CanWearWithoutDroppingAnything")]
internal static class CapacityGate
{
    static void Postfix(Pawn_ApparelTracker __instance, ThingDef __0, ref bool __result)
    {
        if (__result && !Runtime.Allow(__instance.pawn, __0))
            __result = false;
    }
}

[HarmonyPatch(typeof(JobGiver_OptimizeApparel), "ApparelScoreGain")]
internal static class PolicyGate
{
    // Use the same instance filter as TryGiveJob, including durability,
    // quality and special filters. Never cache a pawn's current policy.
    internal static bool Allows(Pawn p, Apparel item) =>
        !Ready || item?.def == null || !Keys.ContainsKey(item.def) || !Human(p) ||
        p.outfits?.CurrentApparelPolicy?.filter?.Allows(item) != false;

    static bool Prefix(Pawn __0, Apparel __1, ref float __result)
    {
        if (__1 == null || (Allows(__0, __1) && Runtime.Allow(__0, __1.def)))
            return true;
        __result = -1000f;
        return false;
    }
}

[HarmonyPatch]
internal static class ReservationGate
{
    internal static IEnumerable<MethodBase> Drivers(string method)
    {
        yield return AccessTools.Method(typeof(JobDriver_Wear), method);
        yield return AccessTools.Method(typeof(JobDriver_ForceTargetWear), method);
    }

    static IEnumerable<MethodBase> TargetMethods() => Drivers("TryMakePreToilReservations");

    internal static (Pawn wearer, Apparel item) Targets(JobDriver driver)
    {
        var job = driver.job;
        return driver is JobDriver_ForceTargetWear
            ? (job.targetA.Thing as Pawn, job.targetB.Thing as Apparel)
            : (driver.pawn, job.targetA.Thing as Apparel);
    }

    static bool Prefix(JobDriver __instance, ref bool __result)
    {
        if (!Ready)
            return true;
        var (p, a) = Targets(__instance);
        if (a == null || !Human(p))
            return true;
        if (!__instance.job.playerForced && !PolicyGate.Allows(p, a))
        {
            __result = false;
            return false;
        }
        if (RuleFor(a.def) == null || (Runtime.Allow(p, a.def) && a.PawnCanWear(p, true) && EquipmentUtility.CanEquip(a, p)))
            return true;
        __result = false;
        return false;
    }
}

// MakeNewToils runs on load as well as on job start. Stop an obsolete
// automatic order before it can take gear or remove conflicting apparel.
[HarmonyPatch]
internal static class WearPolicyCheck
{
    static IEnumerable<MethodBase> TargetMethods() => ReservationGate.Drivers("MakeNewToils");

    static void Postfix(JobDriver __instance)
    {
        if (__instance.job.playerForced)
            return;
        var (p, a) = ReservationGate.Targets(__instance);
        if (a?.def != null && Keys.ContainsKey(a.def) && Human(p))
            __instance.AddFailCondition(() => !PolicyGate.Allows(p, a));
    }
}

[HarmonyPatch(typeof(FloatMenuOptionProvider_Wear), "GetSingleOptionFor", new[] { typeof(Thing), typeof(FloatMenuContext) })]
internal static class MenuGate
{
    static void Postfix(Thing __0, FloatMenuContext __1, ref FloatMenuOption __result)
    {
        if (__result != null && !__result.Disabled && __0 is Apparel a && !Runtime.Allow(__1.FirstSelectedPawn, a.def))
            __result = new FloatMenuOption(a.LabelCap + " · " + T("RA_SlotOrCopyLimitReached", "Slot or copy limit reached"), null);
    }
}

[HarmonyPatch(typeof(ApparelUtility), "HasPartsToWear")]
internal static class Parts
{
    // Replace the vanilla coverage test only when custom slots replace coverage.
    // Any separate race, biocode or life-stage checks still run.
    [HarmonyPriority(Priority.Low)]
    static bool Prefix(Pawn __0, ThingDef __1, ref bool __result)
    {
        if (RuleFor(__1)?.Append != false || !Human(__0) || PawnGenerator.IsBeingGenerated(__0))
            return true;
        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(Pawn_ApparelTracker), "Notify_LostBodyPart")]
internal static class Damage
{
    static bool Keep(Pawn p, ThingDef d)
    {
        if (Runtime.Manage(p) && RuleFor(d) != null)
            return true;
        return ApparelUtility.HasPartsToWear(p, d);
    }

    static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> src) => src.MethodReplacer(AccessTools.Method(typeof(ApparelUtility), "HasPartsToWear"), AccessTools.Method(typeof(Damage), nameof(Keep)));
    static void Postfix(Pawn_ApparelTracker __instance) => Runtime.Mark(__instance.pawn);
}

[HarmonyPatch(typeof(HediffSet), "DirtyCache")]
internal static class Health
{
    static void Postfix(HediffSet __instance) => Runtime.Mark(__instance.pawn);
}

[HarmonyPatch(typeof(Pawn_ApparelTracker), "Notify_ApparelAdded")]
internal static class Added
{
    static void Postfix(Pawn_ApparelTracker __instance, Apparel __0) => Runtime.Record(__instance.pawn, __0, true);
}

[HarmonyPatch(typeof(Pawn_ApparelTracker), "Notify_ApparelRemoved")]
internal static class Removed
{
    static void Postfix(Pawn_ApparelTracker __instance, Apparel __0) => Runtime.Record(__instance.pawn, __0, false);
}

[HarmonyPatch(typeof(Pawn_ApparelTracker), "ExposeData")]
internal static class SaveOrder
{
    static void Postfix(Pawn_ApparelTracker __instance)
    {
        var p = __instance.pawn;
        if (p == null || p.def?.race?.Humanlike != true)
            return;
        var h = Runtime.State(p);
        if (Scribe.mode == LoadSaveMode.Saving)
            h.UpdateList(__instance.WornApparel.Select(a => a.thingIDNumber));
        Scribe_Collections.Look(ref h.Order, "rimAccessoriesOrder", LookMode.Value);
        Scribe_Collections.Look(ref h.ToStore, "rimAccessoriesUnload", LookMode.Value);
        h.Order ??= new();
        h.ToStore ??= new();
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
            h.UpdateList(__instance.WornApparel.Select(a => a.thingIDNumber));
        h.Dirty = true;
    }
}

[HarmonyPatch(typeof(Pawn_ApparelTracker), "ApparelTrackerTickRare")]
internal static class Recheck
{
    static void Postfix(Pawn_ApparelTracker __instance) => Runtime.Tick(__instance.pawn);
}
