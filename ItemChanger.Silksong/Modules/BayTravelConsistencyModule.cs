using Benchwarp.Data;
using GlobalEnums;
using ItemChanger.Events.Args;
using ItemChanger.Modules;
using ItemChanger.Silksong.Assets;
using ItemChanger.Silksong.Components;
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

    private record BellPosition(Vector2 position, bool flipped = false)
    {
        public readonly Vector2 Position = position;
        public readonly bool Flipped = flipped;
    }

    private record BayLocationProperties
    {
        public required string SceneName { get; init; }
        public required string PlayerDataBool { get; init; } = "";
        public BellPosition? CommonBellPosition { get; init; } = null;
        public BellPosition? SeaswimmerBellPosition { get; init; } = null;
        public BellPosition? BoatbugBellPosition { get; init; } = null;
    }

    private static readonly IReadOnlyDictionary<BayLocation, BayLocationProperties> LocationProperties = new Dictionary<BayLocation, BayLocationProperties>
    {
        [BayLocation.BluebloodArmada] = new() { SceneName = SceneNames.Bay_Armada },
        [BayLocation.ClambiteCove] = new() { SceneName = SceneNames.Bay_Island_Clam },
        [BayLocation.DrownedDepths] = new()
        {
            SceneName = SceneNames.Bay_Cave_01,
            CommonBellPosition = new(new(34.6f, 32f)),
        },
        [BayLocation.Gamorga] = new()
        {
            SceneName = SceneNames.Bay_Island,
            CommonBellPosition = new(new(243f, 19.5f)),
        },
        [BayLocation.GamorgaBasement] = new() { SceneName = SceneNames.Bay_Island_Basement_03 },
        [BayLocation.HatcheryRock] = new() { SceneName = SceneNames.Bay_Treasure_Island },
        [BayLocation.PharloomBay] = new()
        {
            SceneName = SceneNames.Bay_01,
            SeaswimmerBellPosition = new(new(57.4f, 10f)),
            BoatbugBellPosition = new(new(146f, 10f)),
        },
        [BayLocation.Pillars] = new() { SceneName = SceneNames.Bay_Island_Pillars },
        [BayLocation.ReelersRaft] = new() { SceneName = SceneNames.Bay_Raft },
        [BayLocation.SaltbreakManor] = new()
        {
            SceneName = SceneNames.Bay_Mansion,
            CommonBellPosition = new(new(315f, 9f)),
        },
        [BayLocation.SaltyShell] = new()
        {
            SceneName = SceneNames.Bay_Island_Tavern,
            CommonBellPosition = new(new(259f, 9f)),
        },
        [BayLocation.ScourersFort] = new()
        {
            SceneName = SceneNames.Bay_Fort_01,
            CommonBellPosition = new(new(344f, 10f)),
        },
        [BayLocation.SharpshoalReef] = new() { SceneName = SceneNames.Bay_Island_Test },
        [BayLocation.TwinIsles] = new() { SceneName = SceneNames.Bay_Island_Twins }
    };

    private static readonly IReadOnlyDictionary<string, BayLocation> BayLocationBySceneName = LocationProperties.ToDictionary(e => e.Value.SceneName, e => e.Key);

    public HashSet<BayLocation> DiscoveredLocations = [BayLocation.PharloomBay, BayLocation.SaltyShell, BayLocation.TwinIsles, BayLocation.ClambiteCove];

    private bool IsLocationDiscovered(BayLocation location) => DiscoveredLocations.Contains(location) || LocationProperties.TryGetValue(location, out var properties) && PlayerData.instance.GetBool(properties.PlayerDataBool);

    private const string RaftObject = "bay_travel_boat";
    private const string SeaswimmerObjectName = "submersible_outer";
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
            if (!BayLocationBySceneName.TryGetValue(PlayerDataAccess.BayBoatbugTargetScene, out BoatbugLocation))
                BoatbugLocation = BayLocation.PharloomBay;
        });
    }

    private void SetSeaswimmerTarget(PlayMakerFSM fsm)
    {
        TransitionPoint tp = fsm.GetComponent<TransitionPoint>();
        fsm.MustGetState("Set Scene").AddMethod(() => tp.targetScene = LocationProperties[SeaswimmerLocation].SceneName);
    }

    private void ModifyTravelObjects(SceneLoadedEventArgs args)
    {
        Scene scene = args.Scene;
        if (!BayLocationBySceneName.TryGetValue(scene.name, out BayLocation location))
            return;

        string gate = GameManager.instance.entryGateName;
        BayLocationProperties properties = LocationProperties[location];

        if (PlayerDataAccess.UnlockedBaySubmersible)
        {
            GameObject? seaswimmer = scene.FindGameObject(SeaswimmerObjectName);
            if (seaswimmer == null)
                return;

            if (SeaswimmerLocation != location)
                seaswimmer.AddComponent<Deactivator>();

            GameObject[] docks = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(includeInactive: true))
                .Where(obj => obj.name == SeaswimmerObjectName && obj.Find("door_fastTravelExit"))
                .Select(obj => obj.gameObject)
                .ToArray();

            bool docked = location == SeaswimmerLocation;
            if (docked && docks.Length > 0)
                DiscoveredLocations.Add(location);

            if (!docked)
            {
                foreach (GameObject dock in docks)
                    dock.SetActive(false);
            }

            BellPosition? position = properties.SeaswimmerBellPosition ?? properties.CommonBellPosition;
            if (position != null && docks.Length > 0 && IsLocationDiscovered(location))
            {
                AddSummoningBell(scene, position, docked ? null : () =>
                {
                    // Hatchery Rock has a dock for each of its story states.
                    GameObject? dock = docks.FirstOrDefault(d => d && d.transform.parent.gameObject.activeInHierarchy);
                    if (!dock)
                        return false;

                    SeaswimmerLocation = location;
                    PlayerDataAccess.BaySubmersibleLocation = FastTravelScenes.GetBaySubTravelLocation(scene.name);
                    CallSeaswimmer(dock);
                    return true;
                });
            }
        }
        else if (IsBoatbugAccessible)
        {
            if (location == BayLocation.PharloomBay && gate is "door_arriveByBoat" or "door_arriveAtBay_BlueIslandReady")
                BoatbugLocation = location;

            GameObject? boatbug = location == BayLocation.PharloomBay
                ? scene.FindGameObject("Bay Boatbug Shop")
                : scene.FindGameObject($"Ocean Parent/Ocean Set Parent/{RaftObject}");
            if (!boatbug)
                return;

            bool docked = location == BoatbugLocation;
            if (docked)
                DiscoveredLocations.Add(location);
            else
                boatbug.SetActive(false);

            BellPosition? position = properties.BoatbugBellPosition ?? properties.CommonBellPosition;
            if (position != null && IsLocationDiscovered(location))
            {
                AddSummoningBell(scene, position, docked ? null : () =>
                {
                    if (!boatbug || !IsBoatbugAccessible)
                        return false;

                    CallBoatbug(boatbug, location);
                    return true;
                });
            }
        }
    }

    private static void AddSummoningBell(Scene scene, BellPosition position, Func<bool>? summon)
    {
        GameObject bell = GameObjectKeys.BAY_SUMMONING_BELL().InstantiateAsset(scene);
        bell.name = "Summoning Bell";
        bell.transform.position = position.Position;
        bell.transform.localScale = position.Flipped ? new Vector3(-1, 1, 1) : Vector3.one;

        foreach (HitRigidbody2D hitbox in bell.GetComponentsInChildren<HitRigidbody2D>(includeInactive: true))
        {
            hitbox.WasHitBy += _ =>
            {
                if (summon?.Invoke() == true)
                    summon = null;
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

    private void CallBoatbug(GameObject boatbug, BayLocation location)
    {
        BoatbugLocation = location;
        boatbug.SetActive(true);
    }
}
