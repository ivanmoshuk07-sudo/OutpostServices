using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using OutpostServices.Buildings;

namespace OutpostServices.Core;

/// <summary>Entry type (meitou.json "entry"): loads the building modules and registers the furniture system.</summary>
public sealed class OutpostServicesMod : IMod, IModDataPhase
{
    public const string Version = "0.1.01-test47";

    /// <summary>Data phase: the staff packages (StaffPackages) and the test mode (none without test_mode.txt).</summary>
    public void EditData(ModDataContext context)
    {
        StaffPackages.Apply(context);
        StaffDialogue.Apply(context);
        PetData.Apply(context);
        try { StaffGear.Apply(context); }
        catch (Exception e) { context.Log($"OS_GEAR failed, chief keeps his weapons: {e.GetType().Name}: {e.Message}"); }
        TestMode.Apply(context);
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
            return new FurnitureSystem(construction, build.Data, buildings, population is null ? null : new Staff(context.Id, population, context.Enqueue, () => context.Tick));
        }, SystemAnchor.End);
        OsLog.Info("INIT_DONE", $"modules={buildings.Count} enabled={buildings.Count(b => b.Enabled)}");
    }
}
