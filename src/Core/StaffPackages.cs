using Meitou.Data.Fcs;
using Meitou.Modding;

namespace OutpostServices.Core;

/// <summary>
/// The staff's AI packages, added as new records in the data phase so their goal lists are in exactly this order (author 18.12: the order
/// matters; test11's edit of 10002 left KenshiShop's goals first and appended the rest). Built from the vanilla packages, in their order:
/// the guard from the town guard's leader list (55117 "Guard town shifts -base") with its post for 24 hours and no "Go home go to bed" /
/// "Patrol hometown" (24-hour bar; their home town is a far NPC town), then the intruder add-on (42899) and KenshiShop's robotics repair;
/// the bartender from the vanilla bar's "Shop-24hr" (3108: Medic) with the vanilla Shopkeeper (1170, priority 2, not KSB2's priority 1), then
/// the same add-on and robotics repair. KenshiShop's own packages (10000, 10002) stay as they are for old saves. Logged as OS_PACKAGE_ADD.
/// </summary>
public static class StaffPackages
{
    public const string GuardPackage = "1-OutpostServices.mod";
    public const string TraderPackage = "2-OutpostServices.mod";
    static readonly string[] Lists = ["Leader AI Goals", "Squad AI Goals", "Squad2 AI Goals"];

    /// <summary>Goal, start hour, end hour, chance: as the vanilla packages list them; in list order.</summary>
    static readonly (string Goal, int A, int B, int C)[] Guard =
    [
        ("957-gamedata.base", 0, 100, 0),        // Protect allies
        ("1188-gamedata.base", 0, 24, 0),        // Static guard- building (task 38, priority 2), 24 hours (vanilla 8-20)
        ("1360-gamedata.base", 0, 100, 0),       // Medic
        ("2826-gamedata.base", 0, 100, 0),       // Attack enemies- but don't leave town
        ("959-gamedata.base", 0, 0, 0),          // Law enforcer
        ("12608-gamedata.base", 0, 24, 10),      // Investigate alarms
        ("42897-rebirth.mod", 0, 24, 0),         // pickup intruder (42899 add-on)
        ("42898-rebirth.mod", 0, 24, 0),         // take intruder outside
        ("1531898-rebirth.mod", 0, 24, 0),       // Shoo strangers out of my building if its private
        ("7603-KenshiShop.mod", 0, 24, 0),       // KS Robotics repair (task 57)
    ];

    static readonly (string Goal, int A, int B, int C)[] Trader =
    [
        ("1360-gamedata.base", 0, 100, 0),       // Medic (3108's leader goal)
        ("1170-gamedata.base", 0, 24, 0),        // Shopkeeper (task 20, priority 2)
        ("42897-rebirth.mod", 0, 24, 0),         // pickup intruder (42899 add-on)
        ("42898-rebirth.mod", 0, 24, 0),         // take intruder outside
        ("1531898-rebirth.mod", 0, 24, 0),       // Shoo strangers out of my building if its private
        ("7603-KenshiShop.mod", 0, 24, 0),       // KS Robotics repair (task 57)
    ];

    public static void Apply(ModDataContext context)
    {
        Add(context, GuardPackage, "OS Guard 24h (vanilla town guard)", Guard);
        Add(context, TraderPackage, "OS Trader 24h (vanilla Shop-24hr)", Trader);
    }

    static void Add(ModDataContext context, string id, string name, (string Goal, int A, int B, int C)[] goals)
    {
        var record = context.Add(id, FcsRecordType.AiPackage, name);
        var missing = new List<string>();
        foreach (string list in Lists)
        {
            var refs = new List<FcsReference>();
            foreach (var (goal, a, b, c) in goals)
            {
                if (context.Data.Find(goal) is null)
                {
                    if (list == Lists[0]) missing.Add(goal);
                    continue;
                }

                refs.Add(new FcsReference(goal, a, b, c));
            }

            record.References[list] = refs;
        }

        string order = string.Join(" > ", goals.Where(g => !missing.Contains(g.Goal)).Select(g => context.Data.Find(g.Goal)!.Name));
        context.Log($"OS_PACKAGE_ADD id={id} name=\"{name}\" goals={goals.Length - missing.Count} order: {order}"
            + (missing.Count > 0 ? $" missing={string.Join(',', missing)}" : ""));
    }
}
