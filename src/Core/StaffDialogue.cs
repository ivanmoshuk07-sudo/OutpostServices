using Meitou.Data.Fcs;
using Meitou.Modding;
using Meitou.Simulation;

namespace OutpostServices.Core;

/// <summary>
/// The police chief's hire (test26, author 19.12; KenshiShop Services: up to two squads, the first a night patrol, the second, as the author chose,
/// a day patrol like the police one; 20 000 cat each). KenshiShop.mod has the chief's dialogue tree but no actions in its lines (Lua drove it);
/// Meitou's mod codes do it here (docs/modding.md "Dialogue codes"): DIALOG_ACTION records added in the data phase name the mod's condition and
/// effect codes, and the vanilla PLAYERMONEY condition and TAKE_MONEY effect check and take the money.
/// <list type="bullet">
/// <item>"Мне нужен дополнительный отряд." (11105) is offered while a squad is left to hire (code 1801).</item>
/// <item>The chief answers with the offer of the next squad (two new lines, code 1802 = its number) in place of 11400; both lead to 11401/11402.</item>
/// <item>"Да, нанять за 20 000 кат." (11401) is offered with more than 19 999 cat (PLAYERMONEY), takes 20 000 (TAKE_MONEY) and hires (code 1803).</item>
/// </list>
/// Logged: OS_DIALOGUE_EDIT (data), OS_HIRE_* (the game).
/// </summary>
public static class StaffDialogue
{
    public const int HireAvailable = 1801;
    public const int HireNext = 1802;
    public const int HireEffect = 1803;
    public const int LeaveEffect = 1804;
    public const int PetAvailable = 1805;
    public const int PetEffect = 1806;
    const int PetPrice = 100;
    const int PlayerMoney = 2;
    const int TakeMoney = 8;
    const int Price = 20000;

    const string KS = "-KenshiShop.mod";
    const string OS = "-OutpostServices.mod";

    public static void Apply(ModDataContext context)
    {
        if (context.Data.Find("11105" + KS) is null || context.Data.Find("11401" + KS) is null)
        {
            context.Log("OS_DIALOGUE_EDIT skipped: the chief's lines 11105/11401 are missing");
            return;
        }

        var available = Action(context, "10" + OS, "OS hire: a squad is left", HireAvailable, 0);
        var next = Action(context, "11" + OS, "OS hire: next squad number", HireNext, 0);
        var money = Action(context, "12" + OS, "OS hire: player money", PlayerMoney, 2);
        var take = Effect(context, "13" + OS, "OS hire: take money", TakeMoney);
        var hire = Effect(context, "14" + OS, "OS hire: hire the squad", HireEffect);

        var night = Line(context, "20" + OS, "OS hire offer 1: night patrol",
            "Могу нанять ночной патруль: трое обходят город с 23 до 6, днём отдыхают в башне. Цена — 20 000 кат.", next, 1);
        var day = Line(context, "21" + OS, "OS hire offer 2: day patrol",
            "Могу нанять ещё дневной патруль: трое обходят город с 6 до 23, ночью отдыхают в башне. Цена — 20 000 кат.", next, 2);

        var ask = context.Edit("11105" + KS);
        ask.References["conditions"] = [.. ask.References.GetValueOrDefault("conditions") ?? [], new FcsReference(available, 1, 0, 0)];
        ask.References["lines"] = [new FcsReference(night, 0, 0, 0), new FcsReference(day, 0, 0, 0)];

        var yes = context.Edit("11401" + KS);
        yes.References["conditions"] = [.. yes.References.GetValueOrDefault("conditions") ?? [], new FcsReference(money, Price - 1, 0, 0)];
        yes.References["effects"] = [new FcsReference(take, Price, 0, 0), new FcsReference(hire, 0, 0, 0)];

        // test32: "Да, уходим из города." (11301) leaves the town (code 1804, Staff.Leave).
        if (context.Data.Find("11301" + KS) is not null)
        {
            var leave = Effect(context, "15" + OS, "OS leave the town", LeaveEffect);
            var go = context.Edit("11301" + KS);
            go.References["effects"] = [new FcsReference(leave, 0, 0, 0)];
            context.Log($"OS_DIALOGUE_EDIT 11301: leaves the town ({LeaveEffect})");
        }
        else context.Log("OS_DIALOGUE_EDIT 11301 missing: no leave effect");

        // test39: the pets (KenshiShop Services Dialogue: the chief's Bim, 11705 -> 11706 -> 11707/11708; the bartender's Mars, 11807 -> 11808 ->
        // 11809/11810). The ask is offered while the building has no pet (1805); the yes needs > 99 cat, takes 100 and buys (1806).
        var petLeft = Action(context, "16" + OS, "OS pet: the building has none", PetAvailable, 0);
        var buy = Effect(context, "17" + OS, "OS pet: buy", PetEffect);
        foreach (var (askId, yesId, name) in new[] { ("11705", "11707", "Bim"), ("11807", "11809", "Mars") })
        {
            if (context.Data.Find(askId + KS) is null || context.Data.Find(yesId + KS) is null)
            {
                context.Log($"OS_DIALOGUE_EDIT {name}: lines {askId}/{yesId} missing");
                continue;
            }

            var petAsk = context.Edit(askId + KS);
            petAsk.References["conditions"] = [.. petAsk.References.GetValueOrDefault("conditions") ?? [], new FcsReference(petLeft, 1, 0, 0)];
            var petYes = context.Edit(yesId + KS);
            petYes.References["conditions"] = [.. petYes.References.GetValueOrDefault("conditions") ?? [], new FcsReference(money, PetPrice - 1, 0, 0)];
            petYes.References["effects"] = [new FcsReference(take, PetPrice, 0, 0), new FcsReference(buy, 0, 0, 0)];
            context.Log($"OS_DIALOGUE_EDIT {name}: {askId} offered while the building has no pet ({PetAvailable}); {yesId} needs > {PetPrice - 1} cat,"
                + $" takes {PetPrice}, buys ({PetEffect})");
        }

        context.Log($"OS_DIALOGUE_EDIT 11105: offered while a squad is left ({HireAvailable}), answers {night}/{day} by the next number ({HireNext});"
            + $" 11401: needs > {Price - 1} cat, takes {Price} (TAKE_MONEY), hires ({HireEffect})");
    }

