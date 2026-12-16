using Benchwarp.Data;
using ItemChanger;
using ItemChanger.Silksong.Modules.FastTravel;
using ItemChanger.Silksong.RawData;

namespace ItemChangerTesting.ModuleTests;

internal class FastTravelTest : Test
{
    public override TestMetadata GetMetadata() => new()
    {
        Folder = TestFolder.ModuleTests,
        MenuName = "Fast Travel",
        MenuDescription = "Tests the fast travel stuff",
        Revision = 2026041500,
    };

    private static readonly IReadOnlyList<string> AllBellways =
    [
        ItemNames.Bellway__Bone_Bottom,
        ItemNames.Bellway__The_Marrow,
        ItemNames.Bellway__Deep_Docks,
        ItemNames.Bellway__Far_Fields,
        ItemNames.Bellway__Greymoor,
        ItemNames.Bellway__Bellhart,
        ItemNames.Bellway__Shellwood,
        ItemNames.Bellway__Blasted_Steps,
        ItemNames.Bellway__The_Slab,
        ItemNames.Bellway__Grand_Bellway,
        ItemNames.Bellway__Bilewater,
        ItemNames.Bellway__Putrified_Ducts,
    ];

    private static readonly IReadOnlyList<string> AllBayLocations =
    [
        ItemNames.Location_Discovered__Clambite_Cove,
        ItemNames.Location_Discovered__Drowned_Depths,
        ItemNames.Location_Discovered__Gamorga,
        ItemNames.Location_Discovered__Hatchery_Rock,
        ItemNames.Location_Discovered__Pharloom_Bay,
        ItemNames.Location_Discovered__Reeler_s_Raft,
        ItemNames.Location_Discovered__Saltbreak_Manor,
        ItemNames.Location_Discovered__Salty_Shell,
        ItemNames.Location_Discovered__Sharpshoal_Reef,
        ItemNames.Location_Discovered__Scourer_s_Fort,
        ItemNames.Location_Discovered__The_Pillars,
        ItemNames.Location_Discovered__Twin_Isles,
        ItemNames.Location_Discovered__Drowned_Depths,
    ];

    private static readonly IReadOnlyList<string> AllVentricas =
    [
        ItemNames.Ventrica__Terminus,
        ItemNames.Ventrica__Memorium,
        ItemNames.Ventrica__High_Halls,
        ItemNames.Ventrica__First_Shrine,
        ItemNames.Ventrica__Choral_Chambers,
        ItemNames.Ventrica__Grand_Bellway,
        ItemNames.Ventrica__Underworks,
    ];

    public override void Setup(TestArgs args)
    {
        StartNear(SceneNames.Bellway_01, PrimitiveGateNames.left1);

        Modules.CreateBellwayModules();
        Modules.CreateSeaswimmerModules();
        Modules.CreateVentricaModules();

        foreach (string name in AllBellways)
            Profile.AddPlacement(Finder.GetLocation(name)!.Wrap().Add(Finder.GetItem(name)!));

        // Bay locations have varied and complex vanilla locations, we don't test those here.
        int i = 0;
        foreach (string name in AllBayLocations)
            Profile.AddPlacement(CommonLocations.GetBonebottomLocation(i++).Wrap().Add(Finder.GetItem(name)!));

        foreach (string name in AllVentricas)
            Profile.AddPlacement(Finder.GetLocation(name)!.Wrap().Add(Finder.GetItem(name)!));
    }
}
