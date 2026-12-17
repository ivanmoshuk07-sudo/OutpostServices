using Meitou.Data.Fcs;
using Meitou.Modding;

namespace OutpostServices.Core;

/// <summary>
/// Test mode for in-game checks (author's request 17.12): on only while the mod folder has <c>test_mode.txt</c>. During the data phase it
/// changes the mod's records in memory (the .mod file stays as KenshiShop's): research 200-207 at level 1, 1 hour, no cost and no
/// requirements; buildings 100-107 cost 1 building material and build 100 times faster. Each change is logged as OS_TEST_EDIT.
/// </summary>
public static class TestMode
{
    public const string FlagFile = "test_mode.txt";
    const string BuildingMaterials = "580-gamedata.base";
    const float BuildSpeedMult = 100f;

    public static bool IsOn(string folder) => File.Exists(Path.Combine(folder, FlagFile));

    public static void Apply(ModDataContext context)
    {
        if (!IsOn(context.Folder))
        {
            context.Log($"OS_TEST_MODE off (no {FlagFile})");
            return;
        }

        context.Log($"OS_TEST_MODE on ({FlagFile} found)");
        int edited = 0, missing = 0;
        for (int i = 200; i <= 207; i++)
        {
            string id = $"{i}-KenshiShop.mod";
            if (context.Data.Find(id) is not { } source)
            {
                missing++;
                context.LogError($"OS_TEST_EDIT_MISSING research={id}");
                continue;
            }

            var edit = context.Edit(id);
            edit.Ints["level"] = 1;
            edit.Ints["time"] = 1;
            edit.Ints["money"] = 0;
            int costs = RemoveAll(edit, source, "cost");
            int reqs = RemoveAll(edit, source, "requirements");
            edited++;
            context.Log($"OS_TEST_EDIT research={id} name={source.Name} level 1 time 1 money 0 cost_removed={costs} requirements_removed={reqs}");
        }

        for (int i = 100; i <= 107; i++)
        {
            string id = $"{i}-KenshiShop.mod";
            if (context.Data.Find(id) is not { } source)
            {
                missing++;
                context.LogError($"OS_TEST_EDIT_MISSING building={id}");
                continue;
            }

            var edit = context.Edit(id);
            int removed = 0;
            foreach (var r in source.GetReferences("construction"))
            {
                if (r.TargetStringId == BuildingMaterials) continue;
                List(edit, "construction").Add(FcsReference.Removed(r.TargetStringId));
                removed++;
            }

            // A building with a construction list costs that list; one without costs "build materials" of building materials.
            if (source.GetReferences("construction").Count > 0)
                List(edit, "construction").Add(new FcsReference(BuildingMaterials, 1, 0, 0));
            edit.Ints["build materials"] = 1;
            edit.Floats["build speed mult"] = BuildSpeedMult;
            edited++;
            context.Log($"OS_TEST_EDIT building={id} name={source.Name} materials 1x{BuildingMaterials} other_removed={removed}"
                + $" build_speed_mult {BuildSpeedMult}");
        }

        context.Log($"OS_TEST_MODE_DONE edited={edited} missing={missing}");
    }

    static List<FcsReference> List(FcsRecord edit, string list)
    {
        if (!edit.References.TryGetValue(list, out var refs)) edit.References[list] = refs = [];
        return refs;
    }

    static int RemoveAll(FcsRecord edit, Meitou.Data.GameRecord source, string list)
    {
        var refs = source.GetReferences(list);
        foreach (var r in refs) List(edit, list).Add(FcsReference.Removed(r.TargetStringId));
        return refs.Count;
    }
}
