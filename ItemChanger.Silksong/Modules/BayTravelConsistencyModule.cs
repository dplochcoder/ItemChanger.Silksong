using Benchwarp.Data;
using GlobalEnums;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using ItemChanger.Events.Args;
using ItemChanger.Extensions;
using ItemChanger.Modules;
using ItemChanger.Serialization;
using ItemChanger.Silksong.Assets;
using ItemChanger.Silksong.Components;
using ItemChanger.Silksong.Serialization;
using ItemChanger.Silksong.Util;
using PrepatcherPlugin;
using Silksong.FsmUtil;
using Silksong.FsmUtil.Actions;
using TeamCherry.Localization;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityHelpers = Silksong.UnityHelper.Extensions.UnityExtensions;

namespace ItemChanger.Silksong.Modules;

/// <summary>
/// Makes changes to Boatbug and to the Seaswimmer to ensure world consistency and that all locations can be revisited.
/// This should be installed even if neither the Seaswimmer or Location Discoveries are randomized, due to one's ability to benchwarp to islands.
/// </summary>
[SingletonModule]
public class BayTravelConsistencyModule : Module
{
    public const BaySubTravelLocations BluebloodArmada = BaySubTravelLocations.TreasureIsland;
    public const BaySubTravelLocations ClambiteCove = BaySubTravelLocations.Clam;
    public const BaySubTravelLocations DrownedDepths = BaySubTravelLocations.KelpCaves;
    public const BaySubTravelLocations Gamorga = BaySubTravelLocations.BlueIsland;
    public const BaySubTravelLocations GamorgaBasement = BaySubTravelLocations.BlueIslandBasement;
    public static readonly BaySubTravelLocations HatcheryRock = CustomEnums.CreateNew<BaySubTravelLocations>(nameof(HatcheryRock));
    public const BaySubTravelLocations PharloomBay = BaySubTravelLocations.Bay;
    public const BaySubTravelLocations Pillars = BaySubTravelLocations.Pillars;
    public static readonly BaySubTravelLocations ReelersRaft = CustomEnums.CreateNew<BaySubTravelLocations>(nameof(ReelersRaft));
    public const BaySubTravelLocations SaltbreakManor = BaySubTravelLocations.Mansion;
    public const BaySubTravelLocations SaltyShell = BaySubTravelLocations.Tavern;
    public const BaySubTravelLocations ScourersFort = BaySubTravelLocations.PirateCove;
    public const BaySubTravelLocations SharpshoalReef = BaySubTravelLocations.Long;
    public const BaySubTravelLocations TwinIsles = BaySubTravelLocations.Twins;

    public static IEnumerable<BaySubTravelLocations> AllNavigableLocations =>
    [
        BluebloodArmada,
        ClambiteCove,
        DrownedDepths,
        Gamorga,
        // GamorgaBasement,  // Not navigable
        HatcheryRock,
        PharloomBay,
        Pillars,
        ReelersRaft,
        SaltbreakManor,
        SaltyShell,
        ScourersFort,
        SharpshoalReef,
        TwinIsles,
    ];

    private record BellPosition(Vector2 position, bool flipped = false)
    {
        public readonly Vector2 Position = position;
        public readonly bool Flipped = flipped;
    }

    private record BayLocationProperties
    {
        public required string SceneName { get; init; }
        public required LanguageString LocationName { get; init; }
        public string PlayerDataBoolName { get; init; } = "";
        public BellPosition? CommonBellPosition { get; init; } = null;
        public BellPosition? SeaswimmerBellPosition { get; init; } = null;
        public BellPosition? BoatbugBellPosition { get; init; } = null;
    }

