global using System;
global using System.Linq;
global using System.Collections.Generic;
global using Verse;
global using RimWorld;
global using UnityEngine;
global using static RimAccessories.Hub;
using System.Xml.Linq;
using System.Xml;
using System.IO;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("RimAccessoriesTests")]
[assembly: System.Reflection.AssemblyVersion("0.1.6.0")]
namespace RimAccessories;
public sealed class SlotDef : Def
{
    public string part, child;
    public int units = 1, limbs = 1;
}

public sealed class MappingDef : Def
{
    public string item;
    public List<Cost> costs = new();
    public bool append;
    public int limit;
    public int priority;
}

public sealed class Cost
{
    public string slot;
    public int count = 1;
}

public sealed class RaceSlotDef : Def
{
    public string race, slot;
    public int units = 1, limbs = 1;
}

internal readonly record struct Amount(int Units, int Limbs)
{
    internal Amount Clamp(Slot s) => new(Math.Clamp(Units, 0, s.Max), s.Free ? 1 : Math.Clamp(Limbs, 0, 10));
    public int Total => Units * Limbs;
}

internal sealed class Slot
{
    public string Id, Name = "", Part = "", Child = "";
    public Amount Default;
    public bool Free => string.IsNullOrEmpty(Part);
    public int Max => Free ? 10 : Id == "RA_Ring" ? 5 : 3;
    public string Title => Name.Length > 0 ? Name : SlotsXml.Find(d => d.defName == Id)?.label ?? Id;

    public Slot Copy() => (Slot)MemberwiseClone();
}

internal sealed class Rule
{
    public bool Append;
    public int Limit;
    public Dictionary<string, int> Costs = new();
    public Rule Copy() => new()
    {
        Append = Append,
        Limit = Limit,
        Costs = new(Costs)
    };
}

internal sealed class Profile
{
    public string Name = "Default";
    public List<Slot> Slots = new();
    public Dictionary<string, Rule> Rules = new();
    public Dictionary<string, Dictionary<string, Amount>> Races = new();
    public HashSet<string> Reset = new();
    public HashSet<string> Deleted = new();
    public Slot FindSlot(string id) => Slots.Find(s => s.Id == id);
    public Amount Get(Slot s, string race = null) => race != null && Races.TryGetValue(race, out var t) && t.TryGetValue(s.Id, out var n) ? n.Clamp(s) : s.Default.Clamp(s);
    public Dictionary<string, Amount> Snapshot(string race) => Slots.ToDictionary(s => s.Id, s => Get(s, race));
    public void Paste(string race, Dictionary<string, Amount> src)
    {
        var dest = Snapshot(race);
        foreach (var s in Slots)
            if (src.TryGetValue(s.Id, out var a))
                dest[s.Id] = a.Clamp(s);
        if (race == null)
        {
            foreach (var s in Slots)
                s.Default = dest[s.Id];
        }
        else
            Races[race] = dest;
    }

    public void Restore(string k)
    {
        Rules.Remove(k);
        Reset.Add(k);
    }

    public void Assign(string k, Rule rule)
    {
        Rules[k] = rule.Copy();
        Reset.Remove(k);
    }

    public void Delete(string id)
    {
        Slots.RemoveAll(s => s.Id == id);
        Deleted.Add(id);
        foreach (var t in Races.Values)
            t.Remove(id);
        foreach (var kv in Rules.ToArray())
            if (kv.Value.Costs.Remove(id) && kv.Value.Costs.Count == 0)
                Restore(kv.Key);
    }
}

internal static class Format
{
    const int Version = 1;
    static XAttribute A(string k, object v) => new(k, v ?? "");
    static string S(XElement e, string k, string fallback = "") => (string)e.Attribute(k) ?? fallback;
    static int I(XElement e, string k, int max = 10, int fallback = 0) => Math.Clamp((int? )e.Attribute(k) ?? fallback, 0, max);
    static string Required(XElement e, string k)
    {
        string s = S(e, k).Trim();
        if (s.Length == 0 || s.Length > 512 || s.Any(char.IsControl))
            throw new InvalidDataException(k);
        return s;
    }

