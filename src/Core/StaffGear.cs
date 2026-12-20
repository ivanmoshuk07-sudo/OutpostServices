using Meitou.Data.Fcs;
using Meitou.Modding;

namespace OutpostServices.Core;

/// <summary>
/// test45 (author 20.12): the police chief (KenshiShop 7310) carries the Falling Sun (rebirth 52306) on his back and a Katana (476) at his hip
/// instead of the Naginata (rebirth 52308); weapons of Edgewalkers (1070, Edge Type 1-3) instead of Catun Scrapmaster / Old-Eye Blades.
/// Meitou's character generator: "weapons" val0 quantity (> 0), val1 the pool (0 hip, else back), val2 an absolute chance; "weapon level" the
/// manufacturer by relative weight (val0, 0 = 100). A reference is removed by all three values int.MaxValue (docs/formats/fcs-mod.md). Data only:
/// a chief made after this gets them. Logged: OS_GEAR.
/// </summary>
public static class StaffGear
{
    const string Chief = "7310-KenshiShop.mod";
    const int Removed = int.MaxValue;

    public static void Apply(ModDataContext context)
    {
        if (context.Data.Find(Chief) is null)
        {
            context.Log($"OS_GEAR {Chief} missing: chief keeps his weapons");
            return;
        }

        foreach (var needed in new[] { "52306-rebirth.mod", "476-gamedata.base", "1070-gamedata.base" })
            if (context.Data.Find(needed) is null)
            {
                context.Log($"OS_GEAR {needed} missing: chief keeps his weapons");
                return;
            }

        var chief = context.Edit(Chief);
        chief.References["weapons"] =
        [
            new FcsReference("52308-rebirth.mod", Removed, Removed, Removed),   // Naginata
            new FcsReference("52306-rebirth.mod", 1, 1, 100),                   // Falling Sun, back
            new FcsReference("476-gamedata.base", 1, 0, 100),                   // Katana, hip
        ];
        chief.References["weapon level"] =
        [
            new FcsReference("1057-gamedata.base", Removed, Removed, Removed),  // Catun Scrapmaster
            new FcsReference("927-gamedata.base", Removed, Removed, Removed),   // Old-Eye Blades
            new FcsReference("1070-gamedata.base", 100, 0, 0),                  // Edgewalkers: Edge Type 1-3
        ];
        context.Log($"OS_GEAR {Chief}: weapons Falling Sun (back) + Katana (hip), Naginata removed; weapon level Edgewalkers (Edge Type 1-3),"
            + " Catun Scrapmaster and Old-Eye Blades removed");
        Traders(context);
    }

    /// <summary>
    /// test46 (author 20.12: the weapons trader half naked, glasses on the headless prosthetics trader): every shop trader is dressed as the bar's
    /// bartender (7301: Halfpants (ragged) 551 + Trader's Leathers 2163): their other clothing entries are removed (int.MaxValue), so the
    /// skeleton's hats and goggles go too. Data only: a trader made after this wears it.
    /// </summary>
    static void Traders(ModDataContext context)
    {
        const string bartender = "7301-KenshiShop.mod";
        var outfit = context.Data.Find(bartender)?.GetReferences("clothing")
            .Select(r => new FcsReference(r.TargetStringId, r.Values.Value0, r.Values.Value1, r.Values.Value2)).ToList() ?? [];
        if (outfit.Count == 0)
        {
            context.Log($"OS_GEAR {bartender} has no clothing: traders keep theirs");
            return;
        }

        foreach (var id in new[] { "7303-KenshiShop.mod", "7305-KenshiShop.mod", "7307-KenshiShop.mod", "7309-KenshiShop.mod", "7311-KenshiShop.mod" })
        {
            if (context.Data.Find(id) is not { } trader) continue;
            var keep = outfit.Select(r => r.TargetStringId).ToHashSet(StringComparer.Ordinal);
            var list = new List<FcsReference>();
            int removed = 0;
            foreach (var r in trader.GetReferences("clothing"))
                    if (!keep.Contains(r.TargetStringId))
                    {
                        list.Add(new FcsReference(r.TargetStringId, Removed, Removed, Removed));
                        removed++;
                    }

            list.AddRange(outfit);
            context.Edit(id).References["clothing"] = list;
            context.Log($"OS_GEAR {id} \"{trader.Name}\": clothing as {bartender} ({string.Join(" + ", outfit.Select(r => r.TargetStringId))}), {removed} removed");
        }
    }
}