    private static readonly IReadOnlyDictionary<BaySubTravelLocations, BayLocationProperties> LocationProperties = new Dictionary<BaySubTravelLocations, BayLocationProperties>
    {
        [BluebloodArmada] = new()
        {
            SceneName = SceneNames.Bay_Armada,
            LocationName = new("Bay", "BAY_ARMADA_MAIN"),
            PlayerDataBoolName = nameof(PlayerData.DiscoveredLocation_Armada)
        },
        [ClambiteCove] = new()
        {
            SceneName = SceneNames.Bay_Island_Clam,
            LocationName = new("Bay", "BAY_CLAM")
        },
        [DrownedDepths] = new()
        {
            SceneName = SceneNames.Bay_Cave_01,
            LocationName = new("Bay", "BAY_DEEPCAVE"),
            PlayerDataBoolName = nameof(PlayerData.DiscoveredLocation_DeepCave),
            CommonBellPosition = new(new(34.6f, 32f)),
        },
        [Gamorga] = new()
        {
            SceneName = SceneNames.Bay_Island,
            LocationName = new("Bay", "BAY_BLUEISLAND"),
            PlayerDataBoolName = nameof(PlayerData.DiscoveredLocation_Blue),
            CommonBellPosition = new(new(243f, 19.5f)),
        },
        [GamorgaBasement] = new()
        {
            SceneName = SceneNames.Bay_Island_Basement_03,
            LocationName = new("Bay", "BAY_BLUEISLAND")
        },
        [HatcheryRock] = new()
        {
            SceneName = SceneNames.Bay_Treasure_Island,
            LocationName = new("Bay", "BAY_TREASUREISLAND")
        },
        [PharloomBay] = new()
        {
            SceneName = SceneNames.Bay_01,
            LocationName = new("Bay", "BAY_TOWN"),
            SeaswimmerBellPosition = new(new(57.4f, 10f)),
            BoatbugBellPosition = new(new(146f, 10f)),
        },
        [Pillars] = new()
        {
            SceneName = SceneNames.Bay_Island_Pillars,
            LocationName = new("Bay", "BAY_PILLARS"),
            PlayerDataBoolName = nameof(PlayerData.DiscoveredLocation_Pillars)
        },
        [ReelersRaft] = new()
        {
            SceneName = SceneNames.Bay_Raft,
            LocationName = new("Bay", "BAY_RAFT"),
            PlayerDataBoolName = nameof(PlayerData.DiscoveredLocation_Raft)
        },
        [SaltbreakManor] = new()
        {
            SceneName = SceneNames.Bay_Mansion,
            LocationName = new("Bay", "BAY_MANSION"),
            PlayerDataBoolName = nameof(PlayerData.DiscoveredLocation_Mansion),
            CommonBellPosition = new(new(315f, 9f)),
        },
        [SaltyShell] = new()
        {
            SceneName = SceneNames.Bay_Island_Tavern,
            LocationName = new("Bay", "BAY_TAVERN"),
            CommonBellPosition = new(new(259f, 9f)),
        },
        [ScourersFort] = new()
        {
            SceneName = SceneNames.Bay_Fort_01,
            LocationName = new("Bay", "BAY_FORT"),
            PlayerDataBoolName = nameof(PlayerData.DiscoveredLocation_Fort),
            CommonBellPosition = new(new(344f, 10f)),
        },
        [SharpshoalReef] = new()
        {
            SceneName = SceneNames.Bay_Island_Test,
            LocationName = new("Bay", "BAY_REEF"),
            PlayerDataBoolName = nameof(PlayerData.DiscoveredLocation_Reef)
        },
        [TwinIsles] = new()
        {
            SceneName = SceneNames.Bay_Island_Twins,
            LocationName = new("Bay", "BAY_TWINS")
        }
    };

    private static readonly IReadOnlyDictionary<string, BaySubTravelLocations> BayLocationBySceneName = LocationProperties.ToDictionary(e => e.Value.SceneName, e => e.Key);

    // Set of all discovered locations.
    public HashSet<BaySubTravelLocations> DiscoveredLocations = [PharloomBay, SaltyShell, TwinIsles, ClambiteCove];

    // Set to true when the player breaks the engine. We never set bayCrashedAirshipBattleCompleted.
    public bool BrokeDauntilusEngine = false;

    // This is not normally tracked by vanilla, but it is in Rando's interest for this to also be consistent.
    public BaySubTravelLocations BoatbugLocation = PharloomBay;

