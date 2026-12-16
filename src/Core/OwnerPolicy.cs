namespace OutpostServices.Core;

public enum FurnitureOwner { Player, Npc }

/// <summary>
/// KenshiShop OwnerPolicy (alpha.37), same rules: a piece is a seat/bed ("shared") or NPC by its record's name; tables, counters,
/// storage, lights and decor win over seat words ("bedside table" is a table); unknown names stay NPC with a warning. Shared pieces
/// alternate player, NPC, player... in layout order, so an odd count gives the player one more (19/18 for 37), and the same pieces get
/// the same owner every time. Buildings without the split give every piece to the NPC faction.
/// </summary>
public static class OwnerPolicy
{
    static readonly string[] PlayerWords =
    [
        "bench", "chair", "stool", "bed", "sofa", "couch", "seat", "sleeping", "futon", "cot",
        "лавк", "скам", "стул", "табур", "кроват", "диван", "сидень", "кушет",
    ];

    static readonly string[] NpcWords =
    [
        "table", "counter", "shelf", "shelves", "storage", "cabinet", "cupboard",
        "container", "chest", "cook", "stove", "light", "lamp", "lantern", "decor",
        "стол", "прилав", "стойк", "шкаф", "полк", "стеллаж", "контейнер",
        "хранили", "кухон", "печ", "свет", "ламп", "освещ", "декор",
    ];

    public enum Kind { Shared, Npc, Unclassified }

    /// <summary>Classifies by name; C# lower-casing also folds Cyrillic, which the Lua original matched with extra capitalised words.</summary>
    public static Kind Classify(string? name)
    {
        if (string.IsNullOrEmpty(name)) return Kind.Unclassified;
        string lower = name.ToLowerInvariant();
        if (NpcWords.Any(w => lower.Contains(w, StringComparison.Ordinal))) return Kind.Npc;
        if (PlayerWords.Any(w => lower.Contains(w, StringComparison.Ordinal))) return Kind.Shared;
        return Kind.Unclassified;
    }

    public sealed record Plan(IReadOnlyList<FurnitureOwner> Owners, IReadOnlyList<Kind> Kinds, int Shared, int SharedPlayer, int Unclassified)
    {
        public int Player => Owners.Count(o => o == FurnitureOwner.Player);
        public int Npc => Owners.Count - Player;
    }

    public static Plan Make(IReadOnlyList<string?> names, bool split)
    {
        var owners = new FurnitureOwner[names.Count];
        var kinds = new Kind[names.Count];
        int shared = 0, sharedPlayer = 0, unclassified = 0;
        for (int i = 0; i < names.Count; i++)
        {
            kinds[i] = Classify(names[i]);
            if (kinds[i] == Kind.Unclassified) unclassified++;
            owners[i] = FurnitureOwner.Npc;
            if (!split || kinds[i] != Kind.Shared) continue;

            shared++;
            if (shared % 2 == 1)
            {
                owners[i] = FurnitureOwner.Player;
                sharedPlayer++;
            }
        }

        return new Plan(owners, kinds, shared, sharedPlayer, unclassified);
    }
}
