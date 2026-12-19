using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace OutpostServices.Core;

/// <summary>
/// The staff does not die or lose limbs (test28, author 19.12: "получали урон и нокались", as KenshiShop's pets, whose native patch cleared the
/// death and knocked them out, and its NoSever races, which kept their limbs). Without patching Meitou (author: no engine patch): on a staff
/// member's death (ICharacterDeathObserver) or lost limb (ILimbObserver) the body's parts are noted (flesh, stun, bandage, splint); within a tick
/// the mod sends Meitou's DebugResuscitate (a death: health, blood and hunger back, platoon kept) or DebugHeal with limbs (a lost limb: the limb
/// back, health back), then puts the noted parts back, except that a part past death (flesh at or below minus its maximum) or the lost limb comes
/// back at -50 % of its maximum, so the character lies knocked out and heals as usual. test29/30: a part does not go below -50 % (flesh - stun) at all (HealthChanged). Blood and hunger stay restored. The cut limb's item
/// stays on the ground (author). Logged: OS_STAFF_REVIVE, OS_STAFF_LIMB, OS_STAFF_RESTORE.
/// </summary>
public sealed class StaffRevive(Action<SimCommand> enqueue, Func<long> tick)
{
    /// <summary>
    /// test29 (author 19.12): a staff member's part does not go below this share of its maximum, counted as the engine counts death
    /// (flesh - stun, MedicalState.Hits: dead below minus the maximum), test30 (author 19.12): -50 %; a part past it after a death comes back here.
    /// </summary>
    const float Floor = -0.5f;
    const int WaitTicks = 2;
    const int GiveUpTicks = 120;

    sealed record PartState(float Flesh, float Stun, float Bandage, float Rig, bool Fatal);

    sealed class Pending
    {
        public required CharacterId Id;
        public required string Who;
        public required bool Death;
        public required List<PartState> Parts;
        public int LostPart = -1;
        public long SentTick = -1;
    }

    readonly Dictionary<CharacterId, Pending> _pending = [];
    readonly HashSet<(CharacterId Id, int Part)> _low = [];

    /// <summary>
    /// test29: a staff member's part went below the floor (the health change observer; the engine tells only changes): lifted at the next step.
    /// </summary>
    public void Low(CharacterId id, int part) => _low.Add((id, part));

    /// <summary>The part's value as the engine counts death against its maximum.</summary>
    public static bool BelowFloor(HealthPart p) => p.Flesh - p.Stun < Floor * p.MaxHp;

    /// <summary>Lifts the noted parts to the floor (only parts the engine reported, only while alive). Not logged per part.</summary>
    void LiftLow(World world)
    {
        foreach (var (id, index) in _low)
        {
            if (_pending.ContainsKey(id) || !world.Characters.TryResolveNext(id, out int slot)
                || world.Characters.Cold(slot)?.Medical is not { Dead: false } medical || (uint)index >= (uint)medical.Parts.Count) continue;
            var p = medical.Parts[index];
            if (BelowFloor(p)) p.Flesh = Floor * p.MaxHp + p.Stun;
        }

        _low.Clear();
    }

    static List<PartState> Note(MedicalState medical, int lostPart)
    {
        var list = new List<PartState>(medical.Parts.Count);
        for (int i = 0; i < medical.Parts.Count; i++)
        {
            var p = medical.Parts[i];
            // test29: past the floor counted as the engine counts death (test28 counted flesh alone and revived into a death loop, log 10:32).
            list.Add(new PartState(p.Flesh, p.Stun, p.Bandage, p.Rig, p.Flesh - p.Stun < Floor * p.MaxHp || i == lostPart));
        }

        return list;
    }

