using Pocklings.GameLogic.Models;

namespace Pocklings.GodotClient.Presentation.Hub;

public abstract record HubIntent
{
    public sealed record StartRunPressed : HubIntent;
    public sealed record ManageGridPressed : HubIntent;
    public sealed record HealPressed : HubIntent;
    public sealed record BuyItemPressed(string ItemId) : HubIntent;
    public sealed record EditGambitsPressed(string CreatureInstanceId) : HubIntent;
    public sealed record BookPressed : HubIntent;
    public sealed record SpeciesCatalogPressed : HubIntent;
}
