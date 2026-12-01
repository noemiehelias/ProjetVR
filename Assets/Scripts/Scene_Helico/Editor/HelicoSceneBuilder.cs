using System.Collections.Generic;
using System.Linq;
using Oculus.Interaction;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Génère la scène hélicoptère dans Assets/Scenes/SceneHelico.unity :
//   - une ville en grille (rues, trottoirs, bâtiments Kenney, parcs, lampadaires),
//   - des voitures qui circulent, la campagne et une ligne d'horizon autour,
//   - un héliport de départ,
//   - un cockpit d'hélicoptère attaché au Camera Rig + le script de vol.
// Menu : Outils > Hélico > Générer la scène hélicoptère.
// Relançable sans risque : la ville et le cockpit générés précédemment sont remplacés.
public static class HelicoSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/SceneHelico.unity";
    private const string CommercialDir = "Assets/Models/Scene_Helico/Kenney_CityCommercial";
    private const string RoadsDir = "Assets/Models/Scene_Helico/Kenney_CityRoads";
    private const string NatureDir = "Assets/Models/FBX- nature";
    private const string GroundMaterialsDir = "Assets/YughuesFreeGroundMaterials/Materials";
    private const string MaterialsDir = "Assets/Materials/Scene_Helico";
    private const string PrefabsDir = "Assets/Prefabs/Scene_Helico";

    private const string CityRootName = "Ville";
    private const string CockpitName = "Cockpit_Helico";

    // --- Fusée et transition vers la scène suivante ---
    private const string SpaceKitDir = "Assets/Models/Scene_Helico/Kenney_SpaceKit";
    private const string RocketRootName = "Fusee_Toit";
    private const string TransitionName = "Transition_To_Fusee";   // même convention que les autres scènes
    private const string NextSceneName = "SceneFusee";
    private const float RocketScale = 4f;          // pièces Kenney de 1 m de large -> fusée d'environ 20 m
    private const float RocketZoneMargin = 10f;    // la transition se déclenche à moins de 10 m de la fusée
    private const float BeamWidth = 8f;            // faisceau lumineux au-dessus de la fusée
    private const float BeamHeight = 400f;
    private static readonly Color BeamColor = new Color(1f, 0.78f, 0.4f, 1f);

    // Pièces empilées de bas en haut (hauteur de pose en unités Kenney, avant mise à l'échelle).
    private static readonly (string model, float y)[] RocketStack =
    {
        ("rocket_baseA", 0f), ("rocket_finsA", 1f), ("rocket_fuelB", 1.7f),
        ("rocket_sidesA", 2.7f), ("rocket_fuelA", 3.7f), ("rocket_topA", 4.2f)
    };

    // --- Paramètres de la ville ---
    private const int BlocksX = 8;
    private const int BlocksZ = 8;
    private const int BlockCells = 4;
    private const float CellSize = 14f;       // largeur d'une rue (tuile de route Kenney de 1 m mise à l'échelle)
    private const int Seed = 2026;
    private const int CarCount = 50;

    // Orientation des modèles Kenney (vérifiée sur les captures).
    private const bool StraightRoadAlongZ = true;
    private static readonly Vector3 TClosedSide = Vector3.back;                    // côté fermé du T sans rotation
    private static readonly Vector3 BendOpenBisector = new Vector3(1f, 0f, 1f);    // entre les deux sorties du virage

    // Carrefours de bord d'où partent les routes de campagne (indices de rue).
    private static readonly int[] OutgoingIndices = { 2, 6 };

    private static readonly Vector2Int HeliportBlock = new Vector2Int(3, 0);
    private static readonly Vector2Int PondParkBlock = new Vector2Int(5, 5);
    private static readonly Vector2Int[] ParkBlocks =
    {
        new Vector2Int(5, 5), new Vector2Int(1, 2), new Vector2Int(6, 1), new Vector2Int(1, 6), new Vector2Int(6, 7)
    };

    private static readonly string[] ResidentialModels =
        { "building-a", "building-b", "building-c", "building-d", "building-e", "building-f", "building-g", "building-h" };
    private static readonly string[] MidtownModels =
        { "building-i", "building-j", "building-k", "building-l", "building-m", "building-n", "building-f", "building-g" };
    private static readonly string[] DowntownModels =
        { "building-skyscraper-a", "building-skyscraper-b", "building-skyscraper-c", "building-skyscraper-d", "building-skyscraper-e", "building-m" };
    private static readonly string[] LowDetailModels =
    {
        "low-detail-building-a", "low-detail-building-b", "low-detail-building-c", "low-detail-building-d",
        "low-detail-building-e", "low-detail-building-f", "low-detail-building-g", "low-detail-building-h",
        "low-detail-building-i", "low-detail-building-j", "low-detail-building-k", "low-detail-building-l",
        "low-detail-building-m"
    };
    private static readonly string[] TreeModels =
    {
        "CommonTree_1", "CommonTree_2", "CommonTree_3", "CommonTree_4", "CommonTree_5",
        "BirchTree_1", "BirchTree_2", "BirchTree_3", "PineTree_1", "PineTree_2", "PineTree_3"
    };
    private static readonly string[] BushModels = { "Bush_1", "Bush_2", "BushBerries_1" };

    private static System.Random random;
    private static Shader litShader;
    private static readonly Dictionary<string, GameObject> ModelCache = new Dictionary<string, GameObject>();
    private static readonly List<Object> OwnAssets = new List<Object>();
    private static int triangleCount;

    // Matériaux partagés (un seul matériau par kit = regroupement des draw calls sur Quest).
    private static Material matBuildings, matRoads, matGround, matPark, matWater;
    private static Material matHeliport, matMarkWhite, matMarkYellow;
    private static Material matBody, matInterior, matBlades, matMetal, matScreen;
    private static Material matCarGlass, matCarWheel;
    private static Material[] matCarColors;

    [MenuItem("Outils/Hélico/Générer la scène hélicoptère")]
    public static void GenerateFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }
        Generate();
    }

    // Point d'entrée en ligne de commande (-batchmode -executeMethod HelicoSceneBuilder.Generate).
    public static void Generate()
    {
        random = new System.Random(Seed);
        litShader = Shader.Find("Universal Render Pipeline/Lit");
        ModelCache.Clear();
        OwnAssets.Clear();
        triangleCount = 0;

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        EnsureFolder(MaterialsDir);
        EnsureFolder(PrefabsDir);
        ConfigureKenneyTextures();
        CreateMaterials();

        // Supprimer l'ancienne génération.
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == CityRootName)
            {
                Object.DestroyImmediate(root);
            }
        }

        GameObject city = new GameObject(CityRootName);
        CityLayout layout = new GameObject("Grille").AddComponent<CityLayout>();
        layout.transform.SetParent(city.transform);
        layout.Configure(BlocksX, BlocksZ, CellSize, BlockCells);
        layout.transform.position = new Vector3(-BlocksX * layout.Period * 0.5f, 0f, -BlocksZ * layout.Period * 0.5f);

        var stats = new System.Text.StringBuilder();
        void Measure(string label, System.Action build)
        {
            int before = triangleCount;
            build();
            stats.Append($" {label}={(triangleCount - before) / 1000}k");
        }

        BuildGround(city.transform);
        Measure("routes", () => BuildRoads(city.transform, layout));
        Measure("ilots", () => BuildBlocks(city.transform, layout));
        Measure("lampadaires", () => BuildStreetLights(city.transform, layout));
        Measure("campagne", () => BuildCountryside(city.transform, layout));
        Vector3 startPosition = Vector3.zero;
        Quaternion startRotation = Quaternion.identity;
        Measure("heliport", () => startPosition = BuildHeliport(city.transform, layout, out startRotation));
        BuildTraffic(city.transform, layout);
        Debug.Log("HelicoSceneBuilder : triangles (LOD0) par partie :" + stats);

        SetupRig(layout, startPosition, startRotation);
        SetupRocketTransition();
        SetupLighting();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        // On n'enregistre que nos propres matériaux : AssetDatabase.SaveAssets() réécrirait aussi
        // des matériaux partagés (mis à jour automatiquement par URP), source de conflits git.
        foreach (Object asset in OwnAssets)
        {
            AssetDatabase.SaveAssetIfDirty(asset);
        }

        Debug.Log($"HelicoSceneBuilder : scène générée ({city.GetComponentsInChildren<Transform>().Length} objets, ~{triangleCount / 1000}k triangles).");
    }

    // ------------------------------------------------------------------ Ville

    private static void BuildGround(Transform parent)
    {
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "Sol";
        ground.transform.SetParent(parent);
        ground.transform.localPosition = new Vector3(0f, -0.5f, 0f);
        ground.transform.localScale = new Vector3(8000f, 1f, 8000f);
        ground.GetComponent<MeshRenderer>().sharedMaterial = matGround;
        MarkStatic(ground);
    }

    private static void BuildRoads(Transform parent, CityLayout layout)
    {
        Transform roads = NewGroup("Routes", parent);
        float period = layout.Period;
        float segmentLength = period - CellSize;

        // Carrefours : en croix à l'intérieur (et là où une route sort de la ville),
        // en T sur les bords, virages dans les coins.
        Vector3 tileScale = new Vector3(CellSize, CellSize, CellSize);
        for (int i = 0; i <= BlocksX; i++)
        {
            for (int j = 0; j <= BlocksZ; j++)
            {
                Vector3 position = layout.NodePosition(i, j);
                bool edgeX = i == 0 || i == BlocksX;
                bool edgeZ = j == 0 || j == BlocksZ;
                string name = $"Carrefour_{i}_{j}";

                if (edgeX && edgeZ)
                {
                    Vector3 open = new Vector3(i == 0 ? 1f : -1f, 0f, j == 0 ? 1f : -1f);
                    PlaceModel(RoadsDir, "road-bend", roads, position, YawBetween(BendOpenBisector, open), tileScale, matRoads, name);
                }
                else if (edgeZ && !OutgoingIndices.Contains(i))
                {
                    Vector3 closed = new Vector3(0f, 0f, j == 0 ? -1f : 1f);
                    PlaceModel(RoadsDir, "road-intersection-line", roads, position, YawBetween(TClosedSide, closed), tileScale, matRoads, name);
                }
                else if (edgeX && !OutgoingIndices.Contains(j))
                {
                    Vector3 closed = new Vector3(i == 0 ? -1f : 1f, 0f, 0f);
                    PlaceModel(RoadsDir, "road-intersection-line", roads, position, YawBetween(TClosedSide, closed), tileScale, matRoads, name);
                }
                else
                {
                    PlaceModel(RoadsDir, "road-crossroad-line", roads, position, 0f, tileScale, matRoads, name);
                }
            }
        }

        // Tronçons entre les carrefours.
        for (int j = 0; j <= BlocksZ; j++)
        {
            for (int i = 0; i < BlocksX; i++)
            {
                Vector3 center = layout.NodePosition(i, j) + new Vector3(period * 0.5f, 0f, 0f);
                PlaceStraightRoad(roads, center, alongX: true, segmentLength, $"Rue_EO_{i}_{j}");
            }
        }
        for (int i = 0; i <= BlocksX; i++)
        {
            for (int j = 0; j < BlocksZ; j++)
            {
                Vector3 center = layout.NodePosition(i, j) + new Vector3(0f, 0f, period * 0.5f);
                PlaceStraightRoad(roads, center, alongX: false, segmentLength, $"Rue_NS_{i}_{j}");
            }
        }

        // Quelques routes sortent de la ville et se perdent dans le brouillard (un seul long tronçon chacune).
        const float outgoingLength = 1400f;
        float offset = CellSize * 0.5f + outgoingLength * 0.5f;
        foreach (int k in OutgoingIndices)
        {
            PlaceStraightRoad(roads, layout.NodePosition(k, 0) - new Vector3(0f, 0f, offset), false, outgoingLength, $"Sortie_S_{k}");
            PlaceStraightRoad(roads, layout.NodePosition(k, BlocksZ) + new Vector3(0f, 0f, offset), false, outgoingLength, $"Sortie_N_{k}");
            PlaceStraightRoad(roads, layout.NodePosition(0, k) - new Vector3(offset, 0f, 0f), true, outgoingLength, $"Sortie_O_{k}");
            PlaceStraightRoad(roads, layout.NodePosition(BlocksX, k) + new Vector3(offset, 0f, 0f), true, outgoingLength, $"Sortie_E_{k}");
        }
    }

    // Angle (autour de Y) qui amène la direction "from" du modèle sur la direction "to".
    private static float YawBetween(Vector3 from, Vector3 to)
    {
        return Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg - Mathf.Atan2(from.x, from.z) * Mathf.Rad2Deg;
    }

    private static void PlaceStraightRoad(Transform parent, Vector3 center, bool alongX, float length, string name)
    {
        // Le modèle est étiré dans le sens de la route.
        bool rotate = alongX == StraightRoadAlongZ;
        float yaw = rotate ? 90f : 0f;
        Vector3 scale = StraightRoadAlongZ
            ? new Vector3(CellSize, CellSize, length)
            : new Vector3(length, CellSize, CellSize);
        PlaceModel(RoadsDir, "road-straight", parent, center, yaw, scale, matRoads, name);
    }

    private static void BuildBlocks(Transform parent, CityLayout layout)
    {
        Transform sidewalks = NewGroup("Trottoirs", parent);
        Transform buildings = NewGroup("Batiments", parent);
        Transform parks = NewGroup("Parcs", parent);
        Vector2 cityCenter = new Vector2(BlocksX * 0.5f, BlocksZ * 0.5f);

        for (int bx = 0; bx < BlocksX; bx++)
        {
            for (int bz = 0; bz < BlocksZ; bz++)
            {
                Vector2Int block = new Vector2Int(bx, bz);
                if (block == HeliportBlock)
                {
                    continue;
                }
                if (ParkBlocks.Contains(block))
                {
                    BuildPark(parks, layout, block, block == PondParkBlock);
                    continue;
                }

                PlaceModel(RoadsDir, "tile-low", sidewalks, layout.BlockCenter(bx, bz), 0f,
                    new Vector3(layout.BlockInnerSize, CellSize, layout.BlockInnerSize), matRoads, $"Trottoir_{bx}_{bz}");

                float distance = Vector2.Distance(new Vector2(bx + 0.5f, bz + 0.5f), cityCenter);
                BuildBlockBuildings(buildings, layout, bx, bz, distance);
            }
        }
    }

    private static void BuildBlockBuildings(Transform parent, CityLayout layout, int bx, int bz, float distanceToCenter)
    {
        float lotSize = layout.BlockInnerSize * 0.5f;
        Vector3 blockMin = layout.BlockMin(bx, bz);

        for (int lx = 0; lx < 2; lx++)
        {
            for (int lz = 0; lz < 2; lz++)
            {
                string[] pool;
                float footprint;
                float heightBoost = 1f;
                if (distanceToCenter < 1.6f)
                {
                    pool = DowntownModels;
                    footprint = 22f;
                    heightBoost = Range(1f, 1.2f);
                }
                else if (distanceToCenter < 2.9f)
                {
                    pool = MidtownModels;
                    footprint = 22f;
                }
                else
                {
                    pool = ResidentialModels;
                    footprint = 20f;
                }

                Vector3 lotCenter = blockMin + new Vector3((lx + 0.5f) * lotSize, 0.28f, (lz + 0.5f) * lotSize);

                // La façade donne sur une des deux rues qui bordent ce lot.
                Vector3 outward = random.NextDouble() < 0.5
                    ? new Vector3(lx == 0 ? -1f : 1f, 0f, 0f)
                    : new Vector3(0f, 0f, lz == 0 ? -1f : 1f);

                string model = pool[random.Next(pool.Length)];
                PlaceBuilding(parent, model, lotCenter, outward, footprint, heightBoost, $"Batiment_{bx}_{bz}_{lx}{lz}");
            }
        }
    }

    private static void PlaceBuilding(Transform parent, string modelName, Vector3 position, Vector3 facing,
        float footprint, float heightBoost, string name)
    {
        GameObject asset = LoadModel(CommercialDir, modelName);
        if (asset == null)
        {
            return;
        }

        GameObject root = new GameObject(name);
        root.transform.SetParent(parent);
        root.transform.position = position;

        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(asset, root.transform);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        Bounds raw = GetBounds(model);
        float scale = Mathf.Clamp(footprint / Mathf.Max(raw.size.x, raw.size.z), 8f, 26f) * heightBoost;
        model.transform.localScale = Vector3.one * scale;
        SetMaterial(model, matBuildings);
        Bounds bounds = GetBounds(model);
        Vector3 localCenter = bounds.center - position;

        // Version simplifiée pour les bâtiments lointains (LOD).
        GameObject lowAsset = LoadModel(CommercialDir, LowDetailModels[random.Next(LowDetailModels.Length)]);
        GameObject low = (GameObject)PrefabUtility.InstantiatePrefab(lowAsset, root.transform);
        low.name = "LOD_Lointain";
        low.transform.localPosition = Vector3.zero;
        low.transform.localRotation = Quaternion.identity;
        Bounds lowRaw = GetBounds(low);
        low.transform.localScale = new Vector3(
            bounds.size.x / lowRaw.size.x, bounds.size.y / lowRaw.size.y, bounds.size.z / lowRaw.size.z);
        low.transform.localPosition = new Vector3(localCenter.x, 0f, localCenter.z);
        SetMaterial(low, matBuildings);

        LODGroup lodGroup = root.AddComponent<LODGroup>();
        lodGroup.SetLODs(new[]
        {
            new LOD(0.035f, model.GetComponentsInChildren<Renderer>()),
            new LOD(0.003f, low.GetComponentsInChildren<Renderer>())
        });
        lodGroup.RecalculateBounds();

        BoxCollider box = root.AddComponent<BoxCollider>();
        box.center = localCenter;
        box.size = bounds.size;

        root.transform.rotation = Quaternion.LookRotation(facing);
        MarkStatic(root);
        CountTriangles(model);
    }

    private static void BuildPark(Transform parent, CityLayout layout, Vector2Int block, bool withPond)
    {
        Transform park = NewGroup($"Parc_{block.x}_{block.y}", parent);
        Vector3 center = layout.BlockCenter(block.x, block.y);
        float size = layout.BlockInnerSize;

        GameObject lawn = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lawn.name = "Pelouse";
        lawn.transform.SetParent(park);
        lawn.transform.position = center + new Vector3(0f, 0.15f, 0f);
        lawn.transform.localScale = new Vector3(size, 0.3f, size);
        lawn.GetComponent<MeshRenderer>().sharedMaterial = matPark;
        MarkStatic(lawn);

        var occupied = new List<Vector3>();
        Vector3 pondCenter = center + new Vector3(4f, 0.32f, -3f);
        if (withPond)
        {
            GameObject pond = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pond.name = "Etang";
            Object.DestroyImmediate(pond.GetComponent<Collider>());
            pond.transform.SetParent(park);
            pond.transform.position = pondCenter;
            pond.transform.localScale = new Vector3(22f, 0.02f, 16f);
            pond.GetComponent<MeshRenderer>().sharedMaterial = matWater;
            MarkStatic(pond);
        }

        ScatterTrees(park, center, size * 0.5f - 4f, withPond ? 16 : 22, 7f, occupied, pondCenter, withPond ? 14f : 0f);
    }

    // Plante des arbres au hasard dans un carré, espacés d'au moins "spacing",
    // en évitant un disque d'exclusion (étang, héliport...).
    private static void ScatterTrees(Transform parent, Vector3 center, float halfExtent, int count, float spacing,
        List<Vector3> occupied, Vector3 exclusionCenter = default, float exclusionRadius = 0f)
    {
        int placed = 0;
        for (int attempt = 0; attempt < count * 12 && placed < count; attempt++)
        {
            Vector3 p = center + new Vector3(Range(-halfExtent, halfExtent), 0.3f, Range(-halfExtent, halfExtent));
            if (exclusionRadius > 0f && FlatDistance(p, exclusionCenter) < exclusionRadius)
            {
                continue;
            }
            if (occupied.Any(o => FlatDistance(o, p) < spacing))
            {
                continue;
            }
            occupied.Add(p);
            bool bush = random.NextDouble() < 0.2;
            PlaceTree(parent, p, bush);
            placed++;
        }
    }

    private static void PlaceTree(Transform parent, Vector3 position, bool bush)
    {
        string[] pool = bush ? BushModels : TreeModels;
        GameObject asset = LoadModel(NatureDir, pool[random.Next(pool.Length)]);
        if (asset == null)
        {
            return;
        }

        // On garde la rotation d'import du modèle (certains FBX sont tournés pour être debout).
        GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        Quaternion importRotation = tree.transform.rotation;
        Vector3 importScale = tree.transform.localScale;
        tree.transform.position = position;
        Bounds raw = GetBounds(tree);
        float targetHeight = bush ? Range(2f, 3.5f) : Range(8f, 14f);
        tree.transform.localScale = importScale * (targetHeight / Mathf.Max(0.01f, raw.size.y));
        Bounds bounds = GetBounds(tree);

        if (!bush)
        {
            BoxCollider box = tree.AddComponent<BoxCollider>();
            Vector3 localSize = tree.transform.InverseTransformVector(new Vector3(bounds.size.x * 0.8f, bounds.size.y, bounds.size.z * 0.8f));
            box.center = tree.transform.InverseTransformPoint(bounds.center);
            box.size = new Vector3(Mathf.Abs(localSize.x), Mathf.Abs(localSize.y), Mathf.Abs(localSize.z));
        }

        tree.transform.rotation = Quaternion.Euler(0f, Range(0f, 360f), 0f) * importRotation;
        MarkStatic(tree);
        CountTriangles(tree);
    }

    private static void BuildStreetLights(Transform parent, CityLayout layout)
    {
        Transform lights = NewGroup("Lampadaires", parent);
        float period = layout.Period;
        float lateral = CellSize * 0.44f;

        for (int j = 0; j <= BlocksZ; j++)
        {
            for (int i = 0; i < BlocksX; i++)
            {
                float side = (i + j) % 2 == 0 ? 1f : -1f;
                Vector3 p = layout.NodePosition(i, j) + new Vector3(period * 0.5f, 0.28f, side * lateral);
                PlaceStreetLight(lights, p, new Vector3(0f, 0f, -side));
            }
        }
        for (int i = 0; i <= BlocksX; i++)
        {
            for (int j = 0; j < BlocksZ; j++)
            {
                float side = (i + j) % 2 == 0 ? 1f : -1f;
                Vector3 p = layout.NodePosition(i, j) + new Vector3(side * lateral, 0.28f, period * 0.5f);
                PlaceStreetLight(lights, p, new Vector3(-side, 0f, 0f));
            }
        }
    }

    private static void PlaceStreetLight(Transform parent, Vector3 position, Vector3 towardRoad)
    {
        // Le bras du lampadaire Kenney est orienté vers -Z.
        PlaceModel(RoadsDir, "light-square", parent, position, 0f, Vector3.one * CellSize, matRoads, "Lampadaire")
            .transform.rotation = Quaternion.LookRotation(-towardRoad);
    }

    private static void BuildCountryside(Transform parent, CityLayout layout)
    {
        Transform countryside = NewGroup("Campagne", parent);
        Transform skyline = NewGroup("Horizon", parent);
        Bounds cityBounds = layout.GroundBounds;
        float half = Mathf.Max(cityBounds.extents.x, cityBounds.extents.z);

        // Bosquets d'arbres autour de la ville.
        var occupied = new List<Vector3>();
        for (int cluster = 0; cluster < 26; cluster++)
        {
            Vector3 c = RandomPointInRing(half + 30f, half + 320f);
            if (IsOnOutgoingRoad(layout, c, 25f))
            {
                continue;
            }
            ScatterTrees(countryside, c, 18f, random.Next(4, 9), 8f, occupied);
        }

        // Villes voisines au loin, dans le brouillard (bâtiments simplifiés regroupés).
        for (int town = 0; town < 7; town++)
        {
            float angle = (town / 7f + Range(-0.04f, 0.04f)) * Mathf.PI * 2f;
            float distance = Range(half + 650f, half + 1000f);
            Vector3 townCenter = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            int count = random.Next(10, 18);
            for (int n = 0; n < count; n++)
            {
                Vector3 p = townCenter + new Vector3(Range(-90f, 90f), 0f, Range(-90f, 90f));
                if (IsOnOutgoingRoad(layout, p, 20f))
                {
                    continue;
                }
                float s = Range(20f, 30f);
                PlaceModel(CommercialDir, LowDetailModels[random.Next(LowDetailModels.Length)], skyline,
                    p, 90f * random.Next(4), new Vector3(s, s * Range(0.8f, 1.5f), s), matBuildings, "Ville_Voisine");
            }
        }
    }

    private static Vector3 RandomPointInRing(float minRadius, float maxRadius)
    {
        // Point dans un anneau carré autour du centre (la ville est carrée).
        while (true)
        {
            float x = Range(-maxRadius, maxRadius);
            float z = Range(-maxRadius, maxRadius);
            if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) >= minRadius)
            {
                return new Vector3(x, 0f, z);
            }
        }
    }

    private static bool IsOnOutgoingRoad(CityLayout layout, Vector3 p, float clearance)
    {
        foreach (int k in OutgoingIndices)
        {
            if (Mathf.Abs(p.x - layout.NodePosition(k, 0).x) < clearance ||
                Mathf.Abs(p.z - layout.NodePosition(0, k).z) < clearance)
            {
                return true;
            }
        }
        return false;
    }

    private static Vector3 BuildHeliport(Transform parent, CityLayout layout, out Quaternion startRotation)
    {
        Transform heliport = NewGroup("Heliport", parent);
        Vector3 center = layout.BlockCenter(HeliportBlock.x, HeliportBlock.y);
        float size = layout.BlockInnerSize;

        PlaceModel(RoadsDir, "tile-low", heliport, center, 0f, new Vector3(size, CellSize, size), matRoads, "Dalle");

        Vector3 padCenter = center;
        GameObject pad = CreatePrimitive(PrimitiveType.Cylinder, "Plateforme", heliport, padCenter + new Vector3(0f, 0.5f, 0f),
            new Vector3(20f, 0.25f, 20f), matHeliport, keepCollider: false);
        BoxCollider padCollider = pad.AddComponent<BoxCollider>();
        padCollider.size = new Vector3(1f, 2f, 1f);
        MarkStatic(pad);
        float padTop = 0.75f;

        // Marquages espacés de quelques centimètres en hauteur pour éviter le scintillement (z-fighting).
        CreatePrimitive(PrimitiveType.Cylinder, "Cercle_Jaune", heliport, padCenter + new Vector3(0f, padTop + 0.01f, 0f),
            new Vector3(17f, 0.01f, 17f), matMarkYellow);
        CreatePrimitive(PrimitiveType.Cylinder, "Cercle_Interieur", heliport, padCenter + new Vector3(0f, padTop + 0.04f, 0f),
            new Vector3(15.6f, 0.01f, 15.6f), matHeliport);
        float markY = padTop + 0.07f;
        CreatePrimitive(PrimitiveType.Cube, "H_Gauche", heliport, padCenter + new Vector3(-2.6f, markY, 0f), new Vector3(1.1f, 0.02f, 7f), matMarkWhite);
        CreatePrimitive(PrimitiveType.Cube, "H_Droite", heliport, padCenter + new Vector3(2.6f, markY, 0f), new Vector3(1.1f, 0.02f, 7f), matMarkWhite);
        CreatePrimitive(PrimitiveType.Cube, "H_Milieu", heliport, padCenter + new Vector3(0f, markY, 0f), new Vector3(4.2f, 0.02f, 1.1f), matMarkWhite);

        var occupied = new List<Vector3>();
        ScatterTrees(heliport, center, size * 0.5f - 3f, 10, 6f, occupied, padCenter, 15f);
        MarkStatic(heliport.gameObject);

        // Le joueur démarre posé sur l'héliport, face au centre-ville.
        Vector3 toCity = layout.Center - padCenter;
        toCity.y = 0f;
        startRotation = Quaternion.LookRotation(toCity.normalized);
        return padCenter + new Vector3(0f, padTop + CockpitSkidHeight + 0.1f, 0f);
    }

    private static void BuildTraffic(Transform parent, CityLayout layout)
    {
        Transform traffic = NewGroup("Trafic", parent);
        GameObject carPrefab = CreateCarPrefab();

        for (int n = 0; n < CarCount; n++)
        {
            Vector2Int node = new Vector2Int(random.Next(BlocksX + 1), random.Next(BlocksZ + 1));
            GameObject car = (GameObject)PrefabUtility.InstantiatePrefab(carPrefab, traffic);
            car.name = $"Voiture_{n}";
            car.transform.position = layout.NodePosition(node) + new Vector3(0f, 0.28f, 0f);

            Material color = matCarColors[random.Next(matCarColors.Length)];
            car.transform.Find("Carrosserie").GetComponent<MeshRenderer>().sharedMaterial = color;

            SerializedObject driver = new SerializedObject(car.GetComponent<CarDriver>());
            driver.FindProperty("city").objectReferenceValue = layout;
            driver.FindProperty("speed").floatValue = Range(8f, 13f);
            driver.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static GameObject CreateCarPrefab()
    {
        GameObject car = new GameObject("Voiture");
        car.AddComponent<CarDriver>();
        CreatePrimitive(PrimitiveType.Cube, "Carrosserie", car.transform, new Vector3(0f, 0.65f, 0f), new Vector3(1.9f, 0.7f, 4.4f), matCarColors[0]);
        CreatePrimitive(PrimitiveType.Cube, "Habitacle", car.transform, new Vector3(0f, 1.25f, -0.2f), new Vector3(1.7f, 0.55f, 2.3f), matCarGlass);
        float[] xs = { -0.85f, 0.85f };
        float[] zs = { -1.4f, 1.4f };
        foreach (float x in xs)
        {
            foreach (float z in zs)
            {
                GameObject wheel = CreatePrimitive(PrimitiveType.Cylinder, "Roue", car.transform, new Vector3(x, 0.35f, z),
                    new Vector3(0.7f, 0.15f, 0.7f), matCarWheel);
                wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
        }

        AddCarPhysics(car);
        string path = $"{PrefabsDir}/Voiture.prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(car, path);
        Object.DestroyImmediate(car);
        return prefab;
    }

    // Collision de la voiture (carrosserie + habitacle) et Rigidbody cinématique (objet déplacé par script).
    private static void AddCarPhysics(GameObject car)
    {
        BoxCollider box = GetOrAdd<BoxCollider>(car);
        box.center = new Vector3(0f, 0.78f, 0f);
        box.size = new Vector3(1.9f, 1.56f, 4.4f);
        Rigidbody body = GetOrAdd<Rigidbody>(car);
        body.isKinematic = true;
        body.useGravity = false;
    }

    // Ajoute la collision au prefab Voiture existant : toutes les voitures de la scène en héritent,
    // sans modifier la scène elle-même.
    [MenuItem("Outils/Hélico/Rendre les voitures solides")]
    public static void UpdateCarPrefab()
    {
        string path = $"{PrefabsDir}/Voiture.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            Debug.LogError($"HelicoSceneBuilder : {path} introuvable.");
            return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        AddCarPhysics(root);
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log("HelicoSceneBuilder : voitures solides (collision + Rigidbody cinématique sur le prefab Voiture).");
    }

    // ------------------------------------------------------------------ Hélicoptère et rig

    // Couleur du "sol" du ciel procédural (le shader l'éclaircit avec la diffusion atmosphérique).
    private static readonly Color SkyGroundColor = new Color(0.6f, 0.66f, 0.72f);

    // Hauteur du dessous des patins par rapport au plancher du cockpit.
    private const float CockpitSkidHeight = 0.66f;

    private static void SetupRig(CityLayout layout, Vector3 startPosition, Quaternion startRotation)
    {
        OVRCameraRig rig = Object.FindFirstObjectByType<OVRCameraRig>();
        if (rig == null)
        {
            Debug.LogError("HelicoSceneBuilder : aucun Camera Rig (OVRCameraRig) dans la scène.");
            return;
        }

        Transform rigTransform = rig.transform;
        rigTransform.SetPositionAndRotation(startPosition, startRotation);

        Transform head = FindDeep(rigTransform, "CenterEyeAnchor");
        Camera headCamera = head != null ? head.GetComponent<Camera>() : null;
        if (headCamera != null)
        {
            headCamera.nearClipPlane = 0.05f;
            headCamera.farClipPlane = 2500f;
        }

        DisableGroundLocomotion(rigTransform);

        Transform oldCockpit = rigTransform.Find(CockpitName);
        if (oldCockpit != null)
        {
            Object.DestroyImmediate(oldCockpit.gameObject);
        }
        GameObject cockpit = BuildCockpit(rigTransform, out BoxCollider hull, out TextMesh display, out GameObject rotorSound);
        SetupCockpitFollow(cockpit, head);

        HelicopterFlight flight = GetOrAdd<HelicopterFlight>(rigTransform.gameObject);
        SerializedObject flightSo = new SerializedObject(flight);
        flightSo.FindProperty("head").objectReferenceValue = head;
        flightSo.FindProperty("hull").objectReferenceValue = hull;
        flightSo.FindProperty("city").objectReferenceValue = layout;
        flightSo.ApplyModifiedPropertiesWithoutUndo();

        HelicopterAudio audio = rotorSound.GetComponent<HelicopterAudio>();
        SerializedObject audioSo = new SerializedObject(audio);
        audioSo.FindProperty("flight").objectReferenceValue = flight;
        audioSo.ApplyModifiedPropertiesWithoutUndo();

        CockpitInstruments instruments = cockpit.AddComponent<CockpitInstruments>();
        SerializedObject instrumentsSo = new SerializedObject(instruments);
        instrumentsSo.FindProperty("flight").objectReferenceValue = flight;
        instrumentsSo.FindProperty("display").objectReferenceValue = display;
        instrumentsSo.ApplyModifiedPropertiesWithoutUndo();

        TunnelingEffect tunneling = rigTransform.GetComponentInChildren<TunnelingEffect>(true);
        FlightComfortVignette vignette = GetOrAdd<FlightComfortVignette>(rigTransform.gameObject);
        SerializedObject vignetteSo = new SerializedObject(vignette);
        vignetteSo.FindProperty("flight").objectReferenceValue = flight;
        vignetteSo.FindProperty("tunneling").objectReferenceValue = tunneling;
        vignetteSo.ApplyModifiedPropertiesWithoutUndo();
        if (tunneling == null)
        {
            Debug.LogWarning("HelicoSceneBuilder : TunnelingEffect introuvable, la vignette de confort est inactive.");
        }
    }

    // Le cockpit suit le joueur s'il se déplace physiquement (sinon il sortirait de l'hélicoptère).
    private static void SetupCockpitFollow(GameObject cockpit, Transform head)
    {
        CockpitFollowHead follow = GetOrAdd<CockpitFollowHead>(cockpit);
        SerializedObject so = new SerializedObject(follow);
        so.FindProperty("head").objectReferenceValue = head;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    [MenuItem("Outils/Hélico/Mettre à jour la scène (sans régénérer)")]
    public static void ApplyUpdatesFromMenu()
    {
        ApplyUpdates();
    }

    // Ajoute les nouveaux composants à une scène déjà générée sans toucher au reste :
    // les retouches faites à la main dans la scène sont conservées.
    public static void ApplyUpdates()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        OVRCameraRig rig = Object.FindFirstObjectByType<OVRCameraRig>();
        Transform cockpit = rig != null ? rig.transform.Find(CockpitName) : null;
        if (cockpit == null)
        {
            Debug.LogError("HelicoSceneBuilder : Cockpit_Helico introuvable sous le Camera Rig. Utilise « Générer la scène hélicoptère ».");
            return;
        }

        DisableGroundLocomotion(rig.transform);
        SetupCockpitFollow(cockpit.gameObject, FindDeep(rig.transform, "CenterEyeAnchor"));
        BuildCockpitShell(cockpit);
        SetupRocketTransition();
        UpdateCarPrefab();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        foreach (Object asset in OwnAssets)
        {
            AssetDatabase.SaveAssetIfDirty(asset);
        }
        Debug.Log("HelicoSceneBuilder : scène mise à jour (cockpit qui suit le joueur, parois et plancher vitré, fusée, faisceau, transition et indications).");
    }

    // ------------------------------------------------------------------ Fusée et transition

    // Pose une fusée sur le toit du plus haut bâtiment et, autour, la zone de transition vers la scène
    // fusée (script SceneTransition de l'équipe : fondu au noir, puis scène suivante quand la tête entre dans la zone).
    // Relançable : une fusée ou une transition déjà présentes sont remplacées.
    private static void SetupRocketTransition()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject city = scene.GetRootGameObjects().FirstOrDefault(g => g.name == CityRootName);
        Transform buildings = city != null ? city.transform.Find("Batiments") : null;
        OVRCameraRig rig = Object.FindFirstObjectByType<OVRCameraRig>();
        Transform head = rig != null ? FindDeep(rig.transform, "CenterEyeAnchor") : null;
        if (buildings == null || head == null)
        {
            Debug.LogError("HelicoSceneBuilder : Ville/Batiments ou CenterEyeAnchor introuvable, fusée non placée.");
            return;
        }

        Transform oldRocket = city.transform.Find(RocketRootName);
        if (oldRocket != null)
        {
            Object.DestroyImmediate(oldRocket.gameObject);
        }
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == TransitionName)
            {
                Object.DestroyImmediate(root);
            }
        }

        // Le plus haut bâtiment de la ville (un gratte-ciel du centre).
        Transform tallest = null;
        Bounds roofBounds = default;
        foreach (Transform building in buildings)
        {
            Bounds b = GetBounds(building.gameObject);
            if (tallest == null || b.max.y > roofBounds.max.y)
            {
                tallest = building;
                roofBounds = b;
            }
        }
        if (tallest == null)
        {
            Debug.LogError("HelicoSceneBuilder : aucun bâtiment trouvé, fusée non placée.");
            return;
        }

        Material padMaterial = MaterialOrLoad(ref matHeliport, "M_Helico_Heliport", new Color(0.16f, 0.17f, 0.18f));
        Material ringMaterial = MaterialOrLoad(ref matMarkYellow, "M_Helico_Marquage_Jaune", new Color(0.96f, 0.76f, 0.12f));

        Transform group = NewGroup(RocketRootName, city.transform);
        group.position = new Vector3(roofBounds.center.x, roofBounds.max.y, roofBounds.center.z);

        // Plateforme de lancement (le dessus du bâtiment n'est pas forcément plat).
        float padDiameter = Mathf.Min(14f, 2f * Mathf.Min(roofBounds.extents.x, roofBounds.extents.z) - 1f);
        GameObject pad = CreatePrimitive(PrimitiveType.Cylinder, "Plateforme_Lancement", group, new Vector3(0f, 0.3f, 0f),
            new Vector3(padDiameter, 0.3f, padDiameter), padMaterial);
        BoxCollider padCollider = pad.AddComponent<BoxCollider>();
        padCollider.size = new Vector3(1f, 2f, 1f);
        CreatePrimitive(PrimitiveType.Cylinder, "Cercle_Jaune", group, new Vector3(0f, 0.61f, 0f),
            new Vector3(padDiameter - 1f, 0.01f, padDiameter - 1f), ringMaterial);
        CreatePrimitive(PrimitiveType.Cylinder, "Cercle_Interieur", group, new Vector3(0f, 0.64f, 0f),
            new Vector3(padDiameter - 2.2f, 0.01f, padDiameter - 2.2f), padMaterial);
        const float padTop = 0.6f;

        // La fusée Kenney (Space Kit), pièces empilées, avec leurs propres matériaux.
        GameObject rocket = new GameObject("Fusee");
        rocket.transform.SetParent(group, false);
        rocket.transform.localPosition = new Vector3(0f, padTop, 0f);
        foreach ((string model, float y) in RocketStack)
        {
            GameObject asset = LoadModel(SpaceKitDir, model);
            if (asset == null)
            {
                continue;
            }
            GameObject piece = (GameObject)PrefabUtility.InstantiatePrefab(asset, rocket.transform);
            piece.transform.localPosition = new Vector3(0f, y * RocketScale, 0f);
            piece.transform.localScale *= RocketScale;
        }
        Bounds rocketBounds = GetBounds(rocket);
        BoxCollider rocketCollider = rocket.AddComponent<BoxCollider>();
        rocketCollider.center = rocket.transform.InverseTransformPoint(rocketBounds.center);
        rocketCollider.size = rocketBounds.size;
        MarkStatic(group.gameObject);

        // Gros faisceau lumineux au-dessus de la fusée (repérable de toute la ville).
        BuildRocketBeam(group, rocketBounds);

        // Fondu au noir (même réglage que les autres scènes) ; il fait aussi le fondu d'arrivée.
        OVRScreenFade fade = GetOrAdd<OVRScreenFade>(head.gameObject);
        SerializedObject fadeSo = new SerializedObject(fade);
        fadeSo.FindProperty("fadeTime").floatValue = 1f;
        fadeSo.FindProperty("fadeColor").colorValue = new Color(0.01f, 0.01f, 0.01f, 1f);
        fadeSo.ApplyModifiedPropertiesWithoutUndo();

        // Zone de transition : invisible (trigger), donc ignorée par les collisions de l'hélicoptère.
        GameObject zone = new GameObject(TransitionName);
        zone.transform.position = rocketBounds.center;
        BoxCollider zoneCollider = zone.AddComponent<BoxCollider>();
        zoneCollider.isTrigger = true;
        zoneCollider.size = rocketBounds.size + Vector3.one * (2f * RocketZoneMargin);
        SceneTransition transition = zone.AddComponent<SceneTransition>();
        SerializedObject transitionSo = new SerializedObject(transition);
        transitionSo.FindProperty("nextSceneName").stringValue = NextSceneName;
        transitionSo.FindProperty("head").objectReferenceValue = head;
        transitionSo.FindProperty("screenFade").objectReferenceValue = fade;
        transitionSo.FindProperty("fadeDuration").floatValue = 1f;
        transitionSo.ApplyModifiedPropertiesWithoutUndo();

        SetupGuidance(head, rocket.transform);

        Debug.Log($"HelicoSceneBuilder : fusée posée sur {tallest.name} (toit à {roofBounds.max.y:0} m, fusée de {rocketBounds.size.y:0} m).");
    }

    // Faisceau : un cylindre avec le shader de Selamet (Custom/LightBeam) et son script BeamPulse,
    // comme dans la scène fusée. Copie du matériau BeamMat pour ne pas modifier celui de Selamet.
    private static void BuildRocketBeam(Transform parent, Bounds rocketBounds)
    {
        Material source = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/BeamMat.mat");
        if (source == null)
        {
            Debug.LogWarning("HelicoSceneBuilder : Assets/Materials/BeamMat.mat introuvable, pas de faisceau.");
            return;
        }
        string path = $"{MaterialsDir}/M_Helico_Faisceau.mat";
        Material beamMaterial = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (beamMaterial == null)
        {
            EnsureFolder(MaterialsDir);
            beamMaterial = new Material(source);
            AssetDatabase.CreateAsset(beamMaterial, path);
        }
        beamMaterial.shader = source.shader;
        beamMaterial.SetColor("_Color", BeamColor);
        EditorUtility.SetDirty(beamMaterial);
        OwnAssets.Add(beamMaterial);

        // Le cylindre Unity fait 2 m de haut : échelle Y = moitié de la hauteur voulue.
        GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        beam.name = "Faisceau";
        Object.DestroyImmediate(beam.GetComponent<Collider>());
        beam.transform.SetParent(parent, true);
        beam.transform.position = new Vector3(rocketBounds.center.x, rocketBounds.max.y + BeamHeight * 0.5f, rocketBounds.center.z);
        beam.transform.localScale = new Vector3(BeamWidth, BeamHeight * 0.5f, BeamWidth);
        MeshRenderer beamRenderer = beam.GetComponent<MeshRenderer>();
        beamRenderer.sharedMaterial = beamMaterial;
        beamRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        beamRenderer.receiveShadows = false;
        beam.AddComponent<BeamPulse>();
    }

    // ------------------------------------------------------------------ Indications vers la fusée

    private const string IndicatorName = "Indicateur_Fusee";
    private const string ModelsDir = "Assets/Models/Scene_Helico";
    private static readonly Color IndicatorColor = new Color(1f, 0.55f, 0.1f);
    private const string HelpText =
        "Objectif : la fusée sur\nle plus haut gratte-ciel\n\nJoystick gauche : avancer\nJoystick droit : monter, descendre\n   et tourner\nGâchette : turbo";

    // Flèche au bord de la vue (enfant de la caméra) + distance à la fusée au tableau de bord.
    private static void SetupGuidance(Transform head, Transform rocket)
    {
        // Tableau de bord : distance à la fusée, objectif dans l'aide.
        OVRCameraRig rig = head.GetComponentInParent<OVRCameraRig>();
        Transform cockpit = rig != null ? rig.transform.Find(CockpitName) : null;
        if (cockpit != null)
        {
            CockpitInstruments instruments = cockpit.GetComponent<CockpitInstruments>();
            if (instruments != null)
            {
                SerializedObject so = new SerializedObject(instruments);
                so.FindProperty("target").objectReferenceValue = rocket;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            Transform help = cockpit.Find("Aide");
            TextMesh helpText = help != null ? help.GetComponent<TextMesh>() : null;
            if (helpText != null)
            {
                SerializedObject so = new SerializedObject(helpText);
                so.FindProperty("m_Text").stringValue = HelpText;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // Flèche au bord du champ de vision.
        Transform oldIndicator = head.Find(IndicatorName);
        if (oldIndicator != null)
        {
            Object.DestroyImmediate(oldIndicator.gameObject);
        }
        GameObject indicator = new GameObject(IndicatorName);
        indicator.transform.SetParent(head, false);

        GameObject arrow = new GameObject("Fleche");
        arrow.transform.SetParent(indicator.transform, false);
        arrow.transform.localPosition = new Vector3(0f, 0f, 0.6f);
        arrow.transform.localScale = Vector3.one * 0.08f;
        arrow.AddComponent<MeshFilter>().sharedMesh = GetOrCreateArrowMesh();
        MeshRenderer arrowRenderer = arrow.AddComponent<MeshRenderer>();
        arrowRenderer.sharedMaterial = GetOrCreateUnlitMaterial("M_Helico_Fleche", IndicatorColor);
        arrowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        arrowRenderer.receiveShadows = false;

        TextMesh label = CreateText("Distance", indicator.transform, new Vector3(0f, 0f, 0.6f), "Fusée\n0 m", 0.0018f, IndicatorColor);
        label.alignment = TextAlignment.Center;

        TargetIndicator targetIndicator = indicator.AddComponent<TargetIndicator>();
        SerializedObject indicatorSo = new SerializedObject(targetIndicator);
        indicatorSo.FindProperty("head").objectReferenceValue = head;
        indicatorSo.FindProperty("target").objectReferenceValue = rocket;
        indicatorSo.FindProperty("arrow").objectReferenceValue = arrow.transform;
        indicatorSo.FindProperty("label").objectReferenceValue = label;
        indicatorSo.ApplyModifiedPropertiesWithoutUndo();
    }

    // Flèche plate de 1 m pointant vers +X (visible des deux côtés), enregistrée comme asset.
    private static Mesh GetOrCreateArrowMesh()
    {
        string path = $"{ModelsDir}/Fleche_Indicateur.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null)
        {
            return mesh;
        }

        mesh = new Mesh { name = "Fleche_Indicateur" };
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.12f, 0f), new Vector3(0.1f, -0.12f, 0f), new Vector3(0.1f, 0.12f, 0f), new Vector3(-0.5f, 0.12f, 0f),
            new Vector3(0.1f, -0.32f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(0.1f, 0.32f, 0f)
        };
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2, 4, 6, 5, 0, 1, 2, 0, 2, 3, 4, 5, 6 };
        mesh.normals = new[]
        {
            Vector3.back, Vector3.back, Vector3.back, Vector3.back, Vector3.back, Vector3.back, Vector3.back
        };
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        OwnAssets.Add(mesh);
        return mesh;
    }

    private static Material GetOrCreateUnlitMaterial(string name, Color color)
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        string path = $"{MaterialsDir}/{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            EnsureFolder(MaterialsDir);
            material = new Material(unlit);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = unlit;
        material.SetColor("_BaseColor", color);
        material.enableInstancing = true;
        EditorUtility.SetDirty(material);
        OwnAssets.Add(material);
        return material;
    }

    // Matériau déjà chargé par le générateur, sinon celui du projet (sans changer ses réglages), sinon créé.
    private static Material MaterialOrLoad(ref Material cached, string name, Color color)
    {
        if (cached != null)
        {
            return cached;
        }
        cached = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/{name}.mat");
        if (cached == null)
        {
            if (litShader == null)
            {
                litShader = Shader.Find("Universal Render Pipeline/Lit");
            }
            EnsureFolder(MaterialsDir);
            cached = GetOrCreateMaterial(name, color, 0.2f);
        }
        return cached;
    }

    // Le rig d'interaction Meta contient une locomotion au sol (gravité, glissement, téléportation,
    // rotation) qui entrerait en conflit avec le vol : on la désactive dans cette scène uniquement.
    // WallPenetrationTunneling en fait partie : il lance un rayon entre la tête "logique" du personnage
    // (figée une fois PlayerController désactivé) et la vraie tête, et grise la vue dès que ce rayon
    // touche un collider (mains, manettes...). Sans la locomotion au sol, il ne produit que des flashs gris.
    private static void DisableGroundLocomotion(Transform rig)
    {
        string[] toDisable =
        {
            "PlayerController", "BodyTeleportInteractor",
            "LocomotionControllerInteractorGroup", "MicroGesturesLocomotionHandInteractorGroup",
            "WallPenetrationTunneling"
        };
        foreach (Transform t in rig.GetComponentsInChildren<Transform>(true))
        {
            if (toDisable.Contains(t.name))
            {
                t.gameObject.SetActive(false);
            }
            foreach (MonoBehaviour behaviour in t.GetComponents<MonoBehaviour>())
            {
                // LocomotionTunneling piloterait la vignette à notre place.
                if (behaviour != null && behaviour.GetType().Name == "LocomotionTunneling")
                {
                    behaviour.enabled = false;
                }
            }
        }
    }

    // ------------------------------------------------------------------ Cabine anti-cinétose

    // Anciennes pièces remplacées (scène générée avant les parois) et pièces de la version actuelle.
    private static readonly string[] OldShellPieces = { "Garde_Corps_G", "Garde_Corps_D", "Pied_Console" };
    private static readonly string[] ShellPieces =
    {
        "Plancher", "Ventre", "Paroi_Gauche", "Paroi_Droite", "Cadre_Vitre_G", "Cadre_Vitre_D",
        "Cadre_Vitre_Avant", "Vitre_Plancher", "Support_Console"
    };

    // Parois pleines à gauche et à droite (la ville ne défile plus dans la vision périphérique,
    // principale cause de cinétose) et plancher vitré devant les pieds pour continuer à voir la ville.
    // Relançable : les pièces existantes sont remplacées.
    private static void BuildCockpitShell(Transform c)
    {
        Material interior = MaterialOrLoad(ref matInterior, "M_Helico_Interieur", new Color(0.17f, 0.18f, 0.2f));
        Material body = MaterialOrLoad(ref matBody, "M_Helico_Carlingue", new Color(0.78f, 0.2f, 0.12f));
        Material glass = GetOrCreateGlassMaterial("M_Helico_Vitre", new Color(0.55f, 0.75f, 0.9f, 0.18f));

        foreach (string pieceName in OldShellPieces.Concat(ShellPieces))
        {
            for (Transform old = c.Find(pieceName); old != null; old = c.Find(pieceName))
            {
                Object.DestroyImmediate(old.gameObject);
            }
        }

        // Plancher plein à l'arrière, vitre de 1,4 × 0,75 m à l'avant, encadrée.
        CreatePrimitive(PrimitiveType.Cube, "Plancher", c, new Vector3(0f, -0.04f, -0.25f), new Vector3(1.8f, 0.08f, 1.2f), interior);
        CreatePrimitive(PrimitiveType.Cube, "Ventre", c, new Vector3(0f, -0.3f, -0.5f), new Vector3(1.9f, 0.45f, 1.5f), body);
        CreatePrimitive(PrimitiveType.Cube, "Cadre_Vitre_G", c, new Vector3(-0.8f, -0.04f, 0.75f), new Vector3(0.2f, 0.08f, 0.8f), interior);
        CreatePrimitive(PrimitiveType.Cube, "Cadre_Vitre_D", c, new Vector3(0.8f, -0.04f, 0.75f), new Vector3(0.2f, 0.08f, 0.8f), interior);
        CreatePrimitive(PrimitiveType.Cube, "Cadre_Vitre_Avant", c, new Vector3(0f, -0.04f, 1.12f), new Vector3(1.8f, 0.08f, 0.06f), interior);
        GameObject window = CreatePrimitive(PrimitiveType.Cube, "Vitre_Plancher", c, new Vector3(0f, -0.04f, 0.72f),
            new Vector3(1.4f, 0.02f, 0.74f), glass);
        window.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Parois latérales pleines, du plancher au toit, entre les montants avant et arrière.
        CreatePrimitive(PrimitiveType.Cube, "Paroi_Gauche", c, new Vector3(-0.98f, 1.1f, 0.15f), new Vector3(0.06f, 2.2f, 2f), interior);
        CreatePrimitive(PrimitiveType.Cube, "Paroi_Droite", c, new Vector3(0.98f, 1.1f, 0.15f), new Vector3(0.06f, 2.2f, 2f), interior);

        // Barre qui tient le tableau de bord (remplace le pied, qui aurait caché la vitre).
        CreatePrimitive(PrimitiveType.Cube, "Support_Console", c, new Vector3(0f, 0.93f, 1.04f), new Vector3(1.86f, 0.06f, 0.06f), body);
    }

    // Verre teinté transparent (URP Lit en mode Transparent).
    private static Material GetOrCreateGlassMaterial(string name, Color color)
    {
        if (litShader == null)
        {
            litShader = Shader.Find("Universal Render Pipeline/Lit");
        }
        string path = $"{MaterialsDir}/{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            EnsureFolder(MaterialsDir);
            material = new Material(litShader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = litShader;
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", 0.9f);
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        material.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.DisableKeyword("_ALPHATEST_ON");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(material);
        OwnAssets.Add(material);
        return material;
    }

    private static GameObject BuildCockpit(Transform rig, out BoxCollider hull, out TextMesh display, out GameObject rotorSound)
    {
        GameObject cockpit = new GameObject(CockpitName);
        Transform c = cockpit.transform;
        c.SetParent(rig, false);

        // Cabine (le plancher est au niveau du sol réel du joueur) : plancher vitré à l'avant, parois latérales.
        BuildCockpitShell(c);
        CreatePrimitive(PrimitiveType.Cube, "Montant_AvG", c, new Vector3(-0.95f, 1.1f, 1.15f), new Vector3(0.07f, 2.2f, 0.07f), matBody);
        CreatePrimitive(PrimitiveType.Cube, "Montant_AvD", c, new Vector3(0.95f, 1.1f, 1.15f), new Vector3(0.07f, 2.2f, 0.07f), matBody);
        CreatePrimitive(PrimitiveType.Cube, "Montant_ArG", c, new Vector3(-0.95f, 1.1f, -0.85f), new Vector3(0.07f, 2.2f, 0.07f), matBody);
        CreatePrimitive(PrimitiveType.Cube, "Montant_ArD", c, new Vector3(0.95f, 1.1f, -0.85f), new Vector3(0.07f, 2.2f, 0.07f), matBody);
        CreatePrimitive(PrimitiveType.Cube, "Toit", c, new Vector3(0f, 2.24f, 0.15f), new Vector3(2f, 0.08f, 2.1f), matBody);
        // Cloison arrière à mi-hauteur : on voit la queue et le rotor arrière en se retournant.
        CreatePrimitive(PrimitiveType.Cube, "Cloison_Arriere", c, new Vector3(0f, 0.575f, -0.88f), new Vector3(1.9f, 1.15f, 0.05f), matInterior);
        CreatePrimitive(PrimitiveType.Cube, "Barre_Arriere", c, new Vector3(0f, 2.0f, -0.88f), new Vector3(1.9f, 0.06f, 0.06f), matBody);
        CreatePrimitive(PrimitiveType.Cube, "Barre_Avant", c, new Vector3(0f, 0.45f, 1.15f), new Vector3(1.9f, 0.06f, 0.06f), matBody);

        // Patins.
        foreach (float x in new[] { -0.9f, 0.9f })
        {
            CreatePrimitive(PrimitiveType.Cube, "Patin", c, new Vector3(x, -CockpitSkidHeight + 0.04f, 0f), new Vector3(0.08f, 0.08f, 3f), matMetal);
            CreatePrimitive(PrimitiveType.Cube, "Support", c, new Vector3(x, -0.45f, 0.7f), new Vector3(0.06f, 0.35f, 0.06f), matMetal);
            CreatePrimitive(PrimitiveType.Cube, "Support", c, new Vector3(x, -0.45f, -0.7f), new Vector3(0.06f, 0.35f, 0.06f), matMetal);
        }

        // Tableau de bord (tenu par une barre entre les montants avant, pour laisser la vitre du plancher dégagée).
        GameObject console = CreatePrimitive(PrimitiveType.Cube, "Console", c, new Vector3(0f, 0.9f, 0.8f), new Vector3(1.4f, 0.1f, 0.42f), matInterior);
        console.transform.localRotation = Quaternion.Euler(-30f, 0f, 0f);
        GameObject screen = CreatePrimitive(PrimitiveType.Cube, "Ecran", c, new Vector3(0.18f, 0.955f, 0.78f), new Vector3(0.5f, 0.01f, 0.26f), matScreen);
        screen.transform.localRotation = Quaternion.Euler(-30f, 0f, 0f);

        display = CreateText("Affichage", c, new Vector3(0.18f, 0.962f, 0.776f), "ALT     0 m\nVIT     0 km/h", 0.0042f, new Color(0.35f, 1f, 0.6f));
        display.transform.localRotation = Quaternion.Euler(60f, 0f, 0f);
        TextMesh help = CreateText("Aide", c, new Vector3(-0.38f, 0.962f, 0.776f),
            "Joystick gauche : avancer\nJoystick droit : monter, descendre\n   et tourner\nGâchette : turbo", 0.0028f, Color.white);
        help.transform.localRotation = Quaternion.Euler(60f, 0f, 0f);

        // Mât et rotor principal.
        CreatePrimitive(PrimitiveType.Cylinder, "Mat", c, new Vector3(0f, 2.5f, 0.15f), new Vector3(0.14f, 0.3f, 0.14f), matMetal);
        GameObject rotor = new GameObject("Rotor_Principal");
        rotor.transform.SetParent(c, false);
        rotor.transform.localPosition = new Vector3(0f, 2.85f, 0.15f);
        RotorSpin spin = rotor.AddComponent<RotorSpin>();
        SetRotorSpeed(spin, Vector3.up, 600f);
        CreatePrimitive(PrimitiveType.Cylinder, "Moyeu", rotor.transform, Vector3.zero, new Vector3(0.35f, 0.05f, 0.35f), matBlades);
        for (int i = 0; i < 4; i++)
        {
            GameObject blade = new GameObject("Pale");
            blade.transform.SetParent(rotor.transform, false);
            blade.transform.localRotation = Quaternion.Euler(0f, 90f * i, 0f);
            CreatePrimitive(PrimitiveType.Cube, "Pale_Mesh", blade.transform, new Vector3(0f, 0f, 1.8f), new Vector3(0.22f, 0.03f, 3.3f), matBlades);
        }

        // Poutre de queue et rotor arrière.
        CreatePrimitive(PrimitiveType.Cube, "Poutre_Queue", c, new Vector3(0f, 1.7f, -3.75f), new Vector3(0.35f, 0.35f, 5.4f), matBody);
        CreatePrimitive(PrimitiveType.Cube, "Derive", c, new Vector3(0f, 2.15f, -6.2f), new Vector3(0.06f, 1.1f, 0.8f), matBody);
        GameObject tailRotor = new GameObject("Rotor_Arriere");
        tailRotor.transform.SetParent(c, false);
        tailRotor.transform.localPosition = new Vector3(0.18f, 1.9f, -6.2f);
        SetRotorSpeed(tailRotor.AddComponent<RotorSpin>(), Vector3.right, 1500f);
        CreatePrimitive(PrimitiveType.Cube, "Pale_Arriere", tailRotor.transform, Vector3.zero, new Vector3(0.03f, 1.3f, 0.12f), matBlades);

        // Son du rotor (spatialisé au-dessus de la tête).
        rotorSound = new GameObject("Son_Rotor");
        rotorSound.transform.SetParent(c, false);
        rotorSound.transform.localPosition = new Vector3(0f, 2.6f, 0.15f);
        rotorSound.AddComponent<AudioSource>();
        rotorSound.AddComponent<HelicopterAudio>();

        // Volume de collision de tout l'appareil (rotor compris).
        GameObject collision = new GameObject("Collision_Helico");
        collision.transform.SetParent(c, false);
        hull = collision.AddComponent<BoxCollider>();
        hull.isTrigger = true;
        hull.center = new Vector3(0f, 1.12f, -1.5f);
        hull.size = new Vector3(7.2f, 3.6f, 10.4f);

        return cockpit;
    }

    private static void SetRotorSpeed(RotorSpin spin, Vector3 axis, float degreesPerSecond)
    {
        SerializedObject so = new SerializedObject(spin);
        so.FindProperty("axis").vector3Value = axis;
        so.FindProperty("degreesPerSecond").floatValue = degreesPerSecond;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static TextMesh CreateText(string name, Transform parent, Vector3 localPosition, string text, float characterSize, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        TextMesh textMesh = go.AddComponent<TextMesh>();
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        textMesh.font = font;
        textMesh.fontSize = 96;
        textMesh.characterSize = characterSize;
        textMesh.anchor = TextAnchor.MiddleCenter;
        textMesh.alignment = TextAlignment.Left;
        textMesh.color = color;
        textMesh.text = text;
        go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        return textMesh;
    }

    private static void SetupLighting()
    {
        Light sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
        if (sun != null)
        {
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
        }

        // Ciel : le bas du ciel a la couleur du brouillard pour qu'on ne voie pas de bande à l'horizon.
        Color fogColor = new Color(0.74f, 0.81f, 0.88f);
        Shader skyShader = Shader.Find("Skybox/Procedural");
        if (skyShader != null)
        {
            string skyPath = $"{MaterialsDir}/M_Helico_Ciel.mat";
            Material sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (sky == null)
            {
                sky = new Material(skyShader);
                AssetDatabase.CreateAsset(sky, skyPath);
            }
            sky.shader = skyShader;
            sky.SetColor("_SkyTint", new Color(0.5f, 0.5f, 0.5f));
            sky.SetColor("_GroundColor", SkyGroundColor);
            sky.SetFloat("_Exposure", 1.25f);
            sky.SetFloat("_AtmosphereThickness", 1f);
            sky.SetFloat("_SunSize", 0.04f);
            EditorUtility.SetDirty(sky);
            OwnAssets.Add(sky);
            RenderSettings.skybox = sky;
        }
        if (sun != null)
        {
            RenderSettings.sun = sun;
        }

        // Ambiance en trois couleurs : ne nécessite pas de calcul d'éclairage (bake).
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.70f, 0.80f);
        RenderSettings.ambientEquatorColor = new Color(0.55f, 0.58f, 0.60f);
        RenderSettings.ambientGroundColor = new Color(0.30f, 0.31f, 0.28f);

        // Brouillard : cache le bord du monde et donne de la profondeur vue d'en haut.
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = fogColor;
        RenderSettings.fogStartDistance = 300f;
        RenderSettings.fogEndDistance = 1600f;
    }

    // ------------------------------------------------------------------ Matériaux

    private static void ConfigureKenneyTextures()
    {
        foreach (string dir in new[] { CommercialDir, RoadsDir })
        {
            string path = $"{dir}/Textures/colormap.png";
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                continue;
            }
            // Palette de couleurs : pas de filtrage ni de mipmaps pour garder des couleurs nettes au loin.
            if (importer.filterMode != FilterMode.Point || importer.mipmapEnabled ||
                importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
        }
    }

    private static void CreateMaterials()
    {
        Texture buildingsTexture = AssetDatabase.LoadAssetAtPath<Texture>($"{CommercialDir}/Textures/colormap.png");
        Texture roadsTexture = AssetDatabase.LoadAssetAtPath<Texture>($"{RoadsDir}/Textures/colormap.png");

        matBuildings = GetOrCreateMaterial("M_Helico_Batiments", Color.white, 0.15f, 0f, buildingsTexture);
        matRoads = GetOrCreateMaterial("M_Helico_Routes", Color.white, 0.1f, 0f, roadsTexture);
        matGround = CopyMaterial($"{GroundMaterialsDir}/M_YFGM_Grass04.mat", "M_Helico_Sol", new Vector2(800f, 800f));
        matPark = CopyMaterial($"{GroundMaterialsDir}/M_YFGM_Grass05.mat", "M_Helico_Parc", new Vector2(6f, 6f));
        matWater = GetOrCreateMaterial("M_Helico_Eau", new Color(0.16f, 0.36f, 0.52f), 0.92f);
        matHeliport = GetOrCreateMaterial("M_Helico_Heliport", new Color(0.16f, 0.17f, 0.18f), 0.2f);
        matMarkWhite = GetOrCreateMaterial("M_Helico_Marquage_Blanc", new Color(0.95f, 0.95f, 0.95f), 0.2f);
        matMarkYellow = GetOrCreateMaterial("M_Helico_Marquage_Jaune", new Color(0.96f, 0.76f, 0.12f), 0.2f);
        matBody = GetOrCreateMaterial("M_Helico_Carlingue", new Color(0.78f, 0.2f, 0.12f), 0.55f, 0.15f);
        matInterior = GetOrCreateMaterial("M_Helico_Interieur", new Color(0.17f, 0.18f, 0.2f), 0.3f);
        matBlades = GetOrCreateMaterial("M_Helico_Pales", new Color(0.07f, 0.07f, 0.08f), 0.3f);
        matMetal = GetOrCreateMaterial("M_Helico_Metal", new Color(0.55f, 0.57f, 0.6f), 0.6f, 0.6f);
        matScreen = GetOrCreateMaterial("M_Helico_Ecran", new Color(0.02f, 0.05f, 0.04f), 0.8f);
        matCarGlass = GetOrCreateMaterial("M_Helico_Voiture_Vitres", new Color(0.1f, 0.12f, 0.16f), 0.85f);
        matCarWheel = GetOrCreateMaterial("M_Helico_Voiture_Roues", new Color(0.05f, 0.05f, 0.05f), 0.2f);
        matCarColors = new[]
        {
            GetOrCreateMaterial("M_Helico_Voiture_Rouge", new Color(0.75f, 0.1f, 0.1f), 0.6f),
            GetOrCreateMaterial("M_Helico_Voiture_Bleu", new Color(0.12f, 0.3f, 0.7f), 0.6f),
            GetOrCreateMaterial("M_Helico_Voiture_Jaune", new Color(0.95f, 0.75f, 0.1f), 0.6f),
            GetOrCreateMaterial("M_Helico_Voiture_Blanc", new Color(0.9f, 0.9f, 0.9f), 0.6f),
            GetOrCreateMaterial("M_Helico_Voiture_Noir", new Color(0.08f, 0.08f, 0.09f), 0.6f),
            GetOrCreateMaterial("M_Helico_Voiture_Vert", new Color(0.15f, 0.5f, 0.25f), 0.6f)
        };
    }

    private static Material GetOrCreateMaterial(string name, Color color, float smoothness, float metallic = 0f, Texture texture = null)
    {
        string path = $"{MaterialsDir}/{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(litShader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = litShader;
        material.SetColor("_BaseColor", color);
        material.SetTexture("_BaseMap", texture);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Metallic", metallic);
        material.enableInstancing = true;
        EditorUtility.SetDirty(material);
        OwnAssets.Add(material);
        return material;
    }

    private static Material CopyMaterial(string sourcePath, string name, Vector2 tiling)
    {
        Material source = AssetDatabase.LoadAssetAtPath<Material>(sourcePath);
        string path = $"{MaterialsDir}/{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = source != null ? new Material(source) : new Material(litShader);
            AssetDatabase.CreateAsset(material, path);
        }
        else if (source != null)
        {
            material.CopyPropertiesFromMaterial(source);
        }
        material.mainTextureScale = tiling;
        material.enableInstancing = true;
        EditorUtility.SetDirty(material);
        OwnAssets.Add(material);
        return material;
    }

    // ------------------------------------------------------------------ Outils

    private static GameObject PlaceModel(string dir, string modelName, Transform parent, Vector3 position, float yaw,
        Vector3 scale, Material material, string name)
    {
        GameObject asset = LoadModel(dir, modelName);
        GameObject go = asset != null ? (GameObject)PrefabUtility.InstantiatePrefab(asset, parent) : new GameObject();
        go.transform.SetParent(parent);
        go.name = name;
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        go.transform.localScale = scale;
        SetMaterial(go, material);
        MarkStatic(go);
        CountTriangles(go);
        return go;
    }

    private static GameObject CreatePrimitive(PrimitiveType type, string name, Transform parent, Vector3 localPosition,
        Vector3 localScale, Material material, bool keepCollider = false)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        if (!keepCollider)
        {
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = localScale;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    private static GameObject LoadModel(string dir, string modelName)
    {
        string key = $"{dir}/{modelName}";
        if (!ModelCache.TryGetValue(key, out GameObject asset))
        {
            asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{key}.fbx");
            if (asset == null)
            {
                Debug.LogWarning($"HelicoSceneBuilder : modèle introuvable {key}.fbx");
            }
            ModelCache[key] = asset;
        }
        return asset;
    }

    private static void SetMaterial(GameObject go, Material material)
    {
        foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>())
        {
            Material[] materials = new Material[renderer.sharedMaterials.Length];
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = material;
            }
            renderer.sharedMaterials = materials;
        }
    }

    private static Bounds GetBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            return new Bounds(go.transform.position, Vector3.one);
        }
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers)
        {
            bounds.Encapsulate(renderer.bounds);
        }
        return bounds;
    }

    private static void CountTriangles(GameObject go)
    {
        foreach (MeshFilter filter in go.GetComponentsInChildren<MeshFilter>())
        {
            if (filter.sharedMesh != null)
            {
                triangleCount += filter.sharedMesh.triangles.Length / 3;
            }
        }
    }

    private static void MarkStatic(GameObject go)
    {
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
        {
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
        }
    }

    private static Transform NewGroup(string name, Transform parent)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent, false);
        return group;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
    }

    private static Transform FindDeep(Transform root, string name)
    {
        return root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
    }

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T component = go.GetComponent<T>();
        return component != null ? component : go.AddComponent<T>();
    }

    private static float Range(float min, float max)
    {
        return min + (float)random.NextDouble() * (max - min);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
}
