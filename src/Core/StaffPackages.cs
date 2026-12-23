using Meitou.Data.Fcs;
using Meitou.Modding;

namespace OutpostServices.Core;

/// <summary>
/// The staff's AI packages, added as new records in the data phase, goals in the author's order and priorities (18.12, test13). A task's
/// priority is the task record's "classification" (Meitou AiData.From), not the package's, so a goal whose priority differs from its
/// merged record is pointed at a copy (new AI task record, same enum/targeting/ending, the author's classification); vanilla and KenshiShop
/// records stay as they are. Logged as OS_TASK_COPY and OS_PACKAGE_ADD.
/// </summary>
public static class StaffPackages
{
    public const string GuardPackage = "1-OutpostServices.mod";
    public const string TraderPackage = "2-OutpostServices.mod";
    public const string ChiefPackage = "3-OutpostServices.mod";
    public const string PatrolPackage = "4-OutpostServices.mod";
    public const string NightPatrolPackage = "5-OutpostServices.mod";
    public const string UndertakerPackage = "6-OutpostServices.mod";
    public const string DayTraderPackage = "7-OutpostServices.mod";
    public const string DoorGuardPackage = "8-OutpostServices.mod";
    public const string DogPackage = "9-OutpostServices.mod";
    static readonly string[] Lists = ["Leader AI Goals", "Squad AI Goals", "Squad2 AI Goals"];
    static int _nextTask = 100;

    /// <summary>Goal, start hour, end hour, chance (as the vanilla packages list them), priority; in list order.</summary>
    // test56 (author 23.12, option 2): no 2826 "Attack enemies- but don't leave town" (144) for the bar, shop and waystation guards. Without a
    // home town (Blackboard.Town -1 since test21) 144 has no circle and takes anyone seen or heard (AggroSystem.InTerritory: "without a home
    // circle anyone"): the Armour guard ran at fogmen 4.3-4.8 km off (log 23.12 13:05). They defend allies (957) and put out intruders.
    // The police lists keep it.
    static readonly (string Goal, int A, int B, int C, int P)[] Guard =
    [
        ("957-gamedata.base", 0, 100, 0, 3),     // Protect allies
        ("1360-gamedata.base", 0, 100, 0, 2),    // Medic
        ("7603-KenshiShop.mod", 0, 24, 0, 2),    // KS Robotics repair
        ("959-gamedata.base", 0, 0, 0, 2),       // Law enforcer
        // test58: vanilla's own priority 3 (rebirth.mod), not 2: at weight 0.1 (val 10) it lost to the post (weight 1) in the same tier every time.
        ("12608-gamedata.base", 0, 24, 10, 3),   // Investigate alarms
        ("42897-rebirth.mod", 0, 24, 0, 2),      // pickup intruder
        ("42898-rebirth.mod", 0, 24, 0, 2),      // take intruder outside
        ("1531898-rebirth.mod", 0, 24, 0, 2),    // Shoo strangers
        ("1188-gamedata.base", 0, 24, 0, 2),     // Static guard- building, 24 hours (back in test15; the post changes every 30 minutes, Staff.Rotate)
    ];

    static readonly (string Goal, int A, int B, int C, int P)[] Trader =
    [
        ("1360-gamedata.base", 0, 100, 0, 3),    // Medic
        ("7603-KenshiShop.mod", 0, 24, 0, 3),    // KS Robotics repair
        ("42897-rebirth.mod", 0, 24, 0, 2),      // pickup intruder
        ("42898-rebirth.mod", 0, 24, 0, 2),      // take intruder outside
        ("1531898-rebirth.mod", 0, 24, 0, 2),    // Shoo strangers
        ("1170-gamedata.base", 0, 24, 0, 2),     // Shopkeeper
    ];

    /// <summary>The police chief (test22, author 19.12): the bar guard's order, Protect allies as its stay-in-town kind (KenshiShop 10003).</summary>
    static readonly (string Goal, int A, int B, int C, int P)[] Chief =
    [
        ("2826-gamedata.base", 0, 100, 0, 3),    // Attack enemies- but don't leave town
        ("1535072-rebirth.mod", 0, 24, 0, 3),    // protect allies - dont leave town
        ("1360-gamedata.base", 0, 100, 0, 2),    // Medic
        ("7603-KenshiShop.mod", 0, 24, 0, 2),    // KS Robotics repair
        ("959-gamedata.base", 0, 0, 0, 2),       // Law enforcer
        ("12608-gamedata.base", 0, 24, 10, 2),   // Investigate alarms
        ("1188-gamedata.base", 0, 24, 0, 2),     // Static guard- building, 24 hours (the post changes at 6 and 23, Staff.Rotate)
    ];

