using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Configs;

/// <summary>
/// Validates cross-domain config integrity at startup.
/// </summary>
public static class GameConfigValidator
{
    public static void ValidateOrThrow(GameDataSheet sheet)
    {
        var errors = Validate(sheet);
        if (errors.Count == 0) return;

        var message = string.Join(Environment.NewLine, errors.Select(e => $" - {e}"));
        throw new InvalidOperationException(
            $"Game config sheet '{sheet.Version}' is invalid:{Environment.NewLine}{message}");
    }

    public static IReadOnlyList<string> Validate(GameDataSheet sheet)
    {
        var errors = new List<string>();

        ValidateSpecies(sheet, errors);
        ValidateGambits(sheet.Gambits, sheet.Species, errors);
        ValidateShop(sheet.ShopItems, errors);
        ValidateFloorPresets(sheet.FloorPresets, sheet.Species, errors);

        return errors;
    }

    private static void ValidateSpecies(GameDataSheet gameData, List<string> errors)
    {
        if (gameData.Species.Count == 0)
            errors.Add("Species list is empty.");

        var duplicateSpeciesIds = gameData.Species
            .GroupBy(s => s.Id, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
        if (duplicateSpeciesIds.Count > 0)
            errors.Add($"Duplicate species ids: {string.Join(", ", duplicateSpeciesIds)}");

        var speciesById = gameData.Species
            .GroupBy(s => s.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        foreach (var starterId in gameData.StarterIds)
            if (!speciesById.ContainsKey(starterId))
                errors.Add($"Starter species id '{starterId}' does not exist.");

        foreach (var (tier, pool) in gameData.EnemyTierPools)
        {
            if (pool.Length == 0)
                errors.Add($"Enemy tier pool {tier} is empty.");

            foreach (var speciesId in pool)
                if (!speciesById.ContainsKey(speciesId))
                    errors.Add($"Enemy tier pool {tier} references unknown species '{speciesId}'.");
        }
    }

    private static void ValidateGambits(
        IReadOnlyList<GambitDefinition> gambits,
        IReadOnlyList<SpeciesDefinition> species,
        List<string> errors)
    {
        if (gambits.Count == 0)
            errors.Add("Gambit list is empty.");

        var duplicateGambitIds = gambits
            .GroupBy(g => g.Id, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
        if (duplicateGambitIds.Count > 0)
            errors.Add($"Duplicate gambit ids: {string.Join(", ", duplicateGambitIds)}");

        var gambitIds = gambits.Select(g => g.Id).ToHashSet(StringComparer.Ordinal);
        if (!gambitIds.Contains("none"))
            errors.Add("Gambit list must include fallback id 'none'.");

        foreach (var def in species)
            foreach (var gambitId in def.DefaultGambitIds)
                if (!gambitIds.Contains(gambitId))
                    errors.Add($"Species '{def.Id}' references unknown default gambit '{gambitId}'.");
    }

    private static void ValidateShop(IReadOnlyList<GameItem> items, List<string> errors)
    {
        if (items.Count == 0)
            errors.Add("Shop item list is empty.");

        var duplicateIds = items
            .GroupBy(i => i.Id, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
        if (duplicateIds.Count > 0)
            errors.Add($"Duplicate shop item ids: {string.Join(", ", duplicateIds)}");

        foreach (var item in items)
            if (item.Cost < 0)
                errors.Add($"Shop item '{item.Id}' has negative cost {item.Cost}.");
    }

    private static void ValidateFloorPresets(
        IReadOnlyList<FloorPreset> presets,
        IReadOnlyList<SpeciesDefinition> species,
        List<string> errors)
    {
        if (presets.Count == 0) return; // optional — no presets is valid

        var speciesIds = species.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);

        var duplicateFloors = presets
            .GroupBy(p => p.Floor)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
        if (duplicateFloors.Count > 0)
            errors.Add($"Duplicate floor preset entries for floor(s): {string.Join(", ", duplicateFloors)}");

        foreach (var preset in presets)
        {
            bool hasPlayerSpawn = false;
            bool hasStairs      = false;

            foreach (var room in preset.Rooms)
            {
                if (room.Content == FloorRoomContent.PlayerSpawn) hasPlayerSpawn = true;
                if (room.Content == FloorRoomContent.Stairs)      hasStairs      = true;

                if (room.Content == FloorRoomContent.Encounter)
                {
                    if (string.IsNullOrWhiteSpace(room.SpeciesId))
                        errors.Add($"Floor {preset.Floor} preset: Encounter room has no SpeciesId.");
                    else if (!speciesIds.Contains(room.SpeciesId))
                        errors.Add($"Floor {preset.Floor} preset: Encounter room references unknown species '{room.SpeciesId}'.");
                }

                if (room.Content == FloorRoomContent.Item
                    && !string.IsNullOrEmpty(room.ItemType)
                    && !ItemFactory.ValidPresetIds.Contains(room.ItemType))
                {
                    errors.Add(
                        $"Floor {preset.Floor} preset: Item room has unknown ItemType '{room.ItemType}'. " +
                        $"Valid values: {string.Join(", ", ItemFactory.ValidPresetIds)}");
                }
            }

            if (!hasPlayerSpawn)
                errors.Add($"Floor {preset.Floor} preset: missing PlayerSpawn room.");
            if (!hasStairs)
                errors.Add($"Floor {preset.Floor} preset: missing Stairs room.");
        }
    }
}
