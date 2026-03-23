using Pocklings.GameLogic.Models;
using Pocklings.GameLogic.Commands;

namespace Pocklings.GameLogic.Services;

/// <summary>Creature creation from species data. Wraps <see cref="StarterFactory"/>.</summary>
public interface IStarterLogic
{
    CreatureInstance CreateCreature(string speciesId, IGameConfigs configs, int instanceIndex = 0);
}
