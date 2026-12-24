using Meitou.Data.Fcs;
using Meitou.Modding;

namespace OutpostServices.Core;

/// <summary>
/// test62 (author 23.12): the police chief (7310) looks like the author's hero "Горн" and bears his name, as KenshiShop's GornLook.lua did. The look is
/// the .mod's record 11920 (CHARACTER_APPEARANCE), shipped as a body file (tools/export_body.py): a CHARACTER whose <c>body</c> names a file is made
/// with that face, hair, beard and build (Meitou's CharacterGenerator); the race stays the squad template's (7102). Data only: a chief made
/// after this has it, one in a save keeps his. Logged: OS_CHIEF_LOOK.
/// </summary>
public static class ChiefLook
{
    const string Chief = "7310-KenshiShop.mod", ChiefName = "Начальник охраны Горн", File = "character/bodies/gorn.bod2";

    public static void Apply(ModDataContext context)
    {
        string path = Path.Combine(context.Folder, "character", "bodies", "gorn.bod2");
        if (context.Data.Find(Chief) is null || !System.IO.File.Exists(path))
        {
            context.Log($"OS_CHIEF_LOOK {Chief} or {path} missing: the chief keeps a random look");
            return;
        }

        var missing = new[] { "5346-chareditor.mod", "59435-Ark Haircuts.mod", "1535303-Mediocre Hairstyles.mod" }.Where(id => context.Data.Find(id) is null);
        var edit = context.Edit(Chief);
        edit.Filenames["body"] = $"./mods/{context.Name}/{File}";
        edit.Name = ChiefName;
        edit.Flags |= 2;   // renames the record (ModDataContext.Edit)
        context.Log($"OS_CHIEF_LOOK {Chief} name=\"{ChiefName}\" body={edit.Filenames["body"]} missing=[{string.Join(", ", missing)}]");
    }
}