    // The vanilla enum doesn't support Reeler's Raft, so we track this separately as well.
    public BaySubTravelLocations SeaswimmerLocation = GamorgaBasement;

    // If true, allow navigating to Reeler's Raft again even after completing the quest.
    public IValueProvider<bool> KeepReelersRaftAccessible = new BoxedBool { Value = true };

    // If true, allow navigating to the Armada again even after blowing up the Dauntilus.
    public IValueProvider<bool> KeepArmadaAccessible = new BoxedBool { Value = true };

    private bool IsLocationDiscovered(BaySubTravelLocations location) =>
        DiscoveredLocations.Contains(location)
        || (LocationProperties.TryGetValue(location, out var properties)
            && PlayerData.instance.GetBool(properties.PlayerDataBoolName));

    protected override void DoLoad()
    {
        Using(new HarmonyPatchGroup { typeof(Patches) });
        Using(new FsmEditGroup
        {
            { new(SceneNames.Bay_01, "Bay Boatbug Shop", "Control"), RecordBoatbugLocation },
            { new(SceneNames.Bay_Submersible, "top1", "Set Target Scene"), SetSeaswimmerTarget },
            { new(SceneNames.Bay_Submersible, "Machine", "Sub Map"), EditSeaswimmerMenu },
        });

        GameEvents.OnNextSceneLoaded += ModifyTravelObjects;
        PlayerDataVariableEvents<bool>.OnGetVariable += NeverBreakDauntilus;

        // PlayerData uses int serialization, we use string serialization, our version takes priority in case of divergence.
        PlayerDataAccess.BaySubmersibleLocation = SeaswimmerLocation;
    }

    protected override void DoUnload()
    {
        GameEvents.OnNextSceneLoaded -= ModifyTravelObjects;
        PlayerDataVariableEvents<bool>.OnGetVariable -= NeverBreakDauntilus;
    }