    public static XElement Write(Profile p) => new("RimAccessories", A("version", Version), A("name", p.Name), p.Slots.Select(s => new XElement("slot", A("id", s.Id), A("name", s.Name), A("part", s.Part), A("child", s.Child), A("units", s.Default.Units), A("limbs", s.Default.Limbs))), p.Rules.Select(r => new XElement("rule", A("item", r.Key), A("append", r.Value.Append), A("limit", r.Value.Limit), r.Value.Costs.Select(c => new XElement("cost", A("id", c.Key), A("n", c.Value))))), p.Races.Select(t => new XElement("race", A("id", t.Key), t.Value.Select(c => new XElement("amount", A("id", c.Key), A("units", c.Value.Units), A("limbs", c.Value.Limbs))))), p.Reset.Select(k => new XElement("original", A("item", k))), p.Deleted.Select(k => new XElement("removed", A("id", k))));
    public static XElement Parse(string text)
    {
        using var sr = new StringReader(text);
        using var r = XmlReader.Create(sr, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 32000000 });
        return XElement.Load(r);
    }

    public static Profile Read(XElement e)
    {
        if (e.Name != "RimAccessories" || I(e, "version", 9999) != Version)
            throw new InvalidDataException("profile version");
        var p = new Profile
        {
            Name = Required(e, "name")
        };
        var ids = new Dictionary<string, Slot>();
        foreach (var x in e.Elements("slot"))
        {
            var s = new Slot
            {
                Id = Required(x, "id"),
                Name = S(x, "name"),
                Part = S(x, "part"),
                Child = S(x, "child")
            };
            if (s.Id == "RA_Ring")
            {
                s.Part = "Hand";
                s.Child = "Finger";
            }

            s.Default = new Amount(I(x, "units"), I(x, "limbs")).Clamp(s);
            ids.Add(s.Id, s);
            p.Slots.Add(s);
        }

        foreach (var x in e.Elements("rule"))
        {
            var r = new Rule
            {
                Limit = I(x, "limit", 100),
                Append = (bool? )x.Attribute("append") ?? false
            };
            foreach (var c in x.Elements("cost"))
            {
                var id = Required(c, "id");
                if (!ids.ContainsKey(id) || I(c, "n", 100) == 0)
                    throw new InvalidDataException(id);
                r.Costs.Add(id, I(c, "n", 100));
            }

            if (r.Costs.Count == 0)
                throw new InvalidDataException("cost");
            p.Rules.Add(Required(x, "item"), r);
        }

        foreach (var x in e.Elements("race"))
        {
            var d = new Dictionary<string, Amount>();
            foreach (var c in x.Elements("amount"))
            {
                var id = Required(c, "id");
                if (ids.TryGetValue(id, out var slot))
                    d.Add(id, new Amount(I(c, "units"), I(c, "limbs")).Clamp(slot));
            }

            p.Races.Add(Required(x, "id"), d);
        }

        foreach (var x in e.Elements("original"))
            p.Reset.Add(Required(x, "item"));
        foreach (var x in e.Elements("removed"))
            p.Deleted.Add(Required(x, "id"));
        return p;
    }
}

public sealed class Preferences : ModSettings
{
    internal List<Profile> Profiles = new();
    internal List<string> Known = new(), Species = new(), Expanded = new();
    internal bool WelcomeSent;
    internal int CurrentIndex, Width = 330, Size = 52;
    internal Profile Active => Profiles[CurrentIndex];

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref WelcomeSent, "welcomeSent", false);
        Scribe_Values.Look(ref Width, "panelWidth", 330);
        Scribe_Values.Look(ref Size, "tileSize", 52);
        Scribe_Values.Look(ref CurrentIndex, "active", 0);
        Scribe_Collections.Look(ref Expanded, "open", LookMode.Value);
        Scribe_Collections.Look(ref Known, "gear", LookMode.Value);
        Scribe_Collections.Look(ref Species, "races", LookMode.Value);
        string xml = Scribe.mode == LoadSaveMode.Saving ? new XElement("profiles", Profiles.Select(Format.Write)).ToString(SaveOptions.DisableFormatting) : null;
        Scribe_Values.Look(ref xml, "profileXml");
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            Known ??= new();
            Species ??= new();
            Expanded ??= new();
            Width = Math.Clamp(Width, 160, 800);
            Size = Math.Clamp(Size, 36, 96);
            if (!string.IsNullOrEmpty(xml))
                foreach (var e in Format.Parse(xml).Elements("RimAccessories"))
                {
                    try
                    {
                        Profiles.Add(Format.Read(e));
                    }
                    catch (Exception ex)
                    {
                        Log.Warning("[RimAccessories] Invalid profile: " + ex.Message);
                    }
                }

            CurrentIndex = Math.Clamp(CurrentIndex, 0, Math.Max(0, Profiles.Count - 1));
        }
    }
}