    /// <summary>
    /// The police patrol (test24, author 19.12): the chief's first six, then on duty 6-23 the town patrol (the leader; KenshiShop 12100 had KSB2
    /// Patrol town, priority 1, now the vanilla one, 2) and off duty 23-6 staying home in the tower (vanilla 1136, as the vanilla police station
    /// patrol 2724 lists it).
    /// </summary>
    static readonly (string Goal, int A, int B, int C, int P)[] PatrolLeader =
    [
        ("2826-gamedata.base", 0, 100, 0, 3),    // Attack enemies- but don't leave town
        ("1535072-rebirth.mod", 0, 24, 0, 3),    // protect allies - dont leave town
        ("1360-gamedata.base", 0, 100, 0, 2),    // Medic
        ("7603-KenshiShop.mod", 0, 24, 0, 2),    // KS Robotics repair
        ("959-gamedata.base", 0, 0, 0, 2),       // Law enforcer
        ("12608-gamedata.base", 0, 24, 10, 2),   // Investigate alarms
        ("965-gamedata.base", 6, 23, 0, 2),      // Patrol hometown, on duty
        ("1136-gamedata.base", 23, 6, 10, 2),    // Stay home, sit around, use stuff INDOORS, off duty
    ];

    /// <summary>The patrol's other members: the leader's list with Follow leader (vanilla 1166) on duty in place of the town patrol.</summary>
    static readonly (string Goal, int A, int B, int C, int P)[] PatrolMember =
    [
        ("2826-gamedata.base", 0, 100, 0, 3),
        ("1535072-rebirth.mod", 0, 24, 0, 3),
        ("1360-gamedata.base", 0, 100, 0, 2),
        ("7603-KenshiShop.mod", 0, 24, 0, 2),
        ("959-gamedata.base", 0, 0, 0, 2),
        ("12608-gamedata.base", 0, 24, 10, 2),
        ("1166-gamedata.base", 6, 23, 0, 2),     // Follow leader, on duty
        ("1136-gamedata.base", 23, 6, 10, 2),    // Stay home, sit around, use stuff INDOORS, off duty
    ];

    /// <summary>The hired night patrol (test26, author 19.12: the police patrol mirrored): town patrol 23-6, staying home in the tower 6-23.</summary>
    static readonly (string Goal, int A, int B, int C, int P)[] NightLeader =
    [
        ("2826-gamedata.base", 0, 100, 0, 3),
        ("1535072-rebirth.mod", 0, 24, 0, 3),
        ("1360-gamedata.base", 0, 100, 0, 2),
        ("7603-KenshiShop.mod", 0, 24, 0, 2),
        ("959-gamedata.base", 0, 0, 0, 2),
        ("12608-gamedata.base", 0, 24, 10, 2),
        ("965-gamedata.base", 23, 6, 0, 2),      // Patrol hometown, on duty at night
        ("1136-gamedata.base", 6, 23, 10, 2),    // Stay home, sit around, use stuff INDOORS, by day
    ];

    static readonly (string Goal, int A, int B, int C, int P)[] NightMember =
    [
        ("2826-gamedata.base", 0, 100, 0, 3),
        ("1535072-rebirth.mod", 0, 24, 0, 3),
        ("1360-gamedata.base", 0, 100, 0, 2),
        ("7603-KenshiShop.mod", 0, 24, 0, 2),
        ("959-gamedata.base", 0, 0, 0, 2),
        ("12608-gamedata.base", 0, 24, 10, 2),
        ("1166-gamedata.base", 23, 6, 0, 2),     // Follow leader, at night
        ("1136-gamedata.base", 6, 23, 10, 2),
    ];