    /// <summary>A staff member died (the death observer): note the body, revive next tick.</summary>
    public void Died(World world, in CharacterDeath death, string who)
    {
        if (death.Victim.IsNone || !world.Characters.TryResolveNext(death.Victim, out int slot) || world.Characters.Cold(slot)?.Medical is not { } medical)
            return;
        // A limb lost in the same tick (its observer may run first) stays marked: the revive gives it back at half below zero too.
        int lost = _pending.TryGetValue(death.Victim, out var earlier) ? earlier.LostPart : -1;
        var parts = Note(medical, lost);
        _pending[death.Victim] = new Pending { Id = death.Victim, Who = who, Death = true, Parts = parts, LostPart = lost };
        OsLog.Info("STAFF_REVIVE", $"{who} char={death.Victim} cause={death.Cause} fatal_parts="
            + string.Join(",", Enumerable.Range(0, parts.Count).Where(i => parts[i].Fatal).Select(i => medical.Parts[i].Template.StringId)));
    }

    /// <summary>A staff member lost a limb (the limb observer): note the body, give the limb back next tick.</summary>
    public void LimbLost(World world, in LimbChange change, string who)
    {
        if (!world.Characters.TryResolveNext(change.Character, out int slot) || world.Characters.Cold(slot)?.Medical is not { } medical) return;
        if (_pending.ContainsKey(change.Character)) return;   // a death in the same tick: the revive restores the limb too
        _pending[change.Character] = new Pending
        {
            Id = change.Character, Who = who, Death = false, Parts = Note(medical, change.Part), LostPart = change.Part,
        };
        OsLog.Info("STAFF_LIMB", $"{who} char={change.Character} part={change.PartName} {change.Before}->{change.After} cause={change.Cause}");
    }

    /// <summary>Each tick (serial): sends the command, then puts the noted parts back once it has acted.</summary>
    public void Step(World world)
    {
        if (_low.Count > 0) LiftLow(world);
        if (_pending.Count == 0) return;
        foreach (var p in _pending.Values.ToArray())
        {
            if (p.SentTick < 0)
            {
                // A death also gets its limbs back (DebugHeal with limbs after the resuscitation, the same tick order).
                if (p.Death) enqueue(new DebugResuscitate([p.Id]) { Tick = tick() });
                enqueue(new DebugHeal([p.Id], Limbs: true) { Tick = tick() });
                p.SentTick = world.Tick;
                continue;
            }

            if (world.Tick - p.SentTick < WaitTicks) continue;
            if (!world.Characters.TryResolveNext(p.Id, out int slot) || world.Characters.Cold(slot)?.Medical is not { } medical)
            {
                _pending.Remove(p.Id);
                OsLog.Error("STAFF_RESTORE", $"{p.Who} char={p.Id} reason=character-gone");
                continue;
            }

            if (medical.Dead)
            {
                if (world.Tick - p.SentTick > GiveUpTicks)
                {
                    _pending.Remove(p.Id);
                    OsLog.Error("STAFF_RESTORE", $"{p.Who} char={p.Id} reason=still-dead (Meitou refused the mod's resuscitation)");
                }

                continue;
            }

            var back = new List<string>();
            for (int i = 0; i < medical.Parts.Count && i < p.Parts.Count; i++)
            {
                var part = medical.Parts[i];
                var was = p.Parts[i];
                if (was.Fatal)
                {
                    part.Flesh = Floor * part.MaxHp;
                    part.Stun = 0;
                    back.Add(part.Template.StringId);
                }
                else
                {
                    part.Flesh = MathF.Min(was.Flesh, part.MaxHp);
                    part.Stun = was.Stun;
                }

                part.Bandage = was.Bandage;
                part.Rig = was.Rig;
            }

            if (p.Death) enqueue(new DebugKnockOut([p.Id], 10f) { Tick = tick() });
            _pending.Remove(p.Id);
            OsLog.Info("STAFF_RESTORE", $"{p.Who} char={p.Id} kind={(p.Death ? "revive" : "limb")} parts={p.Parts.Count} back_at_floor={string.Join(",", back)}"
                + $" ticks={world.Tick - p.SentTick}");
        }
    }
}
