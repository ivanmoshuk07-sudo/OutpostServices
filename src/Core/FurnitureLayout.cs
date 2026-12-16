using System.Numerics;
using System.Text.Json;

namespace OutpostServices.Core;

/// <summary>One piece of furniture of a building's layout (exported from KenshiShop by tools/export_furniture.lua).</summary>
public sealed record FurniturePiece(
    int Index, string Id, Vector3 Position, Quaternion Rotation, bool Outside, int SourceFloor, int Floor, bool Roof);

/// <summary>
/// A building's furniture layout: positions relative to the building's origin in the building's own frame, rotations as (w, x, y, z)
/// in the file, floors already resolved by KenshiShop's FloorPlan/FloorAssignment rules.
/// </summary>
public sealed class FurnitureLayout
{
    public required string Building { get; init; }
    public required IReadOnlyList<FurniturePiece> Pieces { get; init; }

    public static FurnitureLayout Load(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        var pieces = new List<FurniturePiece>();
        foreach (var o in root.GetProperty("objects").EnumerateArray())
        {
            var p = o.GetProperty("p");
            var q = o.GetProperty("q");
            pieces.Add(new FurniturePiece(
                o.GetProperty("index").GetInt32(),
                o.GetProperty("id").GetString()!,
                new Vector3(p[0].GetSingle(), p[1].GetSingle(), p[2].GetSingle()),
                // File order is w, x, y, z (as KenshiShop); System.Numerics takes x, y, z, w.
                new Quaternion(q[1].GetSingle(), q[2].GetSingle(), q[3].GetSingle(), q[0].GetSingle()),
                o.GetProperty("outside").GetBoolean(),
                o.GetProperty("sourceFloor").GetInt32(),
                o.GetProperty("floor").GetInt32(),
                o.GetProperty("roof").GetBoolean()));
        }

        return new FurnitureLayout { Building = root.GetProperty("building").GetString()!, Pieces = pieces };
    }

    /// <summary>
    /// KenshiShop Transform.world: absolute position = origin + R(local), absolute rotation = R * piece rotation (R normalised).
    /// Scale is 1 for player buildings (KenshiShop asserted a positive scale and used it; Meitou's BuildSite has none).
    /// </summary>
    public static (Vector3 Position, Quaternion Rotation) ToWorld(Vector3 origin, Quaternion buildingRotation, FurniturePiece piece)
    {
        var r = Quaternion.Normalize(buildingRotation);
        return (origin + Vector3.Transform(piece.Position, r), r * piece.Rotation);
    }
}