    /// <summary>
    /// The undertaker (test42, author 19.12; KenshiShop 12001 "KS Undertaker service and patrol"): treatment first (Medic and KS Robotics repair at
    /// their own priority 3, above his corpse job, which Meitou picks between priority 3 and 2), then the town patrol all day, as before.
    /// </summary>
    static readonly (string Goal, int A, int B, int C, int P)[] Undertaker =
    [
        ("1535072-rebirth.mod", 0, 24, 0, 3),    // protect allies - dont leave town
        ("1360-gamedata.base", 0, 100, 0, 3),    // Medic
        ("7603-KenshiShop.mod", 0, 24, 0, 3),    // KS Robotics repair
        ("965-gamedata.base", 0, 24, 0, 2),      // Patrol hometown, all day
    ];

    /// <summary>
    /// The shops' traders (engineering, armour, weapons; test43, author 19.12: they sleep at night): the bar trader's list with the shop open
    /// 6-23, as KenshiShop's 10001 "KSB2 Trader 06-23", and 23-6 the vanilla "Go home go to bed - secure" (rebirth 46053, the task 239 of
    /// KenshiShop's 10016 "KSB2 Go home and rest"), in the shop's beds.
    /// </summary>
    static readonly (string Goal, int A, int B, int C, int P)[] DayTrader =
    [
        ("1360-gamedata.base", 0, 100, 0, 3),    // Medic
        ("7603-KenshiShop.mod", 0, 24, 0, 3),    // KS Robotics repair
        ("42897-rebirth.mod", 0, 24, 0, 2),      // pickup intruder
        ("42898-rebirth.mod", 0, 24, 0, 2),      // take intruder outside
        ("1531898-rebirth.mod", 0, 24, 0, 2),    // Shoo strangers
        ("1170-gamedata.base", 6, 23, 0, 2),     // Shopkeeper, 6-23
        ("3105-gamedata.base", 23, 6, 0, 2),     // test47: Go home go to bed (153), 23-6: no lock-up first (the floor-0 guard locks)
    ];

    /// <summary>
    /// test47 (author 20.12: the doors go to the floor-0 guard of the shops that close, so the trader sleeps in peace): the guard's list with the
    /// vanilla "Shop" package's door tasks (2824): open the shop's doors 6-23 (3104, task 86) and lock them 23-6 (3103, task 155), before his post.
    /// </summary>
    static readonly (string Goal, int A, int B, int C, int P)[] DoorGuard =
    [
        .. Guard[..^1],
        ("3104-gamedata.base", 6, 23, 0, 2),     // Shop open up doors, 6-23
        ("3103-gamedata.base", 23, 6, 0, 2),     // Shop Lock all the doors, 23-6
        Guard[^1],                               // Static guard- building, 0-24
    ];

    /// <summary>
    /// test50 (log 20.12 14:12: Bim patrolled at 23 and stood idle from 0 to 6): KenshiShop's 11703 lists its patrol 11814 twice, 0-6 and 23-24;
    /// Meitou keeps one goal per task type and target (AiData.Add, the original's duplicate check), so only 23-24 was left. The same four goals
    /// as 11703, the patrol once over midnight (23-6; AiGoal.InWindow takes a window past midnight, as vanilla 3103's 20-8). 11703 stays in the
    /// .mod for saves that name it.
    /// </summary>
    static readonly (string Goal, int A, int B, int C, int P)[] Dog =
    [
        ("2825-gamedata.base", 0, 24, 0, 3),     // Protect squad
        ("1535072-rebirth.mod", 0, 24, 0, 3),    // protect allies - dont leave town
        ("11704-KenshiShop.mod", 6, 23, 0, 2),   // KS Bim follows chief (the contract's mission target), 6-23
        ("11814-KenshiShop.mod", 23, 6, 0, 2),   // KS Bim patrol town, 23-6
    ];

    static readonly Dictionary<(string, int), string> Copies = [];

