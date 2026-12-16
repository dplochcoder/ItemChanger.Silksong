using Benchwarp.Data;
using GlobalEnums;
using HutongGames.PlayMaker;
using ItemChanger.Events.Args;
using ItemChanger.Modules;
using ItemChanger.Silksong.Assets;
using PrepatcherPlugin;
using Silksong.FsmUtil;
using Silksong.UnityHelper.Extensions;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ItemChanger.Silksong.Modules;

/// <summary>
/// Makes changes to Boatbug and to the Seaswimmer to ensure world consistency and that all locations can be revisited.
/// This should be installed even if neither the Seaswimmer or Location Discoveries are randomized, due to one's ability to benchwarp to islands.
/// </summary>
[SingletonModule]
public class BayTravelConsistencyModule : Module
{
    /// <summary>
    /// BaySubTravelLocations do not cover Reeler's Raft, so we define a separate enum.
    /// </summary>
    public enum BayLocation
    {
        BluebloodArmada,
        ClambiteCove,
        DrownedDepths,
        Gamorga,
        GamorgaBasement,
        HatcheryRock,
        PharloomBay,
        Pillars,
        ReelersRaft,
        SaltbreakManor,
        SaltyShell,
        ScourersFort,
        SharpshoalReef,
        TwinIsles,
    }

    private record BellPosition
    {
        public required Vector2 Position { get; init; }
        public required bool Flipped { get; init; } = false;
    }

    private record BayLocationProperties
    {
        public required string SceneName { get; init; }
        public BellPosition? CommonBellPosition { get; init; } = null;
        public BellPosition? SeaswimmerBellPosition { get; init; } = null;
        public BellPosition? BoatbugBellPosition { get; init; } = null;
    }

    private static readonly IReadOnlyDictionary<BayLocation, BayLocationProperties> LocationProperties = new Dictionary<BayLocation, BayLocationProperties>
    {
        [BayLocation.BluebloodArmada] = new()
        {
            SceneName = SceneNames.Bay_Armada,
            SeaswimmerBellPosition = BellAt(76f, 23.9f),
        },
        [BayLocation.ClambiteCove] = new()
        {
            SceneName = SceneNames.Bay_Island_Clam,
            CommonBellPosition = BellAt(299f, 8.1f),
        },
        [BayLocation.DrownedDepths] = new()
        {
            SceneName = SceneNames.Bay_Cave_01,
            CommonBellPosition = BellAt(34.6f, 32f),
        },
        [BayLocation.Gamorga] = new()
        {
            SceneName = SceneNames.Bay_Island,
            CommonBellPosition = BellAt(243f, 19.5f),
        },
        [BayLocation.GamorgaBasement] = new()
        {
            SceneName = SceneNames.Bay_Island_Basement_03,
            CommonBellPosition = BellAt(33f, 21f),
        },
        [BayLocation.HatcheryRock] = new()
        {
            SceneName = SceneNames.Bay_Treasure_Island,
            SeaswimmerBellPosition = BellAt(279f, 57f),
        },
        [BayLocation.PharloomBay] = new()
        {
            SceneName = SceneNames.Bay_01,
            SeaswimmerBellPosition = BellAt(57.4f, 10f),
            BoatbugBellPosition = BellAt(146f, 10f),
        },
        [BayLocation.Pillars] = new()
        {
            SceneName = SceneNames.Bay_Island_Pillars,
            SeaswimmerBellPosition = BellAt(121f, 15.6f),
        },
        [BayLocation.ReelersRaft] = new()
        {
            SceneName = SceneNames.Bay_Raft,
            CommonBellPosition = BellAt(335.8f, 7.4f),
        },
        [BayLocation.SaltbreakManor] = new()
        {
            SceneName = SceneNames.Bay_Mansion,
            CommonBellPosition = BellAt(315f, 9f),
        },
        [BayLocation.SaltyShell] = new()
        {
            SceneName = SceneNames.Bay_Island_Tavern,
            CommonBellPosition = BellAt(259f, 9f),
        },
        [BayLocation.ScourersFort] = new()
        {
            SceneName = SceneNames.Bay_Fort_01,
            CommonBellPosition = BellAt(344f, 10f),
        },
        [BayLocation.SharpshoalReef] = new()
        {
            SceneName = SceneNames.Bay_Island_Test,
            CommonBellPosition = BellAt(263f, 9.4f),
        },
        [BayLocation.TwinIsles] = new()
        {
            SceneName = SceneNames.Bay_Island_Twins,
            CommonBellPosition = BellAt(153f, 9f),
        },
    };

