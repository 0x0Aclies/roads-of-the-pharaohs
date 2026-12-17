using System;
using System.Collections.Generic;
using Game.Presentation.UnityRuntime;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RoadsOfThePharaohs
{
    public enum StationKind
    {
        MissionBoard = 0,
        CityMarket = 1,
        WarehouseDelivery = 2,
        LivestockPen = 3,
        MilitaryPost = 4,
        HarborTransfer = 5
    }

    public sealed class CityStationInteractable : MonoBehaviour, IRoadInteractable
    {
        public CityId City;
        public StationKind Kind;
        public string PromptLabel;
        public float CustomRadius = 4.2f;
        public Action<CityId, StationKind> OnInteract;

        public Vector3 WorldPosition => transform.position;
        public float InteractRadius => CustomRadius;

        public bool CanInteract(PlayerCharacterController player, TransportMode activeMode)
        {
            return activeMode == TransportMode.OnFoot;
        }

        public string GetPrompt(PlayerCharacterController player, TransportMode activeMode)
        {
            return PromptLabel;
        }

        public void Interact()
        {
            OnInteract?.Invoke(City, Kind);
        }
    }

    public sealed class NileWorldArtifacts
    {
        public PlayerCharacterController Player;
        public OxCartVehicle Cart;
        public NileBoatVehicle Boat;
        public Dictionary<CityId, CityHarborZone> HarborZones = new Dictionary<CityId, CityHarborZone>();
        public Dictionary<(CityId, StationKind), Vector3> StationPositions = new Dictionary<(CityId, StationKind), Vector3>();
        public List<CityStationInteractable> Stations = new List<CityStationInteractable>();
        public Transform ObjectiveBeacon;
    }

    /// <summary>
    /// Constructs the expanded 4-city Bronze Age Nile valley (Edfu, Thebes, Abydos, Memphis),
    /// west-bank King's Road, navigable river channel, city piers, vehicles, and mission stations.
    /// </summary>
    public static class NileWorldBuilder
    {
        public const float WaterSurfaceY = 0.0f;
        public const float BankElevationY = 1.6f;

        public static readonly Vector3 PlayerSpawnPos = new Vector3(-18f, 1.75f, 10f);
        public static readonly Vector3 CartSpawnPos = new Vector3(-3f, 1.68f, 22f);
        public static readonly Vector3 InitialBoatDockPos = new Vector3(48.5f, 0.0f, 42f);

        public static float SampleGroundHeight(float x, float z)
        {
            if (x >= 100f)
            {
                float tEast = Mathf.Clamp01((x - 100f) / 14f);
                float dune = Mathf.Sin(z * 0.05f) * 1.4f + Mathf.Cos(x * 0.07f) * 0.8f;
                return Mathf.Lerp(-2.6f, 5.4f + dune, Mathf.SmoothStep(0f, 1f, tEast));
            }
            if (x >= 40f && x < 100f) return -2.6f;

            float basePlateau = BankElevationY;
            if (x > 34f)
            {
                float tShore = Mathf.Clamp01((x - 34f) / 6f);
                return Mathf.Lerp(basePlateau, -2.6f, Mathf.SmoothStep(0f, 1f, tShore));
            }

            float westRise = 0f;
            if (x < -46f)
            {
                float d = (-46f - x) / 26f;
                westRise = d * d * 7.0f + Mathf.Sin(z * 0.06f) * 0.8f;
            }
            float nsRise = 0f;
            if (z < -160f) nsRise = ((-160f - z) / 24f) * 4.5f;
            if (z > 350f) nsRise = ((z - 350f) / 24f) * 4.5f;
            return basePlateau + westRise + nsRise;
        }

        public static bool IsDeepWater(float x, float z) => x >= 39.2f && x <= 100f;

        public static Vector3 ClampFootPosition(Vector3 p)
        {
            p.x = Mathf.Clamp(p.x, -56f, 44.5f);
            p.z = Mathf.Clamp(p.z, -165f, 354f);
            return p;
        }

        public static Vector3 ClampCartPosition(Vector3 p)
        {
            p.x = Mathf.Clamp(p.x, -48f, 37.5f);
            p.z = Mathf.Clamp(p.z, -158f, 346f);
            return p;
        }

        public static Vector3 ClampBoatToChannel(Vector3 p)
        {
            p.x = Mathf.Clamp(p.x, 48.0f, 94.0f);
            p.z = Mathf.Clamp(p.z, -155f, 348f);
            return p;
        }

        public static NileWorldArtifacts BuildWorld(Transform root, ThirdPersonOrbitCamera camCtrl)
        {
            var catalog = VisualAssetCatalog.Instance;
            SetupLightingAndEnvironment(root);

            CreateTerrainMesh(root, catalog);
            CreateWaterSurface(root, catalog);
            BuildKingsRoadAndHarborSpurs(root, catalog);

            var artifacts = new NileWorldArtifacts();

            BuildEdfuCity(root, catalog, artifacts);
            BuildThebesCity(root, catalog, artifacts);
            BuildAbydosCity(root, catalog, artifacts);
            BuildMemphisCity(root, catalog, artifacts);
            BuildRiverAndCliffDetails(root, catalog);

            artifacts.Player = SpawnPlayer(root, catalog, camCtrl);
            artifacts.Cart = SpawnOxCart(root, catalog);
            artifacts.Boat = SpawnCargoBoat(root, catalog);

            foreach (var meta in KingdomCatalog.AllCities)
            {
                BuildPier(root, catalog, $"{meta.Id}Pier", new Vector3(36f, 1.50f, meta.HarborCenterZ), new Vector3(14f, 0.45f, 8.5f));

                var zoneGo = new GameObject($"{meta.Id}HarborZone");
                zoneGo.transform.SetParent(root, false);
                zoneGo.transform.position = new Vector3(meta.HarborCenterX, WaterSurfaceY + 0.1f, meta.HarborCenterZ);
                var zone = zoneGo.AddComponent<CityHarborZone>();
                zone.Initialize(meta.Id, artifacts.Boat, catalog?.sandstoneMaterial);
                artifacts.Boat.RegisterHarborZone(meta.Id, zone);
                artifacts.HarborZones[meta.Id] = zone;

                Vector3 transferPos = new Vector3(34.5f, BankElevationY, meta.HarborCenterZ);
                var transferSt = SpawnPropStation(root, catalog?.cratesStacked, meta.Id, StationKind.HarborTransfer,
                    transferPos, $"{meta.DisplayName} Dock Transfer", new Color(0.24f, 0.72f, 0.78f));
                RegisterStation(artifacts, transferSt);
            }

            artifacts.ObjectiveBeacon = CreateObjectiveBeacon(root);

            artifacts.Player.RegisterInteractable(artifacts.Cart);
            artifacts.Player.RegisterInteractable(artifacts.Boat);
            for (int i = 0; i < artifacts.Stations.Count; i++)
            {
                artifacts.Player.RegisterInteractable(artifacts.Stations[i]);
            }

            return artifacts;
        }

        private static void SetupLightingAndEnvironment(Transform root)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.90f, 0.81f, 0.67f, 1f);
            RenderSettings.fogStartDistance = 135f;
            RenderSettings.fogEndDistance = 420f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.86f, 0.83f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.75f, 0.66f, 0.53f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.34f, 0.24f);

            Light sun = Object.FindObjectOfType<Light>();
            if (sun == null)
            {
                var lightGo = new GameObject("NileSunlight");
                lightGo.transform.SetParent(root, false);
                sun = lightGo.AddComponent<Light>();
            }
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.94f, 0.82f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(46f, -35f, 0f);
        }

        private static void CreateTerrainMesh(Transform root, VisualAssetCatalog catalog)
        {
            const int nx = 64;
            const int nz = 140;
            const float minX = -72f, maxX = 128f;
            const float minZ = -185f, maxZ = 375f;

            var mesh = new Mesh { name = "PharaohNileTerrainMesh" };
            var verts = new Vector3[(nx + 1) * (nz + 1)];
            var uvs = new Vector2[verts.Length];
            var colors = new Color[verts.Length];

            Color desertSand = new Color(0.84f, 0.73f, 0.52f);
            Color siltGreen = new Color(0.55f, 0.54f, 0.34f);
            Color cliffRock = new Color(0.62f, 0.50f, 0.36f);
            Color riverbed = new Color(0.28f, 0.34f, 0.28f);

            int idx = 0;
            for (int iz = 0; iz <= nz; iz++)
            {
                float z = Mathf.Lerp(minZ, maxZ, iz / (float)nz);
                for (int ix = 0; ix <= nx; ix++)
                {
                    float x = Mathf.Lerp(minX, maxX, ix / (float)nx);
                    float y = SampleGroundHeight(x, z);
                    verts[idx] = new Vector3(x, y, z);
                    uvs[idx] = new Vector2(x * 0.08f, z * 0.08f);

                    Color c = desertSand;
                    if (y < WaterSurfaceY - 0.1f) c = riverbed;
                    else if (x >= 24f && x < 40f) c = siltGreen;
                    else if (x >= 100f) c = cliffRock;
                    colors[idx] = c;
                    idx++;
                }
            }

            var tris = new int[nx * nz * 6];
            int ti = 0;
            for (int iz = 0; iz < nz; iz++)
            {
                for (int ix = 0; ix < nx; ix++)
                {
                    int v00 = iz * (nx + 1) + ix;
                    int v10 = v00 + 1;
                    int v01 = v00 + (nx + 1);
                    int v11 = v01 + 1;
                    tris[ti++] = v00; tris[ti++] = v01; tris[ti++] = v10;
                    tris[ti++] = v10; tris[ti++] = v01; tris[ti++] = v11;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject("NileValleyTerrain");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (catalog != null && catalog.sandDiffuse != null)
            {
                mr.sharedMaterial = CreateLitMaterial(new Color(0.86f, 0.76f, 0.56f), catalog.sandDiffuse, 0.12f);
            }
            else
            {
                mr.sharedMaterial = catalog?.sandstoneMaterial ?? CreateLitMaterial(desertSand, null, 0.12f);
            }
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static void CreateWaterSurface(Transform root, VisualAssetCatalog catalog)
        {
            var water = GameObject.CreatePrimitive(PrimitiveType.Quad);
            water.name = "NileWaterSurface";
            water.transform.SetParent(root, false);
            water.transform.position = new Vector3(70f, WaterSurfaceY, 95f);
            water.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            water.transform.localScale = new Vector3(68f, 580f, 1f);
            Object.Destroy(water.GetComponent<Collider>());
            water.GetComponent<MeshRenderer>().sharedMaterial = catalog?.nileWaterMaterial
                ?? CreateLitMaterial(new Color(0.11f, 0.42f, 0.52f, 0.92f), null, 0.75f);
        }

        private static void BuildKingsRoadAndHarborSpurs(Transform root, VisualAssetCatalog catalog)
        {
            var roadGroup = new GameObject("KingsRoadNetwork").transform;
            roadGroup.SetParent(root, false);

            Vector3[] trunk =
            {
                new Vector3(-16f, 1.62f, -125f),
                new Vector3(-8f, 1.62f, -55f),
                new Vector3(-10f, 1.62f, 18f),
                new Vector3(4f, 1.62f, 95f),
                new Vector3(-10f, 1.62f, 175f),
                new Vector3(2f, 1.62f, 245f),
                new Vector3(-6f, 1.62f, 315f)
            };

            for (int i = 0; i < trunk.Length - 1; i++)
            {
                BuildRoadSegment(roadGroup, $"KingsRoad_{i}", trunk[i], trunk[i + 1], 6.4f, catalog);
                Vector3 mid = (trunk[i] + trunk[i + 1]) * 0.5f;
                PlaceBuilding(roadGroup, catalog?.torchLit, $"RoadTorch_{i}", mid + new Vector3(-4.2f, 0f, 0f), 0f, 1.3f, new Color(0.95f, 0.55f, 0.15f), new Vector3(0.4f, 2f, 0.4f), false);
                PlaceBuilding(roadGroup, catalog?.palmStraight, $"RoadPalm_{i}", mid + new Vector3(4.6f, 0f, 2f), i * 50f, 1.5f, new Color(0.28f, 0.55f, 0.22f), new Vector3(1.2f, 5f, 1.2f), false);
            }

            // Paved spurs connecting each city square directly to its Nile Pier
            BuildRoadSegment(roadGroup, "EdfuPierSpur", new Vector3(-12f, 1.62f, -125f), new Vector3(31f, 1.62f, -125f), 5.4f, catalog);
            BuildRoadSegment(roadGroup, "ThebesPierSpur", new Vector3(-6f, 1.62f, 20f), new Vector3(31f, 1.62f, 42f), 5.6f, catalog);
            BuildRoadSegment(roadGroup, "AbydosPierSpur", new Vector3(-10f, 1.62f, 175f), new Vector3(31f, 1.62f, 175f), 5.4f, catalog);
            BuildRoadSegment(roadGroup, "MemphisPierSpur", new Vector3(-4f, 1.62f, 315f), new Vector3(31f, 1.62f, 315f), 5.6f, catalog);

            // Subtle King's Road sandstone cairns & Nile river channel markers for effortless wayfinding
            Material cairnMat = CreateLitMaterial(new Color(0.84f, 0.69f, 0.36f), null, 0.2f);
            Material channelMat = CreateLitMaterial(new Color(0.95f, 0.78f, 0.26f), null, 0.4f);
            for (float z = -100f; z <= 300f; z += 55f)
            {
                var cairn = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cairn.name = $"RoadMarker_{z:F0}";
                cairn.transform.SetParent(roadGroup, false);
                cairn.transform.position = new Vector3(-13f, SampleGroundHeight(-13f, z) + 0.65f, z);
                cairn.transform.localScale = new Vector3(0.45f, 1.3f, 0.45f);
                Object.Destroy(cairn.GetComponent<Collider>());
                cairn.GetComponent<Renderer>().sharedMaterial = cairnMat;

                var riverMarker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                riverMarker.name = $"NileChannelMarker_{z:F0}";
                riverMarker.transform.SetParent(roadGroup, false);
                riverMarker.transform.position = new Vector3(68f, WaterSurfaceY + 0.55f, z);
                riverMarker.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
                riverMarker.transform.localScale = new Vector3(0.55f, 1.1f, 0.55f);
                Object.Destroy(riverMarker.GetComponent<Collider>());
                riverMarker.GetComponent<Renderer>().sharedMaterial = channelMat;
            }
        }

        private static void BuildEdfuCity(Transform root, VisualAssetCatalog catalog, NileWorldArtifacts artifacts)
        {
            var g = new GameObject("City_Edfu").transform;
            g.SetParent(root, false);

            SpawnGroundPad(g, "EdfuPlaza", new Vector3(-14f, 1.61f, -125f), new Vector3(34f, 0.12f, 28f), catalog?.roadStoneMaterial, new Color(0.76f, 0.67f, 0.50f));
            PlaceBuilding(g, catalog?.egyptianTemple, "EdfuTempleOfHorus", new Vector3(-34f, BankElevationY, -108f), 32f, 2.0f, new Color(0.84f, 0.72f, 0.48f), new Vector3(8f, 6f, 8f));
            PlaceBuilding(g, catalog?.farmBarn, "EdfuFarmBarn", new Vector3(-4f, BankElevationY, -142f), 195f, 1.7f, new Color(0.75f, 0.58f, 0.38f), new Vector3(5f, 4f, 5f));
            PlaceBuilding(g, catalog?.granarySilo, "EdfuGranary", new Vector3(-28f, BankElevationY, -140f), 15f, 1.8f, new Color(0.82f, 0.70f, 0.48f), new Vector3(4.5f, 5f, 4.5f));
            PlaceBuilding(g, catalog?.stallRed, "EdfuMarketStall", new Vector3(-12f, BankElevationY, -118f), 185f, 1.35f, new Color(0.76f, 0.32f, 0.22f), new Vector3(2.5f, 2.5f, 2.5f));
            PlaceBuilding(g, catalog?.bannerYellow, "EdfuBanner1", new Vector3(24f, BankElevationY, -119f), 0f, 1.6f, new Color(0.92f, 0.76f, 0.18f), new Vector3(0.5f, 3.2f, 0.5f), false);

            for (int i = 0; i < 4; i++)
            {
                PlaceBuilding(g, catalog?.cropWheatRipe, $"EdfuWheat_{i}", new Vector3(8f + (i % 2) * 5.2f, BankElevationY, -148f + (i / 2) * 5.2f), 0f, 1.7f, new Color(0.82f, 0.72f, 0.28f), new Vector3(3f, 1f, 3f), false);
            }
            SpawnLivestockYardVisuals(g, catalog, new Vector3(2f, BankElevationY, -138f));

            RegisterStation(artifacts, SpawnPropStation(root, catalog?.pillarDecorated, CityId.Edfu, StationKind.MissionBoard,
                new Vector3(-22f, BankElevationY, -124f), "Edfu Mission Board", new Color(0.96f, 0.78f, 0.20f)));
            RegisterStation(artifacts, SpawnNpcStation(root, catalog?.citizenMaleWorker, "EdfuMarketNPC",
                CityId.Edfu, StationKind.CityMarket, new Vector3(-12f, BankElevationY, -120f), 180f, "Edfu Market — Talk / Trade", new Color(0.92f, 0.70f, 0.22f)));
            RegisterStation(artifacts, SpawnPropStation(root, catalog?.granaryHouse, CityId.Edfu, StationKind.WarehouseDelivery,
                new Vector3(-22f, BankElevationY, -136f), "Open Edfu Warehouse", new Color(0.32f, 0.80f, 0.45f)));
            RegisterStation(artifacts, SpawnPropStation(root, catalog?.fenceWood, CityId.Edfu, StationKind.LivestockPen,
                new Vector3(2f, BankElevationY, -135f), "Edfu Livestock Yard", new Color(0.82f, 0.65f, 0.35f)));
        }

        private static void BuildThebesCity(Transform root, VisualAssetCatalog catalog, NileWorldArtifacts artifacts)
        {
            var g = new GameObject("City_Thebes").transform;
            g.SetParent(root, false);

            SpawnGroundPad(g, "ThebesPlaza", new Vector3(-14f, 1.61f, 18f), new Vector3(36f, 0.12f, 32f), catalog?.roadStoneMaterial, new Color(0.76f, 0.67f, 0.50f));
            PlaceBuilding(g, catalog?.egyptianTemple, "ThebesTemple", new Vector3(-35f, BankElevationY, 36f), 26f, 2.1f, new Color(0.84f, 0.72f, 0.48f), new Vector3(9f, 7f, 9f));
            PlaceBuilding(g, catalog?.buildingMarket, "ThebesMarketHall", new Vector3(-18f, BankElevationY, 32f), 175f, 1.7f, new Color(0.78f, 0.63f, 0.42f), new Vector3(6f, 4f, 6f));
            PlaceBuilding(g, catalog?.granarySilo, "ThebesGranarySilo", new Vector3(-28f, BankElevationY, 6f), 20f, 1.8f, new Color(0.80f, 0.69f, 0.49f), new Vector3(4.5f, 5f, 4.5f));
            PlaceBuilding(g, catalog?.buildingBarracks, "ThebesBarracks", new Vector3(6f, BankElevationY, 38f), 210f, 1.7f, new Color(0.74f, 0.58f, 0.40f), new Vector3(5.5f, 4.5f, 5.5f));
            PlaceBuilding(g, catalog?.weaponRack, "ThebesWeaponRack", new Vector3(1f, BankElevationY, 33f), 190f, 1.35f, new Color(0.60f, 0.44f, 0.24f), new Vector3(1.5f, 1.5f, 1.5f), false);
            PlaceBuilding(g, catalog?.stallRed, "ThebesStall", new Vector3(-11f, BankElevationY, 24f), 195f, 1.35f, new Color(0.75f, 0.28f, 0.22f), new Vector3(2.5f, 2.5f, 2.5f));
            PlaceBuilding(g, catalog?.wallGate, "ThebesEastGate", new Vector3(10f, BankElevationY, 22f), 75f, 1.5f, new Color(0.82f, 0.72f, 0.52f), new Vector3(4f, 4f, 2f), false);
            SpawnLivestockYardVisuals(g, catalog, new Vector3(-28f, BankElevationY, -4f));

            RegisterStation(artifacts, SpawnPropStation(root, catalog?.pillarDecorated, CityId.Thebes, StationKind.MissionBoard,
                new Vector3(-21f, BankElevationY, 16f), "Thebes Mission Board", new Color(0.96f, 0.78f, 0.20f)));
            RegisterStation(artifacts, SpawnNpcStation(root, catalog?.citizenMaleWorker, "ThebesMarketNPC",
                CityId.Thebes, StationKind.CityMarket, new Vector3(-12f, BankElevationY, 22f), 205f, "Thebes Market — Talk / Trade", new Color(0.92f, 0.70f, 0.22f)));
            RegisterStation(artifacts, SpawnPropStation(root, catalog?.granaryHouse, CityId.Thebes, StationKind.WarehouseDelivery,
                new Vector3(-12f, BankElevationY, 4f), "Open Thebes Warehouse", new Color(0.32f, 0.80f, 0.45f)));
            RegisterStation(artifacts, SpawnPropStation(root, catalog?.fenceWood, CityId.Thebes, StationKind.LivestockPen,
                new Vector3(-26f, BankElevationY, -1f), "Thebes Livestock Pen", new Color(0.82f, 0.65f, 0.35f)));
            RegisterStation(artifacts, SpawnNpcStation(root, catalog?.citizenMaleWorker, "ThebesBarracksCaptain",
                CityId.Thebes, StationKind.MilitaryPost, new Vector3(3f, BankElevationY, 31f), 200f, "Thebes Garrison Post", new Color(0.86f, 0.30f, 0.26f)));
        }

        private static void BuildAbydosCity(Transform root, VisualAssetCatalog catalog, NileWorldArtifacts artifacts)
        {
            var g = new GameObject("City_Abydos").transform;
            g.SetParent(root, false);

            SpawnGroundPad(g, "AbydosPlaza", new Vector3(-14f, 1.61f, 175f), new Vector3(34f, 0.12f, 28f), catalog?.roadStoneMaterial, new Color(0.76f, 0.67f, 0.50f));
            PlaceBuilding(g, catalog?.pantheon, "AbydosSacredSanctuary", new Vector3(-34f, BankElevationY, 192f), 145f, 2.0f, new Color(0.85f, 0.73f, 0.50f), new Vector3(9f, 7f, 9f));
            PlaceBuilding(g, catalog?.buildingBlacksmith, "AbydosCopperForge", new Vector3(-2f, BankElevationY, 192f), 180f, 1.7f, new Color(0.72f, 0.50f, 0.34f), new Vector3(5f, 4f, 5f));
            PlaceBuilding(g, catalog?.granarySilo, "AbydosGranary", new Vector3(-28f, BankElevationY, 158f), 10f, 1.8f, new Color(0.80f, 0.69f, 0.49f), new Vector3(4.5f, 5f, 4.5f));
            PlaceBuilding(g, catalog?.stallGreen, "AbydosMarketStall", new Vector3(-10f, BankElevationY, 178f), 180f, 1.35f, new Color(0.24f, 0.55f, 0.32f), new Vector3(2.5f, 2.5f, 2.5f));
            PlaceBuilding(g, catalog?.bannerYellow, "AbydosBanner1", new Vector3(25f, BankElevationY, 181f), 0f, 1.7f, new Color(0.92f, 0.76f, 0.18f), new Vector3(0.5f, 3.2f, 0.5f), false);

            RegisterStation(artifacts, SpawnPropStation(root, catalog?.pillarDecorated, CityId.Abydos, StationKind.MissionBoard,
                new Vector3(-22f, BankElevationY, 174f), "Abydos Mission Board", new Color(0.96f, 0.78f, 0.20f)));
            RegisterStation(artifacts, SpawnNpcStation(root, catalog?.citizenMaleWorker, "AbydosMarketNPC",
                CityId.Abydos, StationKind.CityMarket, new Vector3(-10f, BankElevationY, 176f), 180f, "Abydos Market — Talk / Trade", new Color(0.92f, 0.70f, 0.22f)));
            RegisterStation(artifacts, SpawnPropStation(root, catalog?.granaryHouse, CityId.Abydos, StationKind.WarehouseDelivery,
                new Vector3(-21f, BankElevationY, 160f), "Open Abydos Warehouse", new Color(0.32f, 0.80f, 0.45f)));
        }

        private static void BuildMemphisCity(Transform root, VisualAssetCatalog catalog, NileWorldArtifacts artifacts)
        {
            var g = new GameObject("City_Memphis").transform;
            g.SetParent(root, false);

            SpawnGroundPad(g, "MemphisPlaza", new Vector3(-6f, 1.61f, 315f), new Vector3(40f, 0.12f, 32f), catalog?.roadStoneMaterial, new Color(0.76f, 0.67f, 0.50f));
            PlaceBuilding(g, catalog?.pantheon, "MemphisGrandTemple", new Vector3(-32f, BankElevationY, 334f), 155f, 2.2f, new Color(0.86f, 0.74f, 0.52f), new Vector3(10f, 8f, 10f));
            PlaceBuilding(g, catalog?.buildingCastle, "MemphisCitadel", new Vector3(-2f, BankElevationY, 338f), 180f, 1.85f, new Color(0.78f, 0.66f, 0.46f), new Vector3(7f, 6f, 7f));
            PlaceBuilding(g, catalog?.buildingMarket, "MemphisImperialMarket", new Vector3(12f, BankElevationY, 330f), 180f, 1.75f, new Color(0.80f, 0.66f, 0.44f), new Vector3(6f, 4f, 6f));
            PlaceBuilding(g, catalog?.granarySilo, "MemphisGranary", new Vector3(-24f, BankElevationY, 298f), 20f, 1.8f, new Color(0.82f, 0.70f, 0.50f), new Vector3(4.5f, 5f, 4.5f));
            PlaceBuilding(g, catalog?.stall, "MemphisBuyerStall", new Vector3(6f, BankElevationY, 320f), 180f, 1.35f, new Color(0.24f, 0.52f, 0.76f), new Vector3(2.5f, 2.5f, 2.5f));
            PlaceBuilding(g, catalog?.bannerBlue, "MemphisBanner1", new Vector3(26f, BankElevationY, 309f), 0f, 1.8f, new Color(0.22f, 0.48f, 0.85f), new Vector3(0.5f, 3.5f, 0.5f), false);
            PlaceBuilding(g, catalog?.bannerBlue, "MemphisBanner2", new Vector3(26f, BankElevationY, 321f), 0f, 1.8f, new Color(0.22f, 0.48f, 0.85f), new Vector3(0.5f, 3.5f, 0.5f), false);

            RegisterStation(artifacts, SpawnPropStation(root, catalog?.pillarDecorated, CityId.Memphis, StationKind.MissionBoard,
                new Vector3(-16f, BankElevationY, 314f), "Memphis Mission Board", new Color(0.96f, 0.78f, 0.20f)));
            RegisterStation(artifacts, SpawnNpcStation(root, catalog?.citizenFemaleDress, "MemphisMarketNPC",
                CityId.Memphis, StationKind.CityMarket, new Vector3(6f, BankElevationY, 318f), 180f, "Memphis Market — Talk / Trade", new Color(0.92f, 0.76f, 0.24f)));
            RegisterStation(artifacts, SpawnPropStation(root, catalog?.granaryHouse, CityId.Memphis, StationKind.WarehouseDelivery,
                new Vector3(-16f, BankElevationY, 298f), "Open Memphis Storehouse", new Color(0.32f, 0.80f, 0.45f)));
            RegisterStation(artifacts, SpawnNpcStation(root, catalog?.citizenMaleWorker, "MemphisGarrisonCmdr",
                CityId.Memphis, StationKind.MilitaryPost, new Vector3(16f, BankElevationY, 302f), 270f, "Memphis Garrison Depot", new Color(0.86f, 0.30f, 0.26f)));
        }

        private static void SpawnLivestockYardVisuals(Transform parent, VisualAssetCatalog catalog, Vector3 center)
        {
            PlaceBuilding(parent, catalog?.fenceWood, "YardFenceN", center + new Vector3(0f, 0f, 3.5f), 0f, 1.4f, new Color(0.55f, 0.38f, 0.20f), new Vector3(4f, 1f, 0.3f), false);
            PlaceBuilding(parent, catalog?.fenceWood, "YardFenceS", center + new Vector3(0f, 0f, -3.5f), 0f, 1.4f, new Color(0.55f, 0.38f, 0.20f), new Vector3(4f, 1f, 0.3f), false);
            PlaceBuilding(parent, catalog?.animalOx, "YardOx", center + new Vector3(-1.4f, 0f, -0.8f), 35f, 1.1f, new Color(0.44f, 0.30f, 0.20f), new Vector3(1f, 1f, 1.6f), false);
            PlaceBuilding(parent, catalog?.animalSheep, "YardSheep1", center + new Vector3(1.2f, 0f, 0.6f), -60f, 1.0f, new Color(0.86f, 0.82f, 0.72f), new Vector3(0.8f, 0.8f, 1.1f), false);
            PlaceBuilding(parent, catalog?.animalSheep, "YardSheep2", center + new Vector3(0.4f, 0f, 1.4f), 110f, 1.0f, new Color(0.86f, 0.82f, 0.72f), new Vector3(0.8f, 0.8f, 1.1f), false);
        }

        private static void BuildRiverAndCliffDetails(Transform root, VisualAssetCatalog catalog)
        {
            var env = new GameObject("NileEnvironmentDetails").transform;
            env.SetParent(root, false);

            for (int i = 0; i < 24; i++)
            {
                float z = -155f + i * 21f;
                bool nearPier = Mathf.Abs(z + 125f) < 12f || Mathf.Abs(z - 42f) < 12f || Mathf.Abs(z - 175f) < 12f || Mathf.Abs(z - 315f) < 12f;
                if (!nearPier)
                {
                    PlaceBuilding(env, catalog?.reedClump, $"WestReed_{i}", new Vector3(38.8f, WaterSurfaceY + 0.1f, z), i * 33f, 1.4f, new Color(0.32f, 0.55f, 0.25f), Vector3.one, false);
                }
                PlaceBuilding(env, catalog?.waterlilyA, $"EastLily_{i}", new Vector3(95f + (i % 3) * 1.4f, WaterSurfaceY + 0.05f, z + 6f), i * 51f, 1.4f, new Color(0.34f, 0.62f, 0.30f), Vector3.one, false);
                PlaceBuilding(env, catalog?.palmBend, $"EastPalm_{i}", new Vector3(101.5f, 1.8f, z), i * 71f, 1.6f, new Color(0.28f, 0.52f, 0.22f), Vector3.one, false);
            }

            for (int i = 0; i < 11; i++)
            {
                float z = -150f + i * 48f;
                PlaceBuilding(env, catalog?.cliffLarge, $"EastCliff_{i}", new Vector3(114f, 4.5f, z), 90f, 2.8f, new Color(0.68f, 0.55f, 0.38f), Vector3.one, false);
                PlaceBuilding(env, catalog?.rockSandB, $"WestDune_{i}", new Vector3(-50f, 2.5f, z + 15f), i * 45f, 2.2f, new Color(0.76f, 0.63f, 0.44f), Vector3.one, false);
            }
        }

        private static PlayerCharacterController SpawnPlayer(Transform root, VisualAssetCatalog catalog, ThirdPersonOrbitCamera camCtrl)
        {
            var go = new GameObject("PharaohMerchantPlayer");
            go.transform.SetParent(root, false);
            go.transform.position = PlayerSpawnPos;
            go.transform.rotation = Quaternion.Euler(0f, 42f, 0f);

            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.42f;
            cc.center = new Vector3(0f, 0.9f, 0f);

            GameObject visual;
            if (catalog != null && catalog.citizenMaleLinen != null)
            {
                visual = Object.Instantiate(catalog.citizenMaleLinen, go.transform);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one * 1.15f;
                foreach (var col in visual.GetComponentsInChildren<Collider>(true)) Object.Destroy(col);
                var seatedAnimCtrl = Resources.Load<RuntimeAnimatorController>("MerchantPlayerAnimator");
                var playerAnim = visual.GetComponentInChildren<Animator>();
                if (playerAnim != null && seatedAnimCtrl != null) playerAnim.runtimeAnimatorController = seatedAnimCtrl;
            }
            else
            {
                visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visual.transform.SetParent(go.transform, false);
                visual.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                visual.transform.localScale = new Vector3(0.7f, 1.8f, 0.7f);
                var vc = visual.GetComponent<Collider>();
                if (vc != null) Object.Destroy(vc);
                visual.GetComponent<Renderer>().sharedMaterial = CreateLitMaterial(new Color(0.92f, 0.88f, 0.78f), null, 0.2f);
            }

            var ctrl = go.AddComponent<PlayerCharacterController>();
            ctrl.Initialize(visual, cc, camCtrl, root);
            return ctrl;
        }

        private static OxCartVehicle SpawnOxCart(Transform root, VisualAssetCatalog catalog)
        {
            var go = new GameObject("PharaohOxCart");
            go.transform.SetParent(root, false);
            go.transform.position = CartSpawnPos;
            go.transform.rotation = Quaternion.Euler(0f, 35f, 0f);

            var cc = go.AddComponent<CharacterController>();
            cc.radius = 1.35f;
            cc.height = 2.0f;
            cc.center = new Vector3(0f, 1.0f, 0f);
            cc.stepOffset = 0.55f;
            cc.slopeLimit = 45f;

            var cartRoot = new GameObject("CartBody");
            cartRoot.transform.SetParent(go.transform, false);
            cartRoot.transform.localPosition = new Vector3(0f, 0f, -0.7f);
            if (catalog != null && catalog.cart != null)
            {
                var cGo = Object.Instantiate(catalog.cart, cartRoot.transform);
                foreach (var c in cGo.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
                cGo.transform.localPosition = Vector3.zero;
                cGo.transform.localRotation = Quaternion.identity;
                cGo.transform.localScale = Vector3.one * 2.1f;
            }
            else
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.transform.SetParent(cartRoot.transform, false);
                box.transform.localPosition = new Vector3(0f, 0.6f, 0f);
                box.transform.localScale = new Vector3(1.6f, 0.7f, 2.2f);
                Object.Destroy(box.GetComponent<Collider>());
                box.GetComponent<Renderer>().sharedMaterial = CreateLitMaterial(new Color(0.55f, 0.36f, 0.18f), null, 0.2f);
            }

            BuildShaft(go.transform, new Vector3(-0.42f, 0.68f, 0.9f));
            BuildShaft(go.transform, new Vector3(0.42f, 0.68f, 0.9f));

            Animator oxAnim = null;
            var oxRoot = new GameObject("PullingOx");
            oxRoot.transform.SetParent(go.transform, false);
            oxRoot.transform.localPosition = new Vector3(0f, 0f, 2.15f);
            if (catalog != null && catalog.animalOx != null)
            {
                var oxGo = Object.Instantiate(catalog.animalOx, oxRoot.transform);
                foreach (var c in oxGo.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
                oxGo.transform.localPosition = Vector3.zero;
                oxGo.transform.localRotation = Quaternion.identity;
                oxGo.transform.localScale = Vector3.one * 1.15f;
                oxAnim = oxGo.GetComponentInChildren<Animator>();
            }
            else
            {
                var oxBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
                oxBox.transform.SetParent(oxRoot.transform, false);
                oxBox.transform.localPosition = new Vector3(0f, 0.75f, 0f);
                oxBox.transform.localScale = new Vector3(0.95f, 1.1f, 1.9f);
                Object.Destroy(oxBox.GetComponent<Collider>());
                oxBox.GetComponent<Renderer>().sharedMaterial = CreateLitMaterial(new Color(0.42f, 0.28f, 0.18f), null, 0.2f);
            }

            BuildCartSeatGeometry(go.transform, new Color(0.46f, 0.30f, 0.16f));

            var driverSeat = new GameObject("DriverSeat").transform;
            driverSeat.SetParent(go.transform, false);
            driverSeat.localPosition = new Vector3(0f, 0.44f, 0.44f);
            driverSeat.localRotation = Quaternion.identity;

            var cargoBed = new GameObject("CartCargoBed").transform;
            cargoBed.SetParent(go.transform, false);
            cargoBed.localPosition = new Vector3(0f, 0.58f, -0.95f);

            var penRails = BuildPenRails(cargoBed, "CartLivestockPen", 1.45f, 1.55f, 0.52f);

            var ctrl = go.AddComponent<OxCartVehicle>();
            ctrl.Initialize(cc, oxAnim, driverSeat, cargoBed, penRails, catalog);
            return ctrl;
        }

        private static void BuildCartSeatGeometry(Transform parent, Color woodColor)
        {
            var woodMat = CreateLitMaterial(woodColor, null, 0.18f);
            var bench = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bench.name = "DriverBench";
            bench.transform.SetParent(parent, false);
            bench.transform.localPosition = new Vector3(0f, 0.86f, 0.36f);
            bench.transform.localScale = new Vector3(1.32f, 0.08f, 0.42f);
            Object.Destroy(bench.GetComponent<Collider>());
            bench.GetComponent<Renderer>().sharedMaterial = woodMat;

            var footboard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            footboard.name = "DriverFootboard";
            footboard.transform.SetParent(parent, false);
            footboard.transform.localPosition = new Vector3(0f, 0.44f, 0.68f);
            footboard.transform.localScale = new Vector3(1.26f, 0.06f, 0.34f);
            Object.Destroy(footboard.GetComponent<Collider>());
            footboard.GetComponent<Renderer>().sharedMaterial = woodMat;
        }

        private static NileBoatVehicle SpawnCargoBoat(Transform root, VisualAssetCatalog catalog)
        {
            var go = new GameObject("PharaohNileFelucca");
            go.transform.SetParent(root, false);
            go.transform.position = InitialBoatDockPos;
            go.transform.rotation = Quaternion.identity;

            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            var hullCol = go.AddComponent<BoxCollider>();
            hullCol.isTrigger = false;
            hullCol.center = new Vector3(0f, 0.8f, 0f);
            hullCol.size = new Vector3(3.4f, 1.8f, 8.6f);

            GameObject hull = null;
            if (catalog != null && catalog.nileFelucca != null)
            {
                hull = Object.Instantiate(catalog.nileFelucca, go.transform);
                hull.transform.localScale = Vector3.one * 1.45f;
            }
            else if (catalog != null && catalog.riverBoat != null)
            {
                hull = Object.Instantiate(catalog.riverBoat, go.transform);
                hull.transform.localScale = Vector3.one * 1.45f;
            }

            if (hull != null)
            {
                foreach (var c in hull.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
                hull.transform.localPosition = Vector3.zero;
                hull.transform.localRotation = Quaternion.identity;
            }
            else
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.transform.SetParent(go.transform, false);
                box.transform.localScale = new Vector3(3.2f, 1.0f, 8.2f);
                Object.Destroy(box.GetComponent<Collider>());
                box.GetComponent<Renderer>().sharedMaterial = CreateLitMaterial(new Color(0.48f, 0.32f, 0.18f), null, 0.25f);
            }

            Bounds bounds = ComputeLocalBounds(go.transform);
            float deckY = Mathf.Clamp(bounds.min.y + bounds.size.y * 0.22f, 0.28f, 0.72f);
            float sternZ = Mathf.Clamp(bounds.min.z * 0.45f, -2.5f, -1.25f);

            BuildBoatHelmGeometry(go.transform, deckY, sternZ, new Color(0.44f, 0.28f, 0.15f));

            var captainSeat = new GameObject("CaptainSeat").transform;
            captainSeat.SetParent(go.transform, false);
            captainSeat.localPosition = new Vector3(0f, deckY, sternZ + 0.08f);
            captainSeat.localRotation = Quaternion.identity;

            var deckRoot = new GameObject("BoatCargoDeck").transform;
            deckRoot.SetParent(go.transform, false);
            deckRoot.localPosition = new Vector3(0f, deckY + 0.12f, 0.65f);

            var deckPen = BuildPenRails(deckRoot, "BoatLivestockPen", 1.8f, 1.9f, 0.58f, new Vector3(0f, 0f, 1.75f));

            var ctrl = go.AddComponent<NileBoatVehicle>();
            ctrl.Initialize(captainSeat, deckRoot, deckPen, catalog);
            return ctrl;
        }

        private static GameObject BuildPenRails(Transform parent, string name, float w, float l, float h, Vector3 offset = default)
        {
            var pen = new GameObject(name);
            pen.transform.SetParent(parent, false);
            pen.transform.localPosition = offset;
            var railMat = CreateLitMaterial(new Color(0.45f, 0.30f, 0.15f), null, 0.15f);

            CreateRailBar(pen.transform, new Vector3(0f, h * 0.65f, l * 0.5f), new Vector3(w, 0.08f, 0.08f), railMat);
            CreateRailBar(pen.transform, new Vector3(0f, h * 0.65f, -l * 0.5f), new Vector3(w, 0.08f, 0.08f), railMat);
            CreateRailBar(pen.transform, new Vector3(-w * 0.5f, h * 0.65f, 0f), new Vector3(0.08f, 0.08f, l), railMat);
            CreateRailBar(pen.transform, new Vector3(w * 0.5f, h * 0.65f, 0f), new Vector3(0.08f, 0.08f, l), railMat);
            return pen;
        }

        private static void CreateRailBar(Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.transform.SetParent(parent, false);
            b.transform.localPosition = pos;
            b.transform.localScale = scale;
            Object.Destroy(b.GetComponent<Collider>());
            b.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void BuildBoatHelmGeometry(Transform parent, float deckY, float sternZ, Color woodColor)
        {
            var woodMat = CreateLitMaterial(woodColor, null, 0.18f);
            var bench = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bench.name = "HelmBench";
            bench.transform.SetParent(parent, false);
            bench.transform.localPosition = new Vector3(0f, deckY + 0.44f, sternZ);
            bench.transform.localScale = new Vector3(1.35f, 0.08f, 0.44f);
            Object.Destroy(bench.GetComponent<Collider>());
            bench.GetComponent<Renderer>().sharedMaterial = woodMat;

            var tiller = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tiller.name = "HelmTiller";
            tiller.transform.SetParent(parent, false);
            tiller.transform.localPosition = new Vector3(0.28f, deckY + 0.56f, sternZ + 0.46f);
            tiller.transform.localRotation = Quaternion.Euler(35f, 0f, 0f);
            tiller.transform.localScale = new Vector3(0.08f, 0.78f, 0.08f);
            var tc = tiller.GetComponent<Collider>();
            if (tc != null) Object.Destroy(tc);
            tiller.GetComponent<Renderer>().sharedMaterial = woodMat;
        }

        private static Bounds ComputeLocalBounds(Transform root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            bool hasAny = false;
            Bounds b = new Bounds(Vector3.zero, new Vector3(3.2f, 1.5f, 8.0f));
            foreach (var r in renderers)
            {
                if (r == null) continue;
                Bounds wb = r.bounds;
                Vector3 c = root.InverseTransformPoint(wb.center);
                Bounds t = new Bounds(c, wb.extents * 2f);
                if (!hasAny) { b = t; hasAny = true; }
                else b.Encapsulate(t);
            }
            return b;
        }

        private static void BuildRoadSegment(Transform parent, string name, Vector3 a, Vector3 b, float width, VisualAssetCatalog catalog)
        {
            Vector3 mid = (a + b) * 0.5f;
            float len = Vector3.Distance(a, b) + 2f;
            float angle = Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg;
            var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seg.name = name;
            seg.transform.SetParent(parent, false);
            seg.transform.position = mid;
            seg.transform.rotation = Quaternion.Euler(0f, angle, 0f);
            seg.transform.localScale = new Vector3(width, 0.08f, len);
            Object.Destroy(seg.GetComponent<Collider>());
            seg.GetComponent<MeshRenderer>().sharedMaterial = catalog?.roadStoneMaterial ?? CreateLitMaterial(new Color(0.68f, 0.60f, 0.46f), null, 0.1f);
        }

        private static void BuildPier(Transform root, VisualAssetCatalog catalog, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = center;

            var visual = catalog != null && catalog.dockPlatform != null ? Object.Instantiate(catalog.dockPlatform, go.transform) : null;
            if (visual != null)
            {
                foreach (var c in visual.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
                visual.transform.localPosition = new Vector3(0f, -0.35f, 0f);
                visual.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                visual.transform.localScale = new Vector3(2.8f, 1.8f, 3.2f);
            }
            else
            {
                var deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
                deck.transform.SetParent(go.transform, false);
                deck.transform.localScale = size;
                Object.Destroy(deck.GetComponent<Collider>());
                deck.GetComponent<Renderer>().sharedMaterial = CreateLitMaterial(new Color(0.52f, 0.36f, 0.20f), null, 0.2f);
            }

            var col = go.AddComponent<BoxCollider>();
            col.center = Vector3.zero;
            col.size = size;
        }

        private static void BuildShaft(Transform parent, Vector3 localPos)
        {
            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shaft.name = "YokeShaft";
            shaft.transform.SetParent(parent, false);
            shaft.transform.localPosition = localPos;
            shaft.transform.localScale = new Vector3(0.08f, 0.08f, 2.2f);
            Object.Destroy(shaft.GetComponent<Collider>());
            shaft.GetComponent<Renderer>().sharedMaterial = CreateLitMaterial(new Color(0.45f, 0.30f, 0.16f), null, 0.1f);
        }

        private static void RegisterStation(NileWorldArtifacts artifacts, CityStationInteractable st)
        {
            artifacts.Stations.Add(st);
            artifacts.StationPositions[(st.City, st.Kind)] = st.WorldPosition;
        }

        private static CityStationInteractable SpawnNpcStation(
            Transform root, GameObject prefab, string name, CityId city, StationKind kind,
            Vector3 pos, float yaw, string prompt, Color ringColor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            if (prefab != null)
            {
                var model = Object.Instantiate(prefab, go.transform);
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
                model.transform.localScale = Vector3.one * 1.18f;
            }
            else
            {
                var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cap.transform.SetParent(go.transform, false);
                cap.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                cap.transform.localScale = new Vector3(0.75f, 1.8f, 0.75f);
                var cc = cap.GetComponent<Collider>();
                if (cc != null) Object.Destroy(cc);
                cap.GetComponent<Renderer>().sharedMaterial = CreateLitMaterial(ringColor, null, 0.2f);
            }

            CreateGroundRing(go.transform, ringColor);
            var st = go.AddComponent<CityStationInteractable>();
            st.City = city;
            st.Kind = kind;
            st.PromptLabel = prompt;
            st.CustomRadius = 4.4f;
            return st;
        }

        private static CityStationInteractable SpawnPropStation(
            Transform root, GameObject prefab, CityId city, StationKind kind,
            Vector3 pos, string prompt, Color ringColor)
        {
            var go = new GameObject($"{city}_{kind}");
            go.transform.SetParent(root, false);
            go.transform.position = pos;

            if (prefab != null)
            {
                var p = Object.Instantiate(prefab, go.transform);
                foreach (var c in p.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
                p.transform.localScale = Vector3.one * 1.35f;
            }
            else
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.transform.SetParent(go.transform, false);
                box.transform.localPosition = new Vector3(0f, 0.8f, 0f);
                box.transform.localScale = new Vector3(1.2f, 1.6f, 1.2f);
                Object.Destroy(box.GetComponent<Collider>());
                box.GetComponent<Renderer>().sharedMaterial = CreateLitMaterial(ringColor, null, 0.2f);
            }

            CreateGroundRing(go.transform, ringColor);
            var st = go.AddComponent<CityStationInteractable>();
            st.City = city;
            st.Kind = kind;
            st.PromptLabel = prompt;
            st.CustomRadius = 4.6f;
            return st;
        }

        private static void CreateGroundRing(Transform parent, Color color)
        {
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cube);
            disc.name = "InteractionRing";
            disc.transform.SetParent(parent, false);
            disc.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            disc.transform.localScale = new Vector3(2.3f, 0.06f, 2.3f);
            var dc = disc.GetComponent<Collider>();
            if (dc != null) Object.Destroy(dc);
            disc.GetComponent<Renderer>().sharedMaterial = CreateLitMaterial(color, null, 0.4f);
        }

        private static Transform CreateObjectiveBeacon(Transform root)
        {
            var holder = new GameObject("ObjectiveWaypointBeacon");
            holder.transform.SetParent(root, false);

            var diamond = GameObject.CreatePrimitive(PrimitiveType.Cube);
            diamond.name = "Diamond";
            diamond.transform.SetParent(holder.transform, false);
            diamond.transform.localScale = new Vector3(0.95f, 1.9f, 0.95f);
            diamond.transform.rotation = Quaternion.Euler(45f, 45f, 0f);
            Object.Destroy(diamond.GetComponent<Collider>());
            Material goldMat = CreateLitMaterial(new Color(1.0f, 0.82f, 0.16f), null, 0.75f);
            diamond.GetComponent<Renderer>().sharedMaterial = goldMat;

            var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            beam.name = "LightShaft";
            beam.transform.SetParent(holder.transform, false);
            beam.transform.localPosition = new Vector3(0f, 7.5f, 0f);
            beam.transform.localScale = new Vector3(0.22f, 14.0f, 0.22f);
            Object.Destroy(beam.GetComponent<Collider>());
            beam.GetComponent<Renderer>().sharedMaterial = goldMat;

            return holder.transform;
        }

        private static void SpawnGroundPad(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Color fallbackColor)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            Object.Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat ?? CreateLitMaterial(fallbackColor, null, 0.1f);
        }

        private static void PlaceBuilding(
            Transform parent, GameObject prefab, string name, Vector3 pos,
            float yaw, float scale, Color fallbackColor, Vector3 fallbackBounds, bool addCollider = true)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.position = pos;
            holder.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            if (prefab != null)
            {
                var inst = Object.Instantiate(prefab, holder.transform);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one * scale;
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            }
            else
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.transform.SetParent(holder.transform, false);
                cube.transform.localPosition = new Vector3(0f, fallbackBounds.y * 0.5f, 0f);
                cube.transform.localScale = fallbackBounds;
                Object.Destroy(cube.GetComponent<Collider>());
                cube.GetComponent<Renderer>().sharedMaterial = CreateLitMaterial(fallbackColor, null, 0.15f);
            }

            if (addCollider)
            {
                var col = holder.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, fallbackBounds.y * 0.5f, 0f);
                col.size = fallbackBounds;
            }
        }

        internal static Material CreateLitMaterial(Color color, Texture2D tex, float smoothness)
        {
            Shader shader = Shader.Find("Custom/MobileCivilizationLit")
                            ?? Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                            ?? Shader.Find("Sprites/Default")
                            ?? Shader.Find("Standard");

            Material mat = shader != null
                ? new Material(shader)
                : new Material(VisualAssetCatalog.Instance.sandstoneMaterial);

            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (tex != null)
            {
                mat.mainTexture = tex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            return mat;
        }
    }
}