    public static void Apply(ModDataContext context)
    {
        // test58: the copies keep the ids of test13-57, whatever package asks for one first.
        foreach (string goal in new[] { "1360-gamedata.base", "7603-KenshiShop.mod", "959-gamedata.base", "12608-gamedata.base", "42898-rebirth.mod" })
            Task(context, goal, 2);
        Add(context, GuardPackage, "OS Guard 24h", Guard);
        Add(context, TraderPackage, "OS Trader 24h", Trader);
        Add(context, ChiefPackage, "OS Police chief", Chief);
        Add(context, PatrolPackage, "OS Police patrol", PatrolLeader, PatrolMember);
        Add(context, NightPatrolPackage, "OS Hired night patrol", NightLeader, NightMember);
        Add(context, UndertakerPackage, "OS Undertaker", Undertaker);
        Add(context, DayTraderPackage, "OS Trader 06-23", DayTrader);
        Add(context, DoorGuardPackage, "OS Guard 24h + shop doors", DoorGuard);
        var dog = Add(context, DogPackage, "OS Bim chief and town", Dog);
        // 11703's own package values (unloaded func 5 and the rest), so the contract behaves as it did.
        if (context.Data.Find("11703-KenshiShop.mod") is { } bim)
            foreach (string key in new[] { "signal func", "unloaded func", "clears existing jobs" })
                dog.Ints[key] = bim.GetInt(key);
    }

    /// <summary>The task to list for a goal at a priority: the goal itself if its merged priority matches, else one copy per goal and priority.</summary>
    static string? Task(ModDataContext context, string goal, int priority)
    {
        var source = context.Data.Find(goal);
        if (source is null) return null;
        if (source.GetInt("classification") == priority) return goal;
        if (Copies.TryGetValue((goal, priority), out string? id)) return id;
        id = $"{_nextTask++}-OutpostServices.mod";
        var copy = context.Add(id, FcsRecordType.AiTask, $"OS {source.Name} (p{priority})");
        copy.Ints["enum"] = source.GetInt("enum");
        copy.Ints["classification"] = priority;
        copy.Ints["targeting"] = source.GetInt("targeting");
        copy.Ints["ending"] = source.GetInt("ending");
        Copies[(goal, priority)] = id;
        context.Log($"OS_TASK_COPY id={id} of={goal} \"{source.Name}\" enum={source.GetInt("enum")} priority {source.GetInt("classification")}->{priority}");
        return id;
    }

    /// <summary>One goal list's references in order, logged as OS_PACKAGE_ADD (the package, the list and the order).</summary>
    static List<FcsReference> Refs(ModDataContext context, string id, string list, (string Goal, int A, int B, int C, int P)[] goals)
    {
        var refs = new List<FcsReference>();
        var order = new List<string>();
        foreach (var (goal, a, b, c, p) in goals)
        {
            if (Task(context, goal, p) is not { } task) { order.Add($"MISSING {goal}"); continue; }
            refs.Add(new FcsReference(task, a, b, c));
            order.Add($"{context.Data.Find(goal)!.Name}({p}){(a == 0 && b >= 24 ? "" : $" {a}-{b}")}{(task == goal ? "" : "=" + task)}");
        }

        context.Log($"OS_PACKAGE_ADD id={id} list={list} goals={refs.Count} order: {string.Join(" > ", order)}");
        return refs;
    }

    static FcsRecord Add(ModDataContext context, string id, string name, (string Goal, int A, int B, int C, int P)[] goals,
        (string Goal, int A, int B, int C, int P)[]? members = null)
    {
        var record = context.Add(id, FcsRecordType.AiPackage, name);
        if (members is not null)
        {
            // A leader list and a members' list (Squad, Squad2).
            record.References[Lists[0]] = Refs(context, id, "leader", goals);
            var squad = Refs(context, id, "members", members);
            record.References[Lists[1]] = squad;
            record.References[Lists[2]] = [.. squad];
            return record;
        }

        var refs = new List<FcsReference>();
        var order = new List<string>();
        var missing = new List<string>();
        foreach (var (goal, a, b, c, p) in goals)
        {
            string? task = Task(context, goal, p);
            if (task is null) { missing.Add(goal); continue; }
            refs.Add(new FcsReference(task, a, b, c));
            order.Add($"{context.Data.Find(goal)!.Name}({p}){(task == goal ? "" : "=" + task)}");
        }

        foreach (string list in Lists) record.References[list] = [.. refs];
        context.Log($"OS_PACKAGE_ADD id={id} name=\"{name}\" goals={refs.Count} order: {string.Join(" > ", order)}"
            + (missing.Count > 0 ? $" missing={string.Join(',', missing)}" : ""));
        return record;
    }
}
