namespace OutpostServices.Core;

/// <summary>A module with its loaded data and its state; a fault switches off this building only.</summary>
public sealed class BuildingEntry(IBuildingModule module)
{
    public IBuildingModule Module { get; } = module;
    public FurnitureLayout? Layout { get; set; }
    public IReadOnlyList<StaffNode> Nodes { get; set; } = [];
    public bool Enabled { get; private set; } = true;

    public void Fail(string stage, Exception e)
    {
        Enabled = false;
        OsLog.Error("MODULE_FAIL", $"building={Module.Name} record={Module.Record} stage={stage} error={e.GetType().Name}: {e.Message}");
    }
}

/// <summary>
/// The list of the mod's buildings. Each module is loaded on its own: a missing or broken furniture file switches off that building
/// (OS_MODULE_FAIL) and the rest load as usual.
/// </summary>
public static class ModuleLoader
{
    public static IReadOnlyList<BuildingEntry> Load(string modFolder, IEnumerable<IBuildingModule> modules)
    {
        var list = new List<BuildingEntry>();
        foreach (var module in modules)
        {
            var entry = new BuildingEntry(module);
            list.Add(entry);
            try
            {
                if (!module.HasFurniture)
                {
                    OsLog.Info("MODULE_READY", $"building={module.Name} record={module.Record} furniture=none");
                    continue;
                }

                entry.Nodes = StaffHome.LoadNodes(Path.Combine(modFolder, "buildings", module.Name, "posts.json"));
                string path = Path.Combine(modFolder, "buildings", module.Name, "furniture.json");
                entry.Layout = FurnitureLayout.Load(path);
                if (!string.Equals(entry.Layout.Building, module.Record, StringComparison.Ordinal))
                    throw new InvalidDataException($"furniture.json is for {entry.Layout.Building}, not {module.Record}");
                OsLog.Info("MODULE_READY", $"building={module.Name} record={module.Record} furniture={entry.Layout.Pieces.Count}"
                    + $" outside={entry.Layout.Pieces.Count(p => p.Outside)} roof={entry.Layout.Pieces.Count(p => p.Roof)}"
                    + $" split={module.SplitSeating} nodes={entry.Nodes.Count} staff={module.Staff.Count}");
            }
            catch (Exception e)
            {
                entry.Fail("load", e);
            }
        }

        return list;
    }
}