    static string Action(ModDataContext context, string id, string name, int condition, int compareBy)
    {
        var r = context.Add(id, FcsRecordType.DialogAction, name);
        r.Ints["condition name"] = condition;
        r.Ints["compare by"] = compareBy;
        r.Ints["who"] = 0;
        return id;
    }

    static string Effect(ModDataContext context, string id, string name, int action)
    {
        var r = context.Add(id, FcsRecordType.DialogAction, name);
        r.Ints["action name"] = action;
        return id;
    }

    static string Line(ModDataContext context, string id, string name, string text, string condition, int value)
    {
        var r = context.Add(id, FcsRecordType.DialogueLine, name);
        r.Strings["text0"] = text;
        r.Ints["speaker"] = 0;
        r.References["conditions"] = [new FcsReference(condition, value, 0, 0)];
        r.References["lines"] = [new FcsReference("11401" + KS, 0, 0, 0), new FcsReference("11402" + KS, 0, 0, 0)];
        return id;
    }

    /// <summary>The codes' handlers: read the staff's hire state of the NPC side of the conversation; the effect hires.</summary>
    public static void Register(ModContext context)
    {
        context.AddDialogueCondition(HireAvailable, check =>
            State(check.World, check.Speaker, check.Subject) is { } s && check.Matches(s.Hired < s.Entry.Module.Hired.Count));
        context.AddDialogueCondition(HireNext, check =>
            State(check.World, check.Speaker, check.Subject) is { } s && check.Compare(s.Next));
        context.AddDialogueEffect(HireEffect, act =>
        {
            OsLog.Info("HIRE_PAID", $"speaker={act.Speaker} target={act.Target} price={Price}");
            Staff.Current?.Hire(act.World, act.Speaker);
        });
        context.AddDialogueCondition(PetAvailable, check =>
        {
            var staff = Staff.Current;
            bool left = staff is not null && (staff.PetOffer(check.World, check.Speaker) is not null
                || !check.Subject.IsNone && staff.PetOffer(check.World, check.Subject) is not null);
            return check.Matches(left);
        });
        context.AddDialogueEffect(PetEffect, act =>
        {
            OsLog.Info("PET_PAID", $"speaker={act.Speaker} target={act.Target} price={PetPrice}");
            var staff = Staff.Current;
            if (staff is null) return;
            staff.BuyPet(act.World, staff.PetOffer(act.World, act.Speaker) is not null ? act.Speaker : act.Target);
        });
        context.AddDialogueEffect(LeaveEffect, act =>
        {
            OsLog.Info("LEAVE_CONFIRMED", $"speaker={act.Speaker} target={act.Target}");
            var staff = Staff.Current;
            if (staff is null) return;
            staff.Leave(act.World, staff.IsStaff(act.World, act.Speaker) ? act.Speaker : act.Target);
        });
    }

    static (Meitou.Simulation.Construction.BuildSite Site, BuildingEntry Entry, int Hired, int Next, int Faction)? State(World world, CharacterId a,
        CharacterId b) => Staff.Current?.HireState(world, a) ?? (b.IsNone ? null : Staff.Current?.HireState(world, b));
}
