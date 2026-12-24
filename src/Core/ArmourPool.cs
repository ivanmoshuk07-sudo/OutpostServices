using Meitou.Data.Fcs;
using Meitou.Modding;

namespace OutpostServices.Core;

/// <summary>
/// test61 (author 23.12): KenshiShop's ArmourPool.lua: the waystation's armour list (11910, 83 vanilla records in the .mod) also gets every matching
/// ARMOUR record of the enabled mods, read from the merged game data, so no mod becomes a dependency and a changed mod list needs nothing here.
/// The rule is KenshiShop's: class light (1) or medium (2) in any slot except devices (10, 11); cloth (0) only on the head (slots 3, 4); never heavy
/// (3); technical names skipped. Entries are written as the list's own (0, 100, 0): an equal weight each. In Meitou a list is read at a shop's fill,
/// so goods already on the shelves stay until the next restock. Logged: OS_ARMOUR_POOL.
/// </summary>
public static class ArmourPool
{
    const string Pool = "11910-KenshiShop.mod";
    static readonly string[] Technical = ["placeholder", "wip", "attachment", "haircut", "кандал", "shackle", "оков", "dont use", "don't use", "do not use"];

    public static void Apply(ModDataContext context)
    {
        if (context.Data.Find(Pool) is not { } pool)
        {
            context.Log($"OS_ARMOUR_POOL {Pool} missing: the waystation sells no armour");
            return;
        }

        var present = pool.GetReferences("clothing").Select(r => r.TargetStringId).ToHashSet(StringComparer.Ordinal);
        int before = present.Count, scanned = 0;
        var added = new List<FcsReference>();
        var skipped = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var mods = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var armour in context.Data.OfType(FcsRecordType.Armour).OrderBy(r => r.StringId, StringComparer.Ordinal))
        {
            scanned++;
            if (Refusal(armour) is { } why)
            {
                skipped[why] = skipped.GetValueOrDefault(why) + 1;
                continue;
            }

            if (!present.Add(armour.StringId)) continue;
            added.Add(new FcsReference(armour.StringId, 0, 100, 0));
            string mod = armour.StringId[(armour.StringId.IndexOf('-') + 1)..];
            mods[mod] = mods.GetValueOrDefault(mod) + 1;
        }

        if (added.Count > 0) context.Edit(Pool).References["clothing"] = added;   // adds to the list's own entries (docs/formats/fcs-mod.md "Merging")
        context.Log($"OS_ARMOUR_POOL armour={scanned} before={before} added={added.Count} skipped={Text(skipped)}");
        if (added.Count > 0) context.Log($"OS_ARMOUR_POOL_MODS {Text(mods)}");
    }

    static string Text(SortedDictionary<string, int> counts) => string.Join(", ", counts.Select(c => $"{c.Key}={c.Value}"));

    /// <summary>Why a record is not sold; null when it is.</summary>
    static string? Refusal(Meitou.Data.GameRecord armour)
    {
        int kind = armour.GetInt("class", -1), slot = armour.GetInt("slot", -1);
        if (kind < 0 || slot < 0) return "no-class";
        if (slot is 10 or 11) return "device";
        if (kind == 3) return "heavy";
        if (kind == 0 && slot is not (3 or 4)) return "cloth";
        string name = armour.Name;
        if (name.Length == 0 || name[0] == '!') return "name";
        return Technical.Any(t => name.Contains(t, StringComparison.OrdinalIgnoreCase)) ? "name" : null;
    }
}
