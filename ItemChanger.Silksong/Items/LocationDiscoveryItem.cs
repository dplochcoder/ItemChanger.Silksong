using ItemChanger.Events.Args;
using ItemChanger.Items;
using ItemChanger.Silksong.Modules;

namespace ItemChanger.Silksong.Items;

public class LocationDiscoveryItem : Item
{
    public required GlobalEnums.BaySubTravelLocations BayLocation { get; init; }

    public override void GiveImmediate(GiveInfo info) => ActiveProfile!.Modules.Get<BayTravelConsistencyModule>()!.DiscoveredLocations.Add(BayLocation);

    public override void ResolveItem(GiveEventArgs args)
    {
        base.ResolveItem(args);
    }
}