    private static readonly IReadOnlyDictionary<string, BayLocation> BayLocationBySceneName = LocationProperties.ToDictionary(e => e.Value.SceneName, e => e.Key);

    public HashSet<BayLocation> DiscoveredLocations = [BayLocation.PharloomBay];

    private const string RaftObject = "bay_travel_boat";
    private const string SeaswimmerObject = "submersible_outer";
    private const string ArriveExternal = "Arrive External";

    // This is not normally tracked by vanilla, but it is in Rando's interest for this to also be consistent.
    public BayLocation BoatbugLocation = BayLocation.PharloomBay;

    // The vanilla enum doesn't support Reeler's Raft, so we track this separately as well.
    public BayLocation SeaswimmerLocation = BayLocation.GamorgaBasement;

    protected override void DoLoad()
    {
        Using(new FsmEditGroup
        {
            { new(SceneNames.Bay_01, "Bay Boatbug Shop", "Control"), RecordBoatbugLocation },
            { new(SceneNames.Bay_Submersible, "top1", "Set Target Scene"), SetSeaswimmerTarget },
        });

        GameEvents.OnNextSceneLoaded += ModifyTravelObjects;
    }

    protected override void DoUnload() => GameEvents.OnNextSceneLoaded -= ModifyTravelObjects;

    private void RecordBoatbugLocation(PlayMakerFSM fsm)
    {
        fsm.MustGetState("Load Scene").InsertMethod(0, () =>
        {
            string destination = PlayerDataAccess.BayBoatbugTargetScene;
            if (!string.IsNullOrEmpty(destination) && BayLocationBySceneName.TryGetValue(destination, out BayLocation location))
                BoatbugLocation = location;
        });
    }

    private void SetSeaswimmerTarget(PlayMakerFSM fsm)
    {
        TransitionPoint tp = fsm.gameObject.GetComponent<TransitionPoint>();
        fsm.MustGetState("Set Scene").AddMethod(_ => tp.targetScene = LocationProperties[SeaswimmerLocation].SceneName);
    }

    private bool IsBoatbugAccessible => !PlayerDataAccess.UnlockedBaySubmersible && !PlayerDataAccess.BoatbugReturned;

