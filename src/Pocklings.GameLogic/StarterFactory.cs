using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Services;

namespace Pocklings.GameLogic;

/// <summary>Creates the initial player party and roster for a new account.</summary>
public static class StarterFactory
{
    public static (Party party, Roster roster) CreateStarterParty(ISpeciesCatalog speciesCatalog, IGambitCatalog gambitCatalog)
    {
        var members = speciesCatalog.StarterIds
            .Take(3)
            .Select((id, i) => CreateCreature(id, speciesCatalog, gambitCatalog, instanceIndex: i))
            .ToList();

        var party = Party.FromMembers(members);
        var roster = new Roster();

        return (party, roster);
    }

    public static CreatureInstance CreateCreature(string speciesId, ISpeciesCatalog speciesCatalog, IGambitCatalog gambitCatalog, int instanceIndex = 0)
    {
        var species = speciesCatalog.Get(speciesId);
        return CreatureInstance.CreateFromSpecies(
            instanceId: $"{speciesId}_{instanceIndex}",
            species: species,
            catalog: gambitCatalog);
    }

    /// <summary>Convenience overload that uses the default catalog configuration.</summary>
    public static (Party party, Roster roster) CreateStarterParty()
    {
        var configs = PocklingGameRuntime.Default.Configs;
        return CreateStarterParty(configs.Get<ISpeciesCatalog>(), configs.Get<IGambitCatalog>());
    }

    /// <summary>Convenience overload that uses the default catalog configuration.</summary>
    public static CreatureInstance CreateCreature(string speciesId, int instanceIndex = 0)
    {
        var configs = PocklingGameRuntime.Default.Configs;
        return CreateCreature(speciesId, configs.Get<ISpeciesCatalog>(), configs.Get<IGambitCatalog>(), instanceIndex);
    }
}
