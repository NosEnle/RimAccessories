namespace RimAccessories;

// Group by the body's actual coverage IDs, independent of language, layer,
// order in the XML and any chosen slot overrides.
internal sealed class Coverage
{
    static readonly Dictionary<ThingDef, Coverage> Cache = new();
    internal static void Clear() => Cache.Clear();
    internal static Coverage Of(ThingDef def)
    {
        if (!Cache.TryGetValue(def, out var info))
            Cache[def] = info = new Coverage(def);
        return info;
    }

    internal readonly BodyPartGroupDef[] Groups;
    internal readonly string Key;
    internal static string Unknown => T("RA_NoCoverage", "Unspecified coverage");
    internal static string Name(BodyPartGroupDef g) => g.label.NullOrEmpty() ? g.defName : g.label;
    internal string Label => Groups.Length == 0 ? Unknown : string.Join(" + ", Groups.Select(Name));
    internal bool Matches(string region) => string.IsNullOrEmpty(region) ||
        (region == "?" ? Groups.Length == 0 : Groups.Any(g => g.defName == region));

    Coverage(ThingDef def)
    {
        Groups = def.apparel?.bodyPartGroups?.Where(g => g != null && !g.defName.NullOrEmpty())
            .DistinctBy(g => g.defName).OrderBy(g => g.defName, StringComparer.Ordinal).ToArray()
            ?? Array.Empty<BodyPartGroupDef>();
        Key = Groups.Length == 0 ? "?" : string.Join("+", Groups.Select(g => g.defName));
    }

// Coverage still drives grouping and filtering. A recommendation describes
    // the item itself, not every region protected by that item.
    internal Rule Suggest(ThingDef def, Profile profile, string key = null)
    {
        if (!Reviewed.Items.TryGetValue(key ?? Hub.Key(def), out var slot))
            slot = Infer(def, profile);
        if (slot == null || slot == Reviewed.Original || slot == Reviewed.Weapon ||
            profile.FindSlot(slot) == null)
            return null;
        return new Rule
        {
            Append = Groups.Length > 1 || (slot == "RA_Neck" && NeckOnly(def)),
            Costs = new() { [slot] = 1 }
        };
    }

    // For new mods, use strong item/layer evidence before broad coverage.
    // Do not treat every Belt-layer utility, torso module or arm weapon as jewelry.
    string Infer(ThingDef def, Profile profile)
    {
        if (Groups.Length == 0)
            return null;
        var layers = def.apparel.layers;
        bool Layer(params string[] ids) => layers.Any(l => l != null && ids.Contains(l.defName));
        bool Covers(params string[] ids) => Groups.Any(g => ids.Contains(g.defName));
        string text = (def.label + " " + def.defName).Replace("_", " ").Replace("-", " ");
        bool Has(params string[] words) => words.Any(w => text.Contains(w, StringComparison.OrdinalIgnoreCase));
        bool Token(string word) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Contains(word, StringComparer.OrdinalIgnoreCase) || def.defName.EndsWith(word, StringComparison.Ordinal);

        if (layers.Any(l => l?.defName?.StartsWith("ExosuitLayer_", StringComparison.Ordinal) == true) ||
            Layer("ChainMail", "ChainMailNeck", "Underwear", "OuterMedal") ||
            Has("内衣", "外骨骼", "锁子甲", "机甲模块", "underwear", "exoskeleton", "chainmail"))
            return null;
        if (Has("耳坠", "耳环", "耳钉", "耳饰", "earring", "ear stud")) return "RA_Ear";
        if (Has("手镯", "手链", "腕带", "bracelet", "wristband")) return "RA_Wrist";
        if (Has("戒指", "指环", "扳指", "对戒") || Token("ring")) return "RA_Ring";
        if (Has("围巾", "项链", "领带", "吊坠", "挂坠", "项圈", "脖套", "围脖", "necklace", "scarf", "muffler", "pendant", "collar"))
            return "RA_Neck";
        if (Has("额头", "头戴", "发饰", "发夹", "头饰", "forehead", "headset", "headband")) return "RA_Head";
        if (Has("眼镜", "眼罩", "护目镜", "面具", "假面", "面甲", "面罩", "面饰", "呼吸器", "goggles", "glasses", "mask", "respirator"))
            return "RA_Face";
        if (Has("腰包", "腰挂", "腰带", "waist pack", "waist pouch", "fannypack") || Layer("yaodai")) return "RA_Belt";
        if (Has("背包", "双肩包", "斜挎包", "书包", "背袋", "backpack", "rucksack", "satchel") ||
            Layer("BackPack", "Backpack", "Kiiro_Bag", "kuabao")) return "RA_Pack";
        if (Has("shieldbelt", "shield belt") || Token("belt")) return "RA_Belt";
        if (Layer("Ancot_Shield", "Shield", "MNShield", "Nivarian_ShieldPhysic") ||
            Has("盾牌", "塔盾", "木盾", "重盾", "臂盾", "buckler", "tower shield") ||
            (Token("shield") && Covers("Hand", "Hands", "LeftHand", "RightHand", "Arms")))
            return "RA_Shield";
        if (Layer("Ring", "HVI_ApparelLayer_RingOfFavor")) return "RA_Ring";
        if (Layer("Wrist", "Bracelet")) return "RA_Wrist";
        if (Layer("Ear", "Earring")) return "RA_Ear";
        if (Layer("Amulet", "Necklace") && Covers("Neck", "Torso")) return "RA_Neck";
        if (Has("无人机", "靶向器", "发射器", "投射器", "冲击枪", "错乱枪", "drone", "targeter", "launcher"))
            return null;
        if (Covers("Eyes", "Eye", "Face", "Mouth", "Nose") ||
            (Layer("EyeCover", "OnFace") && Covers("FullHead", "UpperHead", "Head"))) return "RA_Face";
        if (Covers("Ears", "Ear", "LeftEar", "RightEar")) return "RA_Ear";
        if (Covers("Finger", "Fingers", "MiddleFingers")) return "RA_Ring";
        if (Covers("Wrist", "Wrists")) return "RA_Wrist";
        if (NeckOnly(def)) return "RA_Neck";
        if (Groups.Length != 1) return null;
        string part = Key switch
        {
            "Feet" => "Foot", "Arms" => "Arm", "Shoulders" => "Shoulder",
            "Legs" => "Leg", "Hands" => "Hand", _ => Key
        };
        var custom = profile.Slots.Where(s => !s.Free && s.Part == part &&
            s.Id is not ("RA_Ring" or "RA_Belt" or "RA_Pack" or "RA_Shield" or "RA_Head" or
                         "RA_Face" or "RA_Neck" or "RA_Ear" or "RA_Wrist")).Take(2).ToArray();
        return custom.Length == 1 ? custom[0].Id : null;
    }
}

