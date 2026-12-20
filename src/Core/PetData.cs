using Meitou.Modding;

namespace OutpostServices.Core;

/// <summary>
/// test40 (author 19.12: Mars had no model; log 23:08 "body mesh not found: ./mods/KenshiShop/character/animals/mars/ksm.mesh"): Mars's race
/// (KenshiShop.mod 11800) names its mesh and textures in KenshiShop's folder, which is not installed; the files ship in this mod's
/// character/animals/mars (from KenshiShop 1.1.5), and the race's paths are pointed there in the data phase. Logged: OS_PET_DATA.
/// </summary>
public static class PetData
{
    const string Old = "./mods/KenshiShop/";
    const string New = "./mods/OutpostServices/";

    public static void Apply(ModDataContext context)
    {
        const string race = "11800-KenshiShop.mod";
        if (context.Data.Find(race) is not { } found)
        {
            context.Log($"OS_PET_DATA {race} missing: Mars keeps no model");
            return;
        }

        var keys = found.Filenames.Where(f => f.Value.StartsWith(Old, StringComparison.OrdinalIgnoreCase)).Select(f => f.Key).ToList();
        if (keys.Count == 0)
        {
            context.Log($"OS_PET_DATA {race}: no path in {Old}");
            return;
        }

        var edit = context.Edit(race);
        foreach (var key in keys) edit.Filenames[key] = New + edit.Filenames[key][Old.Length..];
        context.Log($"OS_PET_DATA {race}: {keys.Count} paths {Old} -> {New} ({string.Join(", ", keys)})");
    }
}