    private void RecordBoatbugLocation(PlayMakerFSM fsm)
    {
        fsm.MustGetState("Load Scene").InsertMethod(0, () =>
        {
            if (!BayLocationBySceneName.TryGetValue(PlayerDataAccess.BayBoatbugTargetScene, out BoatbugLocation))
                BoatbugLocation = PharloomBay;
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
        if (!BayLocationBySceneName.TryGetValue(scene.name, out BaySubTravelLocations location))
            return;

        string gate = GameManager.instance.entryGateName;
        BayLocationProperties properties = LocationProperties[location];

        if (PlayerDataAccess.UnlockedBaySubmersible)
        {
            GameObject? seaswimmer = scene.FindGameObject("submersible_outer");
            if (seaswimmer == null)
                return;

            bool docked = SeaswimmerLocation == location;
            if (!docked)
                seaswimmer.AddComponent<Deactivator>();

            BellPosition? position = properties.SeaswimmerBellPosition ?? properties.CommonBellPosition;
            if (position != null && IsLocationDiscovered(location))
            {
                AddSummoningBell(scene, position, docked ? null : () =>
                {
                    SeaswimmerLocation = location;
                    CallSeaswimmer(seaswimmer);
                });
            }
        }
        else
        {
            GameObject? boatbug = scene.FindGameObject($"Ocean Parent/Ocean Set Parent/bay_travel_boat");
            if (boatbug == null)
                return;

            bool docked = location == BoatbugLocation;
            if (!docked)
                boatbug.AddComponent<Deactivator>();

            BellPosition? position = properties.BoatbugBellPosition ?? properties.CommonBellPosition;
            if (position != null && IsLocationDiscovered(location))
            {
                AddSummoningBell(scene, position, docked ? null : () =>
                {
                    BoatbugLocation = location;
                    UnityHelpers.RemoveComponents<Deactivator>(boatbug);
                    boatbug.SetActive(true);
                });
            }
        }
    }

    private static void AddSummoningBell(Scene scene, BellPosition position, Action? summon)
    {
        GameObject bell = GameObjectKeys.BAY_SUMMONING_BELL().InstantiateAsset(scene);
        bell.name = "Summoning Bell";
        bell.transform.position = position.Position;
        bell.transform.localScale = position.Flipped ? new Vector3(-1, 1, 1) : Vector3.one;

        foreach (HitRigidbody2D hitbox in bell.GetComponentsInChildren<HitRigidbody2D>(includeInactive: true))
            hitbox.WasHitBy += _ => WrapSummon();
        bell.SetActive(true);

        void WrapSummon()
        {
            summon?.Invoke();
            summon = null;
        }
    }

    private static void CallSeaswimmer(GameObject seaswimmer)
    {
        seaswimmer.LocateMyFSM("Control").Fsm.StartState = "Inert";
        GameObject exit = seaswimmer.FindChild(PrimitiveGateNames.door_fastTravelExit)!;
        PlayMakerFSM arrival = exit.LocateMyFSM("Sub Arrive")!;
        arrival.Fsm.StartState = "Arrive External";

        GameObject entrance = seaswimmer.FindChild(PrimitiveGateNames.bot_sub)!;
        arrival.MustGetState("End - Without Hero").AddMethod(() => entrance.SetActive(true));

        entrance.SetActive(false);
        exit.SetActive(true);
        UnityHelpers.RemoveComponents<Deactivator>(seaswimmer);
        seaswimmer.SetActive(true);
    }

    private void EditSeaswimmerMenu(PlayMakerFSM fsm)
    {
        FsmState init = fsm.MustGetState("Init");
        CreateObject createMap = init.GetFirstActionOfType<CreateObject>()!;
        GameObject mapPrefab = createMap.gameObject.Value;
        FsmGameObject spawnedMap = fsm.FsmVariables.FindFsmGameObject("Spawned Map");
        init.RemoveFirstActionOfType<CreateObject>();
        init.RemoveFirstActionOfType<ActivateGameObject>();

        // Suppress custom location dialogues.
        fsm.MustGetState("Armada?").Actions = [new LambdaAction { Method = () => fsm.SendEvent("CANCEL") }];
        fsm.MustGetState("Can Travel?").Actions = [new LambdaAction { Method = () => fsm.SendEvent("FINISHED") }];

        FsmEnum targetLocation = fsm.FsmVariables.FindFsmEnum("Target Location");
        FsmEnum thisLocation = fsm.FsmVariables.FindFsmEnum("This Location");
        FsmState open = fsm.MustGetState("Open map");
        open.InsertMethod(open.IndexFirstActionOfType<OpenBaySubTravelMap>(), () =>
        {
            targetLocation.Value = BaySubTravelLocations.None;
            thisLocation.Value = SeaswimmerLocation;

            if (spawnedMap.Value != null)
                UObject.Destroy(spawnedMap.Value);
            spawnedMap.Value = CreateSeaswimmerMap(mapPrefab, fsm.gameObject.scene);
        });

        FsmString destination = fsm.FsmVariables.FindFsmString("To Scene");
        FsmState choose = fsm.MustGetState("Choose Scene");
        choose.Actions[choose.IndexFirstActionOfType<GetBaySubTravelScene>()] = new LambdaAction
        {
            Method = () =>
            {
                if (LocationProperties.TryGetValue((BaySubTravelLocations)targetLocation.Value, out var location))
                    destination.Value = location.SceneName;
                else
                    fsm.SendEvent("INVALID");
            },
        };

        FsmState setRespawn = fsm.MustGetState("Set Respawn");
        setRespawn.GetFirstActionOfType<EnumCompare>()!.compareTo.Value = BluebloodArmada;
        setRespawn.InsertMethod(0, () =>
        {
            if (BayLocationBySceneName.TryGetValue(destination.Value, out BaySubTravelLocations location))
                SeaswimmerLocation = location;
        });
    }

    private GameObject CreateSeaswimmerMap(GameObject prefab, Scene scene)
    {
        GameObject inactive = scene.NewGameObject();
        inactive.SetActive(false);
        GameObject map = UObject.Instantiate(prefab, inactive.transform);
        map.SetActive(false);
        map.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        HashSet<BaySubTravelLocations> accessibleLocations = [.. AllNavigableLocations.Where(IsLocationDiscovered)];
        bool hatcheryDiscovered = accessibleLocations.Contains(HatcheryRock);
        bool splitHatchery = hatcheryDiscovered && BrokeDauntilusEngine;

        Dictionary<BaySubTravelLocations, BaySubTravelMapPiece> pieces = map
            .GetComponentsInChildren<BaySubTravelMapPiece>(includeInactive: true)
            .Where(piece => piece.pairedButton)
            .ToDictionary(piece => piece.pairedButton.TargetLocation);

        if (accessibleLocations.Contains(ReelersRaft))
            AddMenuDestination(pieces[SaltyShell], ReelersRaft, "BAY_RAFT", new Vector3(1.9f, -1.25f, 0f));

        BaySubTravelMapPiece armada = pieces[BaySubTravelLocations.Armada];
        if (splitHatchery)
            AddMenuDestination(armada, HatcheryRock, "BAY_TREASUREISLAND", new Vector3(2.35f, 0.2f, 0f));

        armada.pairedButton.targetLocation = BluebloodArmada;
        SetMenuLabel(armada.pairedButton, hatcheryDiscovered && !splitHatchery ? "BAY_TREASUREISLAND" : "BAY_ARMADA_MAIN");

        foreach (BaySubTravelMapPiece piece in pieces.Values)
        {
            BaySubTravelMapButton button = piece.pairedButton;
            var target = button.TargetLocation;
            bool show = (target == BluebloodArmada && hatcheryDiscovered) || accessibleLocations.Contains(target);

            if (show)
            {
                button.playerDataBool = "";
                button.disappearBool = "";
            }
            else
            {
                button.transform.SetParent(inactive.transform, worldPositionStays: false);
                piece.transform.SetParent(inactive.transform, worldPositionStays: false);
            }
        }

        BaySubTravelMap travelMap = map.GetComponent<BaySubTravelMap>();
        travelMap.Opening += () => travelMap.AutoSelectLocation = SeaswimmerLocation switch
        {
            BaySubTravelLocations.BlueIslandBasement => BaySubTravelLocations.BlueIsland,
            BaySubTravelLocations.TreasureIsland when !BrokeDauntilusEngine => BaySubTravelLocations.Armada,
            _ => SeaswimmerLocation
        };

        map.transform.SetParent(null, worldPositionStays: true);
        map.SetActive(true);
        UObject.Destroy(inactive);
        return map;
    }

    private static void AddMenuDestination(BaySubTravelMapPiece template, BaySubTravelLocations target, string label, Vector3 mapOffset)
    {
        BaySubTravelMapButton source = template.pairedButton;
        BaySubTravelMapButton button = UObject.Instantiate(source, source.transform.parent);
        button.transform.SetSiblingIndex(source.transform.GetSiblingIndex() + 1);
        button.targetLocation = target;
        button.playerDataBool = "";
        button.disappearBool = "";
        SetMenuLabel(button, label);

        BaySubTravelMapPiece piece = UObject.Instantiate(template, template.transform.parent);
        piece.transform.localPosition += mapOffset;
        piece.pairedButton = button;
    }

    private static void SetMenuLabel(BaySubTravelMapButton button, string key) =>
        button.GetComponent<SetTextMeshProGameText>().Text = new LocalisedString("Bay", key);

    private static bool NeverBreakDauntilus(PlayerData pd, string fieldName, bool current)
    {
        if (fieldName == nameof(PlayerData.bayCrashedAirshipBattleCompleted))
            return false;
        else
            return current;
    }

    [HarmonyPatch]
    private static class Patches
    {
        [HarmonyPatch(typeof(FastTravelScenes), nameof(FastTravelScenes.GetSceneName), [typeof(BaySubTravelLocations)])]
        [HarmonyPostfix]
        private static void GetSceneName(BaySubTravelLocations location, ref string __result)
        {
            if (LocationProperties.TryGetValue(location, out var properties))
                __result = properties.SceneName;
        }
    }
}
