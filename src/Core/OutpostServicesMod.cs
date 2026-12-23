using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using OutpostServices.Buildings;

namespace OutpostServices.Core;

/// <summary>Entry type (meitou.json "entry"): loads the building modules and registers the furniture system.</summary>
public sealed class OutpostServicesMod : IMod, IModDataPhase
{
    public const string Version = "0.1.01-test55";

    /// <summary>Data phase: the staff packages (StaffPackages) and the test mode (none without test_mode.txt).</summary>
    public void EditData(ModDataContext context)
    {
        // test52 (audit 22.12): an exception out of EditData disables the whole mod (test40: the prices went up, no staff), so each part is
        // guarded and logged on its own (OS_DATA_FAIL); the parts after it still run.
        Guard(context, "packages", "staff keep their template packages", () => StaffPackages.Apply(context));
        Guard(context, "dialogue", "staff have no mod dialogue", () => StaffDialogue.Apply(context));
        Guard(context, "pets", "Mars may have no model", () => PetData.Apply(context));
        Guard(context, "gear", "chief keeps his weapons, traders their clothes", () => StaffGear.Apply(context));
        Guard(context, "test_mode", "research and buildings keep their normal cost", () => TestMode.Apply(context));
    }

    static void Guard(ModDataContext context, string part, string effect, Action apply)
    {
        try { apply(); }
        catch (Exception e) { context.LogError($"OS_DATA_FAIL part={part} effect=\"{effect}\" {e.GetType().Name}: {e.Message}"); }
    }

    public void Initialize(ModContext context)
    {
        OsLog.Bind(context);
        StaffDialogue.Register(context);
        OsLog.Info("INIT", $"version={Version} folder={context.Folder} test_mode={TestMode.IsOn(context.Folder)}");
        var buildings = ModuleLoader.Load(context.Folder, AllBuildings.Modules);
        context.AddSystem("furniture", build =>
        {
            var construction = build.Find<ConstructionSystem>();
            if (construction is null)
            {
                OsLog.Error("SYSTEM_FAIL", "ConstructionSystem not found in this world; furniture system left out");
                return null!;
            }

            var population = build.Find<Meitou.Simulation.Population.PopulationSystem>();
            if (population is null) OsLog.Error("SYSTEM_FAIL", "PopulationSystem not found; no staff this session");
            var staff = population is null ? null : new Staff(context.Id, population, context.Enqueue, () => context.Tick)
            {
                // test55: the 144 log asks the engine's own foe finder (a pure read); none, and the log says foe=-.
                Aggro = build.Find<Meitou.Simulation.Aggro.AggroSystem>(),
            };
            return new FurnitureSystem(construction, build.Data, buildings, staff);
        }, SystemAnchor.End);
        OsLog.Info("INIT_DONE", $"modules={buildings.Count} enabled={buildings.Count(b => b.Enabled)}");
    }
}
