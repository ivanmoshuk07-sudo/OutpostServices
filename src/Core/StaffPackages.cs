using Meitou.Data.Fcs;
using Meitou.Modding;

namespace OutpostServices.Core;

/// <summary>
/// Data-phase changes to KenshiShop's staff packages (in memory; the .mod is unchanged). 10002 "KSB2 Indoor guards" had no real post: its
/// "KSB2 Indoor guard" (10012) is task 268 "Static guard indoors" at priority 1 (fluff), while a vanilla guard's post is task 38 "Static guard"
/// (1188-gamedata.base, priority 2). Author 18.12: make our guards vanilla guards without sleep and patrol: the vanilla town guard's goals
/// (55117 "Guard town shifts -base", 42899 "addon- get rid of intruders") round the 24-hour post; "Go home go to bed" (24-hour bar) and "Patrol
/// hometown" (their home town is a far NPC town) are left out. Logged as OS_PACKAGE_EDIT.
/// </summary>
public static class StaffPackages
{
    const string GuardPackage = "10002-KenshiShop.mod";
    const string OldPost = "10012-KenshiShop.mod";
    static readonly string[] Lists = ["Leader AI Goals", "Squad AI Goals", "Squad2 AI Goals"];

    /// <summary>Goal, start hour, end hour, chance: as the vanilla packages list them.</summary>
    static readonly (string Goal, int A, int B, int C)[] Added =
    [
        ("1188-gamedata.base", 0, 24, 0),        // Static guard- building (task 38, priority 2), 24 hours
        ("2826-gamedata.base", 0, 100, 0),       // Attack enemies- but don't leave town
        ("959-gamedata.base", 0, 0, 0),          // Law enforcer
        ("12608-gamedata.base", 0, 24, 10),      // Investigate alarms
        ("42897-rebirth.mod", 0, 24, 0),         // pickup intruder
        ("42898-rebirth.mod", 0, 24, 0),         // take intruder outside
        ("1531898-rebirth.mod", 0, 24, 0),       // Shoo strangers out of my building if its private
    ];

    public static void Apply(ModDataContext context)
    {
        if (context.Data.Find(GuardPackage) is not { } source)
        {
            context.LogError($"OS_PACKAGE_EDIT_MISSING package={GuardPackage}");
            return;
        }

        var missing = Added.Where(a => context.Data.Find(a.Goal) is null).Select(a => a.Goal).ToArray();
        var edit = context.Edit(GuardPackage);
        foreach (string list in Lists)
        {
            var refs = Refs(edit, list);
            if (source.GetReferences(list).Any(r => r.TargetStringId == OldPost)) refs.Add(FcsReference.Removed(OldPost));
            foreach (var (goal, a, b, c) in Added)
                if (context.Data.Find(goal) is not null) refs.Add(new FcsReference(goal, a, b, c));
        }

        context.Log($"OS_PACKAGE_EDIT package={GuardPackage} removed={OldPost} (KSB2 Indoor guard, task 268 priority 1)"
            + $" added={Added.Length - missing.Length} (Static guard- building 1188, attack/law/alarms, get rid of intruders)"
            + (missing.Length > 0 ? $" missing={string.Join(',', missing)}" : ""));
    }

    static List<FcsReference> Refs(FcsRecord edit, string list)
    {
        if (!edit.References.TryGetValue(list, out var refs)) edit.References[list] = refs = [];
        return refs;
    }
}
