using System.Collections.Generic;
using UnityEngine;

namespace ToiletCity
{
    /// <summary>
    /// Generates the same seeded city on every peer. Buildings are visual local
    /// objects, while NetworkGameManager replicates their authoritative health.
    /// This avoids requiring dozens of scene prefabs and makes late joins reliable.
    /// </summary>
    public sealed class CityGenerator : MonoBehaviour
    {
        public static CityGenerator Instance { get; private set; }

        private const int CitySeed = 271828;
        private const int BlocksPerAxis = 4;
        private const float BlockSpacing = 32f;
        private static readonly Vector3 ArenaCenter = new Vector3(16f, 0f, 16f);

        private readonly List<DestructibleBuilding> _buildings = new List<DestructibleBuilding>();
        private readonly List<Vector3> _spawnPoints = new List<Vector3>();

        public IReadOnlyList<DestructibleBuilding> Buildings => _buildings;
        public IReadOnlyList<Vector3> SpawnPoints => _spawnPoints;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void Start()
        {
            Generate();
        }

        public void Generate()
        {
            if (_buildings.Count > 0)
            {
                return;
            }

            System.Random random = new System.Random(CitySeed);
            CreateEnvironment();

            float firstBlock = -(BlocksPerAxis - 1) * BlockSpacing * 0.5f;
            int buildingId = 0;

            for (int blockX = 0; blockX < BlocksPerAxis; blockX++)
            {
                for (int blockZ = 0; blockZ < BlocksPerAxis; blockZ++)
                {
                    Vector3 blockCenter = new Vector3(
                        firstBlock + blockX * BlockSpacing,
                        0f,
                        firstBlock + blockZ * BlockSpacing);

                    CreateSidewalk(blockCenter);

                    // Leave one central block as an open arena / spawn plaza.
                    if (Vector3.Distance(blockCenter, ArenaCenter) < 0.1f)
                    {
                        CreateCentralPlaza(blockCenter);
                        continue;
                    }

                    for (int lot = 0; lot < 4; lot++)
                    {
                        float offsetX = (lot & 1) == 0 ? -7f : 7f;
                        float offsetZ = (lot & 2) == 0 ? -7f : 7f;
                        Vector3 position = blockCenter + new Vector3(
                            offsetX + RandomRange(random, -0.7f, 0.7f),
                            0f,
                            offsetZ + RandomRange(random, -0.7f, 0.7f));

                        float width = RandomRange(random, 9f, 12f);
                        float depth = RandomRange(random, 9f, 12f);
                        float height = RandomRange(random, 8f, 28f);

                        CreateBuilding(buildingId, position, new Vector3(width, height, depth), buildingId);
                        buildingId++;
                    }
                }
            }

            _spawnPoints.Add(ArenaCenter + new Vector3(0f, 0.40f, 0f));
            _spawnPoints.Add(ArenaCenter + new Vector3(-10f, 0.40f, -10f));
            _spawnPoints.Add(ArenaCenter + new Vector3(10f, 0.40f, 10f));
            _spawnPoints.Add(ArenaCenter + new Vector3(10f, 0.40f, -10f));
            _spawnPoints.Add(ArenaCenter + new Vector3(-10f, 0.40f, 10f));
            _spawnPoints.Add(ArenaCenter + new Vector3(0f, 0.40f, 18f));
            _spawnPoints.Add(ArenaCenter + new Vector3(18f, 0.40f, 0f));
            _spawnPoints.Add(ArenaCenter + new Vector3(0f, 0.40f, -18f));
            _spawnPoints.Add(ArenaCenter + new Vector3(-18f, 0.40f, 0f));

            CreateStreetLights();
            CreateBoundaryWalls();

            GameEvents.ShowNotice($"Город готов: {_buildings.Count} разрушаемых зданий");
        }

        public DestructibleBuilding GetBuilding(int id)
        {
            if (id < 0 || id >= _buildings.Count)
            {
                return null;
            }

            return _buildings[id];
        }

        public Vector3 GetSpawnPoint(int index = 0)
        {
            if (_spawnPoints.Count == 0)
            {
                return new Vector3(0f, 0.40f, 0f);
            }

            return _spawnPoints[Mathf.Abs(index) % _spawnPoints.Count];
        }

