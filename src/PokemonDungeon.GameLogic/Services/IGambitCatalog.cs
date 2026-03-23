using Pocklings.GameLogic.Models;

namespace Pocklings.GameLogic.Services;

/// <summary>Gambit definition lookup used by the battle engine.</summary>
public interface IGambitCatalog
{
    GambitDefinition Get(string gambitId);
    IEnumerable<GambitDefinition> GetAll();
}