    private void ModifyTravelObjects(SceneLoadedEventArgs args)
    {
        Scene scene = args.Scene;
        if (!BayLocationBySceneName.TryGetValue(scene.name, out BayLocation location))
            return;

        if (location == BayLocation.PharloomBay
            && GameManager.instance.entryGateName is PrimitiveGateNames.door_arriveByBoat or PrimitiveGateNames.door_arriveAtBay_BlueIslandReady) ;
            BoatbugLocation = location;

        BayLocationProperties properties = LocationProperties[location];
        bool canUseBoatbug = !pd.UnlockedBaySubmersible && !pd.BoatbugReturned;
        string seaswimmerScene = IsSeaswimmerAtReelersRaft
            ? SceneNames.Bay_Raft
            : FastTravelScenes.GetSceneName(pd.BaySubmersibleLocation);
        bool scriptedArrival = (location == BayLocation.GamorgaBasement && !pd.UnlockedBaySubmersible)
            || (location == BayLocation.HatcheryRock && GameManager.instance.entryGateName == "door_arrive");

        List<GameObject> docks = [];
        GameObject? boatbug = location == BayLocation.PharloomBay ? scene.FindGameObject("Bay Boatbug Shop") : null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform obj in root.GetComponentsInChildren<Transform>(includeInactive: true))
            {
                if (obj.name == RaftObject && location != BayLocation.PharloomBay)
                    boatbug = obj.gameObject;

                if (obj.name == SeaswimmerObject && obj.Find("door_fastTravelExit"))
                {
                    docks.Add(obj.gameObject);
                    if (!scriptedArrival && scene.name != seaswimmerScene)
                        obj.gameObject.SetActive(false);
                }
            }
        }

        BellPosition? boatbugBell = properties.BoatbugBellPosition ?? properties.CommonBellPosition;
        if (boatbug && canUseBoatbug)
        {
            boatbug.SetActive(location == BoatbugLocation);
            if (boatbugBell != null && location != BoatbugLocation)
            {
                AddSummoningBell(scene, boatbugBell, "Boatbug", () =>
                {
                    if (!boatbug)
                        return false;

                    BoatbugLocation = location;
                    boatbug.SetActive(true);
                    return true;
                });
            }
        }
        else if (boatbug && location != BayLocation.PharloomBay)
        {
            boatbug.SetActive(false);
        }

        BellPosition? seaswimmerBell = properties.SeaswimmerBellPosition ?? properties.CommonBellPosition;
        if (seaswimmerBell != null && pd.UnlockedBaySubmersible && docks.Count > 0
            && !scriptedArrival && scene.name != seaswimmerScene)
        {
            AddSummoningBell(scene, seaswimmerBell, "Seaswimmer", () =>
            {
                // Hatchery Rock has two docks under different story states.
                GameObject? dock = docks.FirstOrDefault(d => d && d.transform.parent.gameObject.activeInHierarchy);
                if (!dock)
                    return false;

                SeaswimmerAtReelersRaft = location == BayLocation.ReelersRaft;
                pd.BaySubmersibleLocation = SeaswimmerAtReelersRaft
                    ? BaySubTravelLocations.None
                    : FastTravelScenes.GetBaySubTravelLocation(scene.name);
                CallSeaswimmer(dock);
                return true;
            });
        }
    }

    private static void AddSummoningBell(Scene scene, BellPosition position, string transport, Func<bool> summon)
    {
        GameObject bell = GameObjectKeys.BAY_SUMMONING_BELL().InstantiateAsset(scene);
        bell.name = transport + " Summoning Bell";
        bell.transform.SetPositionAndRotation(position.Position, position.Rotation);
        bell.transform.localScale = position.Scale;

        bool summoned = false;
        foreach (HitRigidbody2D hitbox in bell.GetComponentsInChildren<HitRigidbody2D>(includeInactive: true))
        {
            hitbox.WasHitBy += _ =>
            {
                if (!summoned)
                    summoned = summon();
            };
        }

        bell.SetActive(true);
    }

    private static void CallSeaswimmer(GameObject seaswimmer)
    {
        PlayMakerFSM control = seaswimmer.LocateMyFSM("Control");
        GameObject exit = seaswimmer.FindChild("door_fastTravelExit")!;
        PlayMakerFSM arrival = exit.LocateMyFSM("Sub Arrive");
        GameObject entrance = seaswimmer.FindChild("bot_sub")!;

        arrival.MustGetState("End - Without Hero").AddMethod(() => entrance.SetActive(true));

        // The external branch plays the docking animation independently of Hornet's scene entry.
        control.Fsm.StartState = "Inert";
        arrival.Fsm.StartState = ArriveExternal;
        entrance.SetActive(false);
        exit.SetActive(true);
        seaswimmer.SetActive(true);

        if (control.Fsm.Initialized && control.ActiveStateName != "Inert")
            control.SetState("Inert");

        if (arrival.Fsm.Initialized && arrival.ActiveStateName != ArriveExternal)
            arrival.SetState(ArriveExternal);
    }
}