        private void CreateEnvironment()
        {
            Material grassMaterial = PrimitiveFactory.CreateMaterial(new Color(0.23f, 0.31f, 0.25f), 0.02f);
            Material roadMaterial = PrimitiveFactory.CreateMaterial(new Color(0.12f, 0.13f, 0.15f), 0.1f);
            Material lineMaterial = PrimitiveFactory.CreateMaterial(new Color(0.83f, 0.78f, 0.48f), 0.1f);
            Material sidewalkMaterial = PrimitiveFactory.CreateMaterial(new Color(0.48f, 0.49f, 0.48f), 0.05f);

            PrimitiveFactory.CreateCube("Ground", new Vector3(0f, -0.5f, 0f), new Vector3(190f, 1f, 190f), grassMaterial, transform, true);

            float roadStart = -80f;
            float roadLength = 160f;
            for (int i = 0; i <= BlocksPerAxis; i++)
            {
                float coordinate = -BlocksPerAxis * BlockSpacing * 0.5f + i * BlockSpacing;
                PrimitiveFactory.CreateCube(
                    "RoadVertical",
                    new Vector3(coordinate, 0.015f, 0f),
                    new Vector3(9f, 0.05f, roadLength),
                    roadMaterial,
                    transform,
                    true);
                PrimitiveFactory.CreateCube(
                    "RoadHorizontal",
                    new Vector3(0f, 0.02f, coordinate),
                    new Vector3(roadLength, 0.05f, 9f),
                    roadMaterial,
                    transform,
                    true);

                // Dashed centre lines.
                for (int dash = -7; dash <= 7; dash++)
                {
                    float dashCoordinate = dash * 10f;
                    if (Mathf.Abs(dashCoordinate - coordinate) < 6f)
                    {
                        continue;
                    }

                    PrimitiveFactory.CreateCube(
                        "RoadDashVertical",
                        new Vector3(coordinate, 0.05f, dashCoordinate),
                        new Vector3(0.18f, 0.02f, 4f),
                        lineMaterial,
                        transform);
                    PrimitiveFactory.CreateCube(
                        "RoadDashHorizontal",
                        new Vector3(dashCoordinate, 0.055f, coordinate),
                        new Vector3(4f, 0.02f, 0.18f),
                        lineMaterial,
                        transform);
                }
            }

            // Reuse the same material through a field for sidewalks.
            _sidewalkMaterial = sidewalkMaterial;

            var sunLight = new GameObject("Sun").AddComponent<Light>();
            sunLight.type = LightType.Directional;
            sunLight.intensity = 1.15f;
            sunLight.color = new Color(1f, 0.93f, 0.8f);
            sunLight.transform.SetParent(transform, false);
            sunLight.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            sunLight.shadows = LightShadows.Soft;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.52f, 0.58f, 0.68f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.63f, 0.70f, 0.77f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 75f;
            RenderSettings.fogEndDistance = 190f;
        }

        private Material _sidewalkMaterial;

        private void CreateSidewalk(Vector3 blockCenter)
        {
            PrimitiveFactory.CreateCube(
                "Sidewalk",
                blockCenter + new Vector3(0f, 0.08f, 0f),
                new Vector3(27f, 0.18f, 27f),
                _sidewalkMaterial,
                transform,
                true);
        }

        private void CreateCentralPlaza(Vector3 center)
        {
            Material plazaMaterial = PrimitiveFactory.CreateMaterial(new Color(0.38f, 0.40f, 0.43f), 0.08f);
            PrimitiveFactory.CreateCube(
                "ArenaPlaza",
                center + new Vector3(0f, 0.2f, 0f),
                new Vector3(22f, 0.25f, 22f),
                plazaMaterial,
                transform,
                true);

            Material ringMaterial = PrimitiveFactory.CreateMaterial(new Color(0.92f, 0.55f, 0.10f), 0.25f);
            GameObject ring = PrimitiveFactory.CreateCylinder("ArenaRing", center + new Vector3(0f, 0.36f, 0f), 5f, 0.05f, ringMaterial, transform);
            ring.GetComponent<Renderer>().sharedMaterial = ringMaterial;
        }

        private void CreateBuilding(int id, Vector3 position, Vector3 size, int paletteIndex)
        {
            GameObject buildingObject = new GameObject($"BuildingRoot_{id:000}");
            buildingObject.transform.SetParent(transform, false);
            buildingObject.transform.position = position;
            buildingObject.layer = 0;
            DestructibleBuilding building = buildingObject.AddComponent<DestructibleBuilding>();
            building.Initialize(id, position, size, paletteIndex);
            _buildings.Add(building);
        }

        private void CreateStreetLights()
        {
            Material poleMaterial = PrimitiveFactory.CreateMaterial(new Color(0.16f, 0.18f, 0.20f), 0.5f);
            Material lampMaterial = PrimitiveFactory.CreateMaterial(new Color(1f, 0.86f, 0.54f), 0.2f);
            lampMaterial.EnableKeyword("_EMISSION");
            lampMaterial.SetColor("_EmissionColor", new Color(1f, 0.65f, 0.25f) * 0.65f);

            for (int x = -1; x <= BlocksPerAxis; x++)
            {
                for (int z = 0; z < BlocksPerAxis; z++)
                {
                    float coordinateX = -64f + x * 32f + 5.5f;
                    float coordinateZ = -48f + z * 32f;
                    GameObject pole = PrimitiveFactory.CreateCylinder(
                        "StreetLightPole",
                        new Vector3(coordinateX, 2.4f, coordinateZ),
                        0.10f,
                        4.8f,
                        poleMaterial,
                        transform);
                    pole.GetComponent<Renderer>().sharedMaterial = poleMaterial;
                    PrimitiveFactory.CreateCube(
                        "StreetLightHead",
                        new Vector3(coordinateX - 0.6f, 4.75f, coordinateZ),
                        new Vector3(1.3f, 0.18f, 0.42f),
                        lampMaterial,
                        transform);
                }
            }
        }

        private void CreateBoundaryWalls()
        {
            Material wallMaterial = PrimitiveFactory.CreateMaterial(new Color(0.22f, 0.25f, 0.28f), 0.05f);
            float half = GameRules.CityHalfExtents.x + 2f;
            PrimitiveFactory.CreateCube("BoundaryNorth", new Vector3(0f, 2f, half), new Vector3(half * 2f, 4f, 2f), wallMaterial, transform, true);
            PrimitiveFactory.CreateCube("BoundarySouth", new Vector3(0f, 2f, -half), new Vector3(half * 2f, 4f, 2f), wallMaterial, transform, true);
            PrimitiveFactory.CreateCube("BoundaryEast", new Vector3(half, 2f, 0f), new Vector3(2f, 4f, half * 2f), wallMaterial, transform, true);
            PrimitiveFactory.CreateCube("BoundaryWest", new Vector3(-half, 2f, 0f), new Vector3(2f, 4f, half * 2f), wallMaterial, transform, true);
        }

        private static float RandomRange(System.Random random, float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }
    }
}
