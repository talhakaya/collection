using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;

namespace Collection.Story.EditorTools
{
    // The ocean's five puzzle islands, prototypes (2026-12-18, the user's ideas): Collection > Story > Build Ocean
    // Islands, with the ocean scene open. Takes out "Ocean Islands" if it is there and builds it again, so tune
    // the numbers here, or tune the scene by hand and stop building.
    //
    //   Labyrinth (Garbage People): walls of two colours swapped by plates (PlateMaze). Layout from a solver:
    //     7x7, 4 plates, shortest way in 25 steps with 5 swaps, nowhere to get stuck.
    //   Laser (Slime Fight): mirrors turned to send a beam into three televisions (LaserGrid). Layout from a
    //     solver: 6x6, 6 mirrors (one a decoy), 3 rocks, 12 turns at the least.
    //   Storm (Over-Eating 101): dark and raining; a torch the rain puts out, shelters, four braziers (StormTorch).
    //   Cats (Love's First Week): five cats to herd into a pen (Cat, CatPen).
    //   Flying island (Herbie): a lift up, then down a shaft inside it by ledges, a turning arm and drops; too far
    //     a drop puts you back at a checkpoint (SkyLift, Spinner, FallGuard). Out the bottom into the sea.
    //
    // Each island's root is an OceanIsland (pointed to until its artifact is won). The artifacts are the
    // Artifact prefab dressed in the user's drawn fishing-rod pieces (OceanArtifactModelBuilder: hook, reel, worms,
    // yarn, bobber); their ids are still the islands' names. Materials go in Assets/Story/Ocean and are made
    // only the first time (tune them freely).
    public static class OceanIslandBuilder
    {
        const string Folder = "Assets/Story/Ocean";
        const string RootName = "Ocean Islands";
        const int CaveLayer = 13;
        const int CeilingLayer = 10;

        // Where the islands are (x, z), round the start island (about (0, 45); the fall into the sea is at (0, 0)), and how high the flying one floats.
        // A star pointing down (the user's ask): the labyrinth and laser islands its top points, the storm and cat
        // islands out to the sides, the flying island its bottom point. All about 10 m of sea or more inside the
        // barrier round the level (14 m in from the sea floor's edges: x ±106, z -81..131). The flying
        // island is turned round, so its lift faces the middle.
        static readonly Vector2 MazeAt = new Vector2(-62f, 78f);
        static readonly Vector2 LaserAt = new Vector2(62f, 78f);
        static readonly Vector2 StormAt = new Vector2(68f, -18f);
        static readonly Vector2 CatsAt = new Vector2(-68f, -18f);
        static readonly Vector2 SkyAt = new Vector2(0f, -58f);
        const float SkyYaw = 180f;
        const float SkyHeight = 36f;

        static float level;
        static Material sand, grass, rock, stone, wood, metal, red, blue, plate, mirror, mirrorBack, tvBody, tvOff,
            tvOn, beam, fence, catMat, roof, lamp, sky;
        static Texture2D[] flames;
        static Material flameMaterial, lampFlame, signalOff, signalOn, meterBack, meterFill;
        static StoryDirector director;

        [MenuItem("Collection/Story/Build Ocean Islands")]
        public static void Build()
        {
            Swimming swimming = Object.FindFirstObjectByType<Swimming>();
            director = Object.FindFirstObjectByType<StoryDirector>();
            if (swimming == null || director == null)
            {
                Debug.LogError("Build Ocean Islands: open the ocean scene first (no Swimming or StoryDirector here).");
                return;
            }
            level = swimming.water != null ? swimming.water.position.y : swimming.transform.position.y;

            Materials();
            GameObject old = GameObject.Find(RootName);
            if (old != null)
                Object.DestroyImmediate(old);
            director.artifacts.RemoveAll(a => a == null);

            var root = new GameObject(RootName).transform;
            root.position = new Vector3(0f, level, 0f);
            Maze(root);
            Laser(root);
            Storm(root);
            Cats(root);
            Sky(root);
            PaintSeaFloor(root);

            EditorUtility.SetDirty(director);
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            Debug.Log("Ocean islands built.");
        }

        // ================================================================================================ materials

        static Texture2D Pattern(int n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Textures/Patterns/Cloth{n}_Seamless.png");

        static Material Mat(string name, Color colour, Color shade, Texture pattern = null, float patternSize = 0.5f, bool outline = true, float toon = 1f)
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/Story", "Ocean");
            string path = $"{Folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;
            material = new Material(Shader.Find("Collection/Story/Blocky Pattern")) { name = name };
            material.SetColor("_BaseColor", colour);
            material.SetColor("_ShadeColor", shade);
            if (pattern != null)
            {
                material.SetTexture("_PatternMap", pattern);
                material.SetFloat("_PatternSize", patternSize);
                material.SetFloat("_PatternStrength", 0.6f);
            }
            material.SetFloat("_Toon", toon);
            material.SetFloat("_Outline", outline ? 1f : 0f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Material Unlit(string name, Color colour)
        {
            string path = $"{Folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
            material.SetColor("_BaseColor", colour);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void Materials()
        {
            sand = Mat("Island Sand", new Color(0.93f, 0.84f, 0.62f), new Color(0.8f, 0.68f, 0.48f), Pattern(6), 1.5f, false);
            grass = Mat("Island Grass", new Color(0.55f, 0.75f, 0.4f), new Color(0.38f, 0.58f, 0.3f), Pattern(9), 1.2f, false);
            rock = Mat("Island Rock", new Color(0.55f, 0.53f, 0.56f), new Color(0.38f, 0.36f, 0.42f), Pattern(9), 1.5f, true);
            stone = Mat("Maze Stone", new Color(0.78f, 0.74f, 0.68f), new Color(0.6f, 0.56f, 0.5f), Pattern(1), 0.8f);
            red = Mat("Maze Red", new Color(0.92f, 0.36f, 0.33f), new Color(0.7f, 0.2f, 0.22f), Pattern(1), 0.8f);
            blue = Mat("Maze Blue", new Color(0.35f, 0.55f, 0.95f), new Color(0.2f, 0.33f, 0.72f), Pattern(1), 0.8f);
            plate = Mat("Maze Plate", new Color(1f, 0.85f, 0.3f), new Color(0.8f, 0.6f, 0.15f));
            wood = Mat("Ocean Wood", new Color(0.62f, 0.45f, 0.3f), new Color(0.45f, 0.3f, 0.2f), Pattern(6), 0.6f);
            metal = Mat("Ocean Metal", new Color(0.6f, 0.62f, 0.66f), new Color(0.4f, 0.42f, 0.48f));
            mirror = Mat("Laser Mirror", new Color(0.8f, 0.95f, 1f), new Color(0.55f, 0.75f, 0.9f), null, 0.5f, true, 0.6f);
            mirror.SetFloat("_Smoothness", 0.9f);
            mirrorBack = Mat("Laser Mirror Back", new Color(0.25f, 0.22f, 0.28f), new Color(0.15f, 0.13f, 0.18f));
            tvBody = Mat("Laser TV", new Color(0.45f, 0.4f, 0.36f), new Color(0.3f, 0.26f, 0.24f));
            tvOff = Mat("Laser TV Off", new Color(0.06f, 0.07f, 0.07f), new Color(0.03f, 0.03f, 0.03f), null, 0.5f, false, 0f);
            // The television head's static, on the whole screen: its box (the base map) left out, the body
            // see-through everywhere so the screen shows everywhere.
            tvOn = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Laser TV Static.mat");
            if (tvOn == null)
            {
                tvOn = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Story/TV Noise.mat"));
                tvOn.SetTexture("_BaseMap", null);
                tvOn.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0f));
                tvOn.SetFloat("_Outline", 0f);
                tvOn.SetFloat("_RimStrength", 0f);
                AssetDatabase.CreateAsset(tvOn, Folder + "/Laser TV Static.mat");
            }
            beam = Unlit("Laser Beam", new Color(0.45f, 1f, 0.35f));
            fence = Mat("Cat Fence", new Color(0.85f, 0.75f, 0.6f), new Color(0.6f, 0.5f, 0.38f), Pattern(6), 0.5f);
            catMat = Mat("Cat", Color.white, new Color(0.5f, 0.5f, 0.5f));
            roof = Mat("Storm Roof", new Color(0.55f, 0.4f, 0.32f), new Color(0.38f, 0.26f, 0.2f), Pattern(9), 0.6f);
            lamp = Unlit("Laser Lamp", new Color(1f, 1f, 0.85f));
            signalOff = Unlit("Signal Red", new Color(0.75f, 0.12f, 0.1f));
            signalOn = Unlit("Signal Green", new Color(0.3f, 1f, 0.35f));
            meterBack = Unlit("Torch Meter Back", new Color(0.08f, 0.07f, 0.06f));
            meterFill = Unlit("Torch Meter Fill", new Color(1f, 0.62f, 0.15f));
            sky = Mat("Sky Island", new Color(0.62f, 0.78f, 0.5f), new Color(0.42f, 0.56f, 0.34f), Pattern(9), 1.2f, false);
            flames = new Texture2D[5];
            for (int i = 0; i < 5; i++)
                flames[i] = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Story/Fire/Flame {i + 1}.png");
            flameMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Story/Fire/Flame.mat");
            // The shaft's lamps: the same flames, tinted orange.
            lampFlame = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Lamp Flame.mat");
            if (lampFlame == null)
            {
                lampFlame = new Material(flameMaterial);
                lampFlame.SetColor("_BaseColor", new Color(1f, 0.55f, 0.18f));
                AssetDatabase.CreateAsset(lampFlame, Folder + "/Lamp Flame.mat");
            }
            AssetDatabase.SaveAssets();
        }

        // ================================================================================================ pieces

        static Transform Empty(Transform parent, string name, Vector3 at)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            return go.transform;
        }

        static Transform Box(Transform parent, string name, Vector3 at, Vector3 size, Material material, float yaw = 0f, bool solid = true)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = at;
            box.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
            box.layer = parent.gameObject.layer;
            if (!solid)
                Object.DestroyImmediate(box.GetComponent<Collider>());
            return box.transform;
        }

        static Transform Cylinder(Transform parent, string name, Vector3 at, float radius, float height, Material material, bool solid = true)
        {
            GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cylinder.name = name;
            cylinder.transform.SetParent(parent, false);
            cylinder.transform.localPosition = at + Vector3.up * (height * 0.5f);
            cylinder.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            cylinder.GetComponent<MeshRenderer>().sharedMaterial = material;
            cylinder.layer = parent.gameObject.layer;
            Object.DestroyImmediate(cylinder.GetComponent<Collider>());
            if (solid)
            {
                // A box-ish collider would catch on corners; a mesh one fits.
                var collider = cylinder.AddComponent<MeshCollider>();
                collider.convex = true;
            }
            return cylinder.transform;
        }

        // One of the lumpy rock models (RockBuilder), `size` its rough extent, solid.
        static Transform RockModel(Transform parent, string name, Vector3 at, Vector3 size, int seed, float yaw = float.NaN)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, float.IsNaN(yaw) ? seed * 67f % 360f : yaw, 0f);
            go.transform.localScale = size;
            Mesh mesh = RockBuilder.Load(seed);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = RockBuilder.Material();
            var collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.convex = true;
            return go.transform;
        }

        // A rock model made `size` metres across, high and deep, whatever its mesh's own size (the meshes are
        // about 1.2 m across and only half a metre high: scaled as RockModel does, a tall size came out squat).
        static Transform RockFit(Transform parent, string name, Vector3 at, Vector3 size, int seed, float yaw = float.NaN)
        {
            Vector3 mesh = RockBuilder.Load(seed).bounds.size;
            return RockModel(parent, name, at, new Vector3(size.x / mesh.x, size.y / mesh.y, size.z / mesh.z), seed, yaw);
        }

        static Transform Rock(Transform parent, string name, Vector3 at, Vector3 size, int seed)
        {
            Transform r = Box(parent, name, at + Vector3.up * (size.y * 0.4f), size, rock, seed * 37f % 360f);
            r.localRotation = Quaternion.Euler(seed * 13f % 20f - 10f, seed * 37f % 360f, seed * 7f % 16f - 8f);
            return r;
        }

        // The sea floor (the terrain) painted to show how far land is: sand out to `SandOut` metres past each
        // island's shore (with a soft edge), grass further out, which reads as deep sea through the water (the
        // user's ask). Under the flying island too, round its footprint, as well as round the lift's islet.
        const float SandOut = 15f, SandSoft = 5f;
        const string SandLayer = "Island Sand", DeepLayer = "GrassFieldLayer";

        static void PaintSeaFloor(Transform root)
        {
            Terrain terrain = Terrain.activeTerrain;
            if (terrain == null)
                return;
            TerrainData data = terrain.terrainData;
            int sandAt = System.Array.FindIndex(data.terrainLayers, l => l != null && l.name == SandLayer);
            int deepAt = System.Array.FindIndex(data.terrainLayers, l => l != null && l.name == DeepLayer);
            if (sandAt < 0 || deepAt < 0)
            {
                Debug.LogWarning("Build Ocean Islands: the sea floor's layers were not found; not painted.");
                return;
            }

            // Each shore as a circle: where a piece of land's profile comes down through the water's level.
            var shores = new List<Vector3>();
            foreach (LatheLand land in root.GetComponentsInChildren<LatheLand>())
            {
                if (land.gameObject.name != "Land" || land.profile == null)
                    continue;
                float top = land.transform.position.y - level;
                float shore = 0f;
                for (int i = 1; i < land.profile.Length; i++)
                {
                    Vector2 a = land.profile[i - 1], b = land.profile[i];
                    if (a.y + top >= 0f && b.y + top < 0f)
                    {
                        shore = Mathf.Lerp(a.x, b.x, (a.y + top) / (a.y - b.y));
                        break;
                    }
                }
                if (shore > 0f)
                    shores.Add(new Vector3(land.transform.position.x, land.transform.position.z, shore));
            }
            shores.Add(new Vector3(SkyAt.x, SkyAt.y, 15.6f));

            int size = data.alphamapResolution;
            int layers = data.alphamapLayers;
            var maps = new float[size, size, layers];
            Vector3 origin = terrain.transform.position;
            for (int z = 0; z < size; z++)
            {
                for (int x = 0; x < size; x++)
                {
                    float wx = origin.x + (x + 0.5f) / size * data.size.x;
                    float wz = origin.z + (z + 0.5f) / size * data.size.z;
                    float sand = 0f;
                    foreach (Vector3 c in shores)
                    {
                        float past = new Vector2(wx - c.x, wz - c.y).magnitude - c.z;
                        sand = Mathf.Max(sand, 1f - Mathf.SmoothStep(0f, 1f, (past - (SandOut - SandSoft)) / SandSoft));
                    }
                    maps[z, x, sandAt] = sand;
                    maps[z, x, deepAt] = 1f - sand;
                }
            }
            Undo.RegisterCompleteObjectUndo(data, "Paint sea floor");
            data.SetAlphamaps(0, 0, maps);
            EditorUtility.SetDirty(data);
        }

        // A piece of land: round, the top `top` metres over the water, flat out to `radius`, then a beach down
        // into the sea. Grass islands (`material` not sand) get a sandy beach: the last `BeachWidth` metres of the
        // top and the slope down are a second piece in sand, with the same wobble so the two meet (the user's ask).
        const float BeachWidth = 3f;
        static LatheLand Land(Transform parent, float radius, float top, Material material, int seed, float wobble = 1.2f)
        {
            LatheLand Piece(string pieceName, Material pieceMaterial, Vector2[] profile)
            {
                var go = new GameObject(pieceName, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(parent, false);
                go.layer = parent.gameObject.layer;
                go.GetComponent<MeshRenderer>().sharedMaterial = pieceMaterial;
                var piece = go.AddComponent<LatheLand>();
                piece.profile = profile;
                piece.seed = seed;
                piece.wobble = wobble;
                piece.sides = 64;
                piece.Build();
                return piece;
            }
            var slope = new[]
            {
                new Vector2(radius, top), new Vector2(radius + 3f, top * 0.35f),
                new Vector2(radius + 8f, -1.6f), new Vector2(radius + 14f, -9f), new Vector2(radius + 18f, -24f),
            };
            if (material == sand)
            {
                var whole = new List<Vector2> { new Vector2(0f, top), new Vector2(radius * 0.5f, top) };
                whole.AddRange(slope);
                return Piece("Land", material, whole.ToArray());
            }
            float edge = radius - BeachWidth;
            Piece("Grass", material, new[] { new Vector2(0f, top), new Vector2(edge * 0.5f, top), new Vector2(edge, top) });
            // Named Land: the sea floor's painting looks for the shore in it.
            var beach = new List<Vector2> { new Vector2(edge, top) };
            beach.AddRange(slope);
            return Piece("Land", sand, beach.ToArray());
        }

        static OceanIsland Island(Transform root, string name, Vector2 at, float radius, float height = 0f, float yaw = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(at.x, level + height, at.y);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var target = go.AddComponent<QuestTarget>();
            target.colour = new Color(1f, 0.95f, 0.8f, 0.95f);
            target.height = 3f;
            var island = go.AddComponent<OceanIsland>();
            island.radius = radius;
            return island;
        }

        static NPCTrigger Trigger(Transform parent, string name, Vector3 at, float radius, string prompt, UnityAction action)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var sphere = go.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = radius;
            var trigger = go.AddComponent<NPCTrigger>();
            trigger.prompt = prompt;
            trigger.uiPromptParent = go.transform;
            // A component added from code has its events made only when it is next loaded.
            if (trigger.onActivate == null) trigger.onActivate = new UnityEvent();
            if (trigger.onConversationStart == null) trigger.onConversationStart = new UnityEvent();
            if (trigger.onConversationEnd == null) trigger.onConversationEnd = new UnityEvent();
            UnityEventTools.AddPersistentListener(trigger.onActivate, action);
            return trigger;
        }

        // The artifact models are about life size (the hook 0.3 m); bigger to be seen from the game's camera. The
        // hook more: the maze camera looks at it from nearly straight above, where it is thin.
        static float ArtifactScale(string title) => title == "Hook" ? 2.3f : 1.5f;

        static Artifact MakeArtifact(Transform parent, string id, string title, string game, Vector3 at)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Story/Artifact.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = "Artifact " + title;
            go.transform.localPosition = at;
            var artifact = go.GetComponent<Artifact>();
            artifact.id = id;
            artifact.title = title;
            artifact.game = game;
            // Its model from the user's drawing (OceanArtifactModelBuilder: a prefab named after its title), in place
            // of the prefab's cube.
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Story/Artifacts/{title}.prefab");
            if (model != null && artifact.visual != null)
            {
                artifact.visual.localScale = Vector3.one;
                if (artifact.visual.TryGetComponent(out MeshRenderer cube))
                    cube.enabled = false;
                var dressed = (GameObject)PrefabUtility.InstantiatePrefab(model, artifact.visual);
                dressed.transform.localScale = Vector3.one * ArtifactScale(title);
                foreach (Transform part in dressed.GetComponentsInChildren<Transform>(true))
                    part.gameObject.layer = go.layer;
            }
            // No conversation yet: touching it asks to play straight away.
            var trigger = go.GetComponent<NPCTrigger>();
            if (trigger != null)
                UnityEventTools.AddPersistentListener(trigger.onActivate, artifact.Play);
            director.artifacts.RemoveAll(a => a != null && a.id == id);
            director.artifacts.Add(artifact);
            return artifact;
        }

        // The artifacts' stick (its model), its foot at `foot` (parent's space) and going along `along`.
        const float TorchLength = 1.2f;
        static Transform Stick(Transform parent, Vector3 foot, Vector3 along)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Story/Artifacts/Stick.prefab");
            var stick = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            stick.name = "Torch Stick";
            // The model is 0.9 m long along its up, about its middle.
            float scale = TorchLength / 0.9f;
            stick.transform.localScale = Vector3.one * scale;
            stick.transform.localRotation = Quaternion.FromToRotation(Vector3.up, along);
            stick.transform.localPosition = foot + along.normalized * (TorchLength * 0.5f);
            foreach (Transform part in stick.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = parent.gameObject.layer;
            return stick.transform;
        }

        static Fire MakeFire(Transform parent, string name, Vector3 at, float size, bool withLight = true, Material material = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var fire = go.AddComponent<Fire>();
            fire.drawings = flames;
            fire.material = material != null ? material : flameMaterial;
            fire.count = Mathf.RoundToInt(Mathf.Lerp(5f, 9f, size));
            fire.radius = 0.22f * size;
            fire.size = new Vector2(0.45f, 0.85f) * size;
            fire.rise = 0.12f * size;
            fire.withLight = withLight;
            fire.lightRange = Mathf.Lerp(4f, 8f, size);
            fire.lightIntensity = Mathf.Lerp(2f, 3.5f, size);
            return fire;
        }

        // ================================================================================================ labyrinth

        // From the solver (scratch maze2.py: annealed for long ways that cross most of the cells, with no
        // place, in either colour, from which the goal cannot be reached). h[y][x]: the edge between cells
        // (x, y) and (x+1, y); v[y][x]: between (x, y) and (x, y+1). '#' wall, '.' open, 'r' red, 'b' blue.
        // y = 0 is the south row. The way in (A, seed 6): 74 steps, through 48 of the 49 cells, 8 swaps; the
        // way out once the artifact is won (B, seed 104): 72 steps, 48 cells, 7 swaps.
        static readonly string[] MazeHA = { ".#..br", "#r#..#", "#..#..", "#b.#.r", "r#..r.", "#.#.#r", "...b.#" };
        static readonly string[] MazeVA = { "..r#r..", ".bb.##r", ".r##.#b", ".b####r", "..#.#bb", "b###..." };
        static readonly Vector2Int[] MazePlatesA = { new Vector2Int(0, 6), new Vector2Int(2, 5), new Vector2Int(4, 2), new Vector2Int(6, 0), new Vector2Int(6, 6) };
        static readonly string[] MazeHB = { "#.r#..", ".#br#b", ".#..#b", "#....#", ".#br.#", "..#..#", "b.#b.." };
        static readonly string[] MazeVB = { "..b#b.r", "##.#...", "..###r.", "r##r#b.", "r#.bb#.", ".#rrr#." };
        static readonly Vector2Int[] MazePlatesB = { new Vector2Int(0, 0), new Vector2Int(0, 4), new Vector2Int(1, 6), new Vector2Int(3, 6), new Vector2Int(4, 1) };
        static readonly Vector2Int MazeStart = new Vector2Int(3, 0);
        static readonly Vector2Int MazeGoal = new Vector2Int(3, 3);

        static void Maze(Transform root)
        {
            OceanIsland island = Island(root, "Labyrinth Island (Garbage People)", MazeAt, 26f);
            Transform t = island.transform;
            const float top = 1f;
            Land(t, 17f, top, sand, 11);
            const int n = 7;
            const float cell = 2.6f, height = 2.2f, thick = 0.35f;
            var maze = Empty(t, "Maze", new Vector3(0f, top, 0f)).gameObject.AddComponent<PlateMaze>();
            Transform m = maze.transform;
            maze.stone = stone;
            maze.red = red;
            maze.blue = blue;
            var kindsA = new System.Text.StringBuilder();
            var kindsB = new System.Text.StringBuilder();
            Vector3 Cell(int x, int y) => new Vector3((x - (n - 1) * 0.5f) * cell, 0f, (y - (n - 1) * 0.5f) * cell);

            // One wall for each place either layout has one; what it is in each is kept by the maze.
            void Wall(char a, char b, Vector3 middle, bool alongZ)
            {
                if (a == '.' && b == '.')
                    return;
                char shown = a == '.' ? b : a;
                Material material = shown == 'r' ? red : shown == 'b' ? blue : stone;
                Vector3 size = alongZ ? new Vector3(thick, height, cell - 0.1f) : new Vector3(cell - 0.1f, height, thick);
                Transform wall = Box(m, a == '#' && b == '#' ? "Wall" : "Moving Wall", middle + Vector3.up * (height * 0.5f), size, material);
                maze.walls.Add(wall);
                kindsA.Append(a);
                kindsB.Append(b);
            }

            for (int y = 0; y < n; y++)
                for (int x = 0; x < n - 1; x++)
                    Wall(MazeHA[y][x], MazeHB[y][x], Cell(x, y) + Vector3.right * (cell * 0.5f), true);
            for (int y = 0; y < n - 1; y++)
                for (int x = 0; x < n; x++)
                    Wall(MazeVA[y][x], MazeVB[y][x], Cell(x, y) + Vector3.forward * (cell * 0.5f), false);
            // The outside, open only at the way in.
            for (int i = 0; i < n; i++)
            {
                if (i != MazeStart.x)
                    Wall('#', '#', Cell(i, 0) + Vector3.back * (cell * 0.5f), false);
                Wall('#', '#', Cell(i, n - 1) + Vector3.forward * (cell * 0.5f), false);
                Wall('#', '#', Cell(0, i) + Vector3.left * (cell * 0.5f), true);
                Wall('#', '#', Cell(n - 1, i) + Vector3.right * (cell * 0.5f), true);
            }
            maze.kindsA = kindsA.ToString();
            maze.kindsB = kindsB.ToString();
            // Posts at every corner, so walls meet cleanly.
            for (int y = 0; y <= n; y++)
                for (int x = 0; x <= n; x++)
                    Box(m, "Post", Cell(x, y) - new Vector3(cell, 0f, cell) * 0.5f + Vector3.up * ((height + 0.15f) * 0.5f),
                        new Vector3(thick + 0.1f, height + 0.15f, thick + 0.1f), stone);

            // Plates: the middle has to be stepped on (PlateMaze), the plate a little wider.
            var platesA = new System.Text.StringBuilder();
            var platesB = new System.Text.StringBuilder();
            var plateCells = new List<Vector2Int>(MazePlatesA);
            foreach (Vector2Int p in MazePlatesB)
                if (!plateCells.Contains(p))
                    plateCells.Add(p);
            foreach (Vector2Int p in plateCells)
            {
                maze.plates.Add(Box(m, "Plate", Cell(p.x, p.y) + Vector3.up * 0.03f, new Vector3(1.25f, 0.1f, 1.25f), plate, 0f, false));
                platesA.Append(System.Array.IndexOf(MazePlatesA, p) >= 0 ? '1' : '0');
                platesB.Append(System.Array.IndexOf(MazePlatesB, p) >= 0 ? '1' : '0');
            }
            maze.platesA = platesA.ToString();
            maze.platesB = platesB.ToString();
            maze.plateSize = 1f;
            maze.sink = height + 0.3f;
            maze.halfSize = n * cell * 0.5f + 0.4f;

            // Inside the walls the camera looks steeply down, so the plates are seen (the user's ask).
            Transform mazeCamera = Empty(t, "Maze Camera", new Vector3(0f, top + 14f, -4f));
            var mazeCm = mazeCamera.gameObject.AddComponent<Unity.Cinemachine.CinemachineCamera>();
            var mazeLens = mazeCm.Lens;
            mazeLens.FieldOfView = 45f;
            mazeCm.Lens = mazeLens;
            var mazeLook = mazeCamera.gameObject.AddComponent<MazeCamera>();
            mazeLook.area = m;
            mazeLook.halfSize = n * cell * 0.5f + 0.4f;

            Artifact artifact = MakeArtifact(t, "labyrinth", "Hook", "Garbage People", Cell(MazeGoal.x, MazeGoal.y) + Vector3.up * (top + 1f));
            maze.artifact = artifact;
            island.artifact = artifact;
            island.hideArtifact = false;
            Moments(island, "LabyrinthArrive", artifact.transform, 17f);
            // Once it is won, the walls move for the way out, and it says so.
            var shiftVoice = new GameObject("Walls Moved Voice").AddComponent<NPCTrigger>();
            shiftVoice.transform.SetParent(t, false);
            shiftVoice.transform.localPosition = new Vector3(0f, top + 1f, 0f);
            shiftVoice.conversation = "LabyrinthShifted";
            shiftVoice.prompt = "";
            shiftVoice.uiPromptParent = shiftVoice.transform;
            if (shiftVoice.onActivate == null) shiftVoice.onActivate = new UnityEvent();
            if (shiftVoice.onConversationStart == null) shiftVoice.onConversationStart = new UnityEvent();
            if (shiftVoice.onConversationEnd == null) shiftVoice.onConversationEnd = new UnityEvent();
            maze.shiftVoice = shiftVoice;
        }

        // ================================================================================================ laser

        // From the solver (scratch laser2.py, seed 18443): the lamp west of row 5 shining east.
        // Five televisions, two each side and one at the far end (none at the near end, where the plinth is),
        // the lamp at (-1, 5) shining right. Found by a search over boards (every television reachable, every
        // mirror on the way to one, all mirrors reachable on foot through the rocks): at best 17 turns.
        static readonly (Vector2Int cell, int facing)[] Mirrors =
        {
            (new Vector2Int(3, 5), 0), (new Vector2Int(3, 2), 2), (new Vector2Int(4, 2), 2),
            (new Vector2Int(1, 2), 3), (new Vector2Int(4, 3), 2), (new Vector2Int(1, 3), 0),
        };
        static readonly Vector2Int[] LaserRocks =
        {
            new Vector2Int(0, 0), new Vector2Int(1, 1), new Vector2Int(1, 4), new Vector2Int(2, 1),
            new Vector2Int(2, 4), new Vector2Int(4, 1), new Vector2Int(4, 5), new Vector2Int(5, 0),
        };
        static readonly Vector2Int[] Televisions =
        {
            new Vector2Int(6, 3), new Vector2Int(-1, 3), new Vector2Int(3, 6), new Vector2Int(6, 2), new Vector2Int(-1, 2),
        };

        static void Laser(Transform root)
        {
            OceanIsland island = Island(root, "Laser Island (Slime Fight)", LaserAt, 26f);
            Transform t = island.transform;
            const float top = 1f;
            Land(t, 17f, top, grass, 22);
            const int n = 6;
            const float cell = 3f;
            var grid = Empty(t, "Laser Grid", new Vector3(-n * cell * 0.5f, top, -n * cell * 0.5f)).gameObject.AddComponent<LaserGrid>();
            grid.size = n;
            grid.cell = cell;
            grid.lampCell = new Vector2Int(-1, 5);
            grid.lampWay = new Vector2Int(1, 0);
            grid.island = island;
            Transform g = grid.transform;
            Vector3 Cell(Vector2Int c) => new Vector3((c.x + 0.5f) * cell, 0f, (c.y + 0.5f) * cell);

            // Paving: a slab under each cell, so the square reads as a board.
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    Box(g, "Slab", Cell(new Vector2Int(x, y)) + Vector3.up * 0.02f, new Vector3(cell - 0.12f, 0.06f, cell - 0.12f), stone, 0f, false);

            // The lamp.
            Transform lampAt = Empty(g, "Lamp", Cell(grid.lampCell));
            Cylinder(lampAt, "Lamp Post", Vector3.zero, 0.3f, 0.9f, metal);
            Box(lampAt, "Lamp Head", new Vector3(0f, grid.beamHeight, 0f), new Vector3(0.7f, 0.55f, 0.55f), metal);
            Box(lampAt, "Lamp Glass", new Vector3(0.36f, grid.beamHeight, 0f), new Vector3(0.05f, 0.38f, 0.38f), lamp, 0f, false);

            foreach (var (c, facing) in Mirrors)
            {
                Transform at = Empty(g, "Mirror", Cell(c));
                var mirrorPart = at.gameObject.AddComponent<LaserMirror>();
                mirrorPart.cell = c;
                mirrorPart.facing = facing;
                Cylinder(at, "Mirror Post", Vector3.zero, 0.22f, 0.5f, metal);
                Transform turning = Empty(at, "Turning", Vector3.zero);
                mirrorPart.turning = turning;
                Box(turning, "Mirror Frame", new Vector3(0f, grid.beamHeight, -0.06f), new Vector3(1.7f, 1.5f, 0.1f), mirrorBack);
                Box(turning, "Mirror Glass", new Vector3(0f, grid.beamHeight, 0.01f), new Vector3(1.55f, 1.35f, 0.04f), mirror, 0f, false);
                Trigger(at, "Turn", new Vector3(0f, 1f, 0f), 1.7f, "Turn", mirrorPart.Turn);
                grid.mirrors.Add(mirrorPart);
            }
            int seed = 1;
            foreach (Vector2Int c in LaserRocks)
            {
                grid.rocks.Add(c);
                RockModel(g, "Rock", Cell(c), new Vector3(2.4f, 2.1f, 2.3f), seed++);
            }
            foreach (Vector2Int c in Televisions)
            {
                Transform at = Empty(g, "Television", Cell(c));
                // Facing into the square.
                Vector3 inward = c.x < 0 ? Vector3.right : c.x >= n ? Vector3.left : c.y < 0 ? Vector3.forward : Vector3.back;
                at.localRotation = Quaternion.LookRotation(inward);
                var tv = at.gameObject.AddComponent<LaserTV>();
                tv.cell = c;
                Box(at, "Stand", new Vector3(0f, 0.3f, 0f), new Vector3(1.2f, 0.6f, 0.9f), wood);
                Box(at, "Television Body", new Vector3(0f, grid.beamHeight, -0.1f), new Vector3(1.5f, 1.15f, 1.1f), tvBody);
                Transform screen = Box(at, "Screen", new Vector3(0f, grid.beamHeight, 0.46f), new Vector3(1.15f, 0.85f, 0.04f), tvOff, 0f, false);
                tv.screen = screen.GetComponent<MeshRenderer>();
                tv.off = tvOff;
                tv.on = tvOn;
                var glowGo = Empty(at, "Glow", new Vector3(0f, grid.beamHeight, 1.2f));
                var light = glowGo.gameObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(0.75f, 0.9f, 1f);
                light.range = 5f;
                light.intensity = 2f;
                tv.glow = light;
                grid.televisions.Add(tv);
            }

            var beamGo = Empty(g, "Beam", Vector3.zero);
            var line = beamGo.gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = beam;
            line.useWorldSpace = true;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            grid.beam = line;

            // The artifact comes up on the south side, by the way up from the beach.
            island.artifact = MakeArtifact(t, "laser", "Reel", "Slime Fight", new Vector3(0f, top + 1f, -12.5f));
            island.hideArtifact = true;
            Cylinder(t, "Artifact Plinth", new Vector3(0f, top, -12.5f), 0.9f, 0.3f, stone);
            island.revealGrowing = true;
            // Its reveal is LaserShow's, after the last light.
            Moments(island, "LaserArrive", island.artifact.transform, 17f).showReveal = false;

            // The moments as each television comes on (LaserShow): its camera, and three signal lights behind
            // the plinth that go from red to green, one per television.
            var show = t.gameObject.AddComponent<LaserShow>();
            show.grid = grid;
            show.island = island;
            grid.show = show;
            var showCamera = Empty(t, "Show Camera", new Vector3(0f, 6f, -20f));
            show.view = showCamera.gameObject.AddComponent<Unity.Cinemachine.CinemachineCamera>();
            var showLens = show.view.Lens;
            showLens.FieldOfView = 40f;
            show.view.Lens = showLens;
            showCamera.gameObject.SetActive(false);
            show.lightOff = signalOff;
            show.lightOn = signalOn;
            int count = grid.televisions.Count;
            show.lights = new Renderer[count];
            show.lightGlows = new Light[count];
            for (int i = 0; i < count; i++)
            {
                // Left to right as the show sees them, from the board's side.
                Vector3 at = new Vector3(((count - 1) * 0.5f - i) * 1.25f, top, -14.3f);
                Cylinder(t, "Signal Post", at, 0.12f, 0.85f, metal);
                Transform cube = Box(t, "Signal Light", at + Vector3.up * 1.1f, new Vector3(0.5f, 0.5f, 0.5f), signalOff);
                show.lights[i] = cube.GetComponent<Renderer>();
                var glowGo = Empty(cube, "Glow", Vector3.zero);
                var glow = glowGo.gameObject.AddComponent<Light>();
                glow.type = LightType.Point;
                glow.color = new Color(0.4f, 1f, 0.45f);
                glow.range = 3.5f;
                glow.intensity = 2.5f;
                glow.enabled = false;
                show.lightGlows[i] = glow;
            }
            show.lightsView = Empty(t, "Lights View", new Vector3(2.4f, top + 3.8f, -6.6f));
            show.lightsLookAt = Empty(t, "Lights Look At", new Vector3(0f, top + 1f, -13.4f));
        }

        // ================================================================================================ storm

        static void Storm(Transform root)
        {
            OceanIsland island = Island(root, "Storm Island (Over-Eating 101)", StormAt, 30f);
            Transform t = island.transform;
            const float top = 1f;
            Land(t, 22f, top, grass, 33);

            var weather = t.gameObject.AddComponent<StormWeather>();
            weather.inner = 28f;
            weather.outer = 75f;
            weather.rainMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Story/Materials/Splash.mat");
            Light sun = null;
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
            weather.sun = sun;

            void Shelter(string name, Vector2 at, Vector2 size, float yaw)
            {
                Transform s = Empty(t, name, new Vector3(at.x, top, at.y));
                s.localRotation = Quaternion.Euler(0f, yaw, 0f);
                float h = 2.5f;
                foreach (var corner in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
                    Box(s, "Post", new Vector3(corner.x * (size.x * 0.5f - 0.15f), h * 0.5f, corner.y * (size.y * 0.5f - 0.15f)), new Vector3(0.22f, h, 0.22f), wood);
                Box(s, "Roof", new Vector3(0f, h + 0.12f, 0f), new Vector3(size.x + 0.5f, 0.25f, size.y + 0.5f), roof).gameObject.AddComponent<RoofFade>();
            }

            // Where the torch starts: the campfire under a roof by the beach.
            Shelter("Campfire Shelter", new Vector2(0f, -15f), new Vector2(4f, 4f), 0f);
            Fire campfire = MakeFire(t, "Campfire", new Vector3(0f, top + 0.05f, -15f), 1f);
            Rock(t, "Campfire Stone", new Vector3(0.6f, top - 0.2f, -14.6f), new Vector3(0.4f, 0.3f, 0.4f), 3);
            Rock(t, "Campfire Stone", new Vector3(-0.6f, top - 0.2f, -15.3f), new Vector3(0.4f, 0.3f, 0.4f), 5);

            Shelter("Shelter West", new Vector2(-7f, -9f), new Vector2(3f, 3f), 12f);
            Shelter("Shelter East", new Vector2(7f, -8f), new Vector2(3f, 3f), -8f);
            Shelter("Shelter North West", new Vector2(-10f, 6f), new Vector2(3f, 3f), 20f);
            Shelter("Shelter North East", new Vector2(11f, 6f), new Vector2(3f, 3f), -15f);
            Shelter("Shelter North", new Vector2(2f, 8f), new Vector2(3f, 3f), 5f);
            // The middle: a ring of standing stones, some with stones laid across their tops (as Stonehenge; the
            // user's ask), where the artifact comes up. Wide gaps, so it is seen from any side.
            const int uprights = 7;
            const float ringRadius = 4.2f;
            var uprightAt = new Vector3[uprights];
            for (int i = 0; i < uprights; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / uprights;
                uprightAt[i] = new Vector3(Mathf.Sin(a) * ringRadius, top - 0.1f, Mathf.Cos(a) * ringRadius);
                float yaw = a * Mathf.Rad2Deg;
                RockFit(t, "Standing Stone", uprightAt[i], new Vector3(1.4f, 4f + (i % 3) * 0.3f, 1f), 90 + i, yaw);
            }
            // Lintels across three pairs.
            foreach (int i in new[] { 0, 2, 4 })
            {
                Vector3 a = uprightAt[i], b = uprightAt[(i + 1) % uprights];
                Vector3 mid = (a + b) * 0.5f;
                float yaw = Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg - 90f;
                RockFit(t, "Lintel", new Vector3(mid.x, top + 3.75f, mid.z), new Vector3((a - b).magnitude + 1.2f, 0.75f, 1.1f), 100 + i, yaw);
            }

            var torch = Empty(t, "Torch", Vector3.zero).gameObject.AddComponent<StormTorch>();
            torch.island = island;
            torch.weather = weather;
            Transform stand = Empty(t, "Torch Stand", new Vector3(1.2f, top, -14.2f));
            Box(stand, "Stand Post", new Vector3(0f, 0.45f, 0f), new Vector3(0.18f, 0.9f, 0.18f), wood);
            Transform holder = Empty(stand, "Holder", new Vector3(0f, 0.95f, 0f));
            torch.stand = holder;
            Box(torch.transform, "Stick", new Vector3(0f, 0.25f, 0f), new Vector3(0.06f, 0.55f, 0.06f), wood, 0f, false);
            Box(torch.transform, "Head", new Vector3(0f, 0.55f, 0f), new Vector3(0.11f, 0.12f, 0.11f), roof, 0f, false);
            torch.fire = MakeFire(torch.transform, "Torch Fire", new Vector3(0f, 0.6f, 0f), 0.55f);
            torch.takeTrigger = Trigger(stand, "Take Torch", new Vector3(0f, 1f, 0f), 1.4f, "Take torch", torch.Take);
            // How long it has left in the rain: a bar over it, emptying in the rain and filling under cover.
            Transform meter = Empty(torch.transform, "Meter", Vector3.zero);
            meter.localScale = new Vector3(1.1f, 0.15f, 1f);
            Transform back = Box(meter, "Back", Vector3.zero, new Vector3(1.08f, 1.5f, 0.001f), meterBack, 0f, false);
            Transform fill = Box(meter, "Fill", new Vector3(0f, 0f, -0.01f), new Vector3(1f, 1f, 0.001f), meterFill, 0f, false);
            foreach (Transform bar in new[] { back, fill })
                bar.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            torch.meter = meter;
            torch.meterFill = fill;
            torch.alwaysLit.Add(campfire);

            Vector2[] braziers = { new Vector2(-13f, -3f), new Vector2(13f, -1f), new Vector2(-6f, 13f), new Vector2(9f, 12f) };
            for (int i = 0; i < braziers.Length; i++)
            {
                Transform b = Empty(t, "Brazier " + (i + 1), new Vector3(braziers[i].x, top, braziers[i].y));
                var brazier = b.gameObject.AddComponent<Brazier>();
                Cylinder(b, "Column", Vector3.zero, 0.28f, 0.9f, stone);
                Cylinder(b, "Bowl", new Vector3(0f, 0.9f, 0f), 0.45f, 0.2f, metal);
                Box(b, "Canopy Post", new Vector3(0f, 1.3f, -0.55f), new Vector3(0.12f, 2.6f, 0.12f), wood);
                Box(b, "Canopy", new Vector3(0f, 2.55f, 0f), new Vector3(1.7f, 0.15f, 1.7f), roof).gameObject.AddComponent<RoofFade>();
                brazier.fire = MakeFire(b, "Fire", new Vector3(0f, 1.1f, 0f), 0.7f);
                torch.braziers.Add(brazier);
            }

            int seed = 20;
            // Lone standing stones about the island (rocks to hide behind from nothing, but they look the part).
            foreach (var r in new[] { new Vector2(-16f, 4f), new Vector2(16f, 10f), new Vector2(-3f, -7f), new Vector2(7f, 3.5f), new Vector2(-14f, 12f), new Vector2(14f, -9f) })
                RockFit(t, "Standing Stone", new Vector3(r.x, top - 0.1f, r.y), new Vector3(1.2f, 2.6f + (seed % 3) * 0.5f, 0.9f), seed++);

            island.artifact = MakeArtifact(t, "storm", "Worms", "Over-Eating 101", new Vector3(0f, top + 1f, 0f));
            island.hideArtifact = true;
            IslandMoments stormMoments = Moments(island, "StormArrive", island.artifact.transform, 22f);
            // From high enough to see over the standing stones into the ring.
            stormMoments.viewDistance = 9f;
            stormMoments.viewHeight = 7.5f;
        }

        // ================================================================================================ cats

        static void Cats(Transform root)
        {
            // 15% smaller than first built (the user's ask): the layout below is the old one, shrunk by `k`.
            const float k = 0.85f;
            OceanIsland island = Island(root, "Cat Island (Love's First Week)", CatsAt, 28f * k);
            Transform t = island.transform;
            const float top = 1f;
            Land(t, 20f * k, top, grass, 44);

            // The pen: four metres square, a fence cats can't get over, open to the south with wings that
            // funnel in.
            Transform pen = Empty(t, "Pen", new Vector3(0f, top, 9f * k));
            var catPen = pen.gameObject.AddComponent<CatPen>();
            catPen.island = island;
            const float w = 4f, h = 0.9f, opening = 2f;
            Box(pen, "Fence Back", new Vector3(0f, h * 0.5f, w * 0.5f), new Vector3(w, h, 0.12f), fence);
            Box(pen, "Fence Left", new Vector3(-w * 0.5f, h * 0.5f, 0f), new Vector3(0.12f, h, w), fence);
            Box(pen, "Fence Right", new Vector3(w * 0.5f, h * 0.5f, 0f), new Vector3(0.12f, h, w), fence);
            float side = (w - opening) * 0.5f;
            Box(pen, "Fence Front", new Vector3(-(opening + side) * 0.5f, h * 0.5f, -w * 0.5f), new Vector3(side, h, 0.12f), fence);
            Box(pen, "Fence Front", new Vector3((opening + side) * 0.5f, h * 0.5f, -w * 0.5f), new Vector3(side, h, 0.12f), fence);
            Box(pen, "Wing", new Vector3(-opening * 0.5f - 1.1f, h * 0.5f, -w * 0.5f - 1.2f), new Vector3(0.12f, h, 2.6f), fence, -35f);
            Box(pen, "Wing", new Vector3(opening * 0.5f + 1.1f, h * 0.5f, -w * 0.5f - 1.2f), new Vector3(0.12f, h, 2.6f), fence, 35f);
            Box(pen, "Roof", new Vector3(0f, 1.9f, 0.6f), new Vector3(w + 0.4f, 0.15f, w * 0.7f), roof, 0f, false).gameObject.AddComponent<RoofFade>();
            // A pad for each cat, red until one sits on it, green then.
            catPen.padOff = signalOff;
            catPen.padOn = signalOn;
            for (int i = 0; i < 5; i++)
            {
                Vector3 spot = new Vector3(-1.3f + i * 0.65f, 0.02f, -0.35f - (i % 2) * 0.7f);
                catPen.spots.Add(spot);
                Transform pad = Box(pen, "Pad", spot + Vector3.up * 0.015f, new Vector3(0.5f, 0.03f, 0.5f), signalOff, 0f, false);
                catPen.pads.Add(pad.GetComponent<MeshRenderer>());
            }
            catPen.insideCentre = new Vector3(0f, 0.6f, 0.2f);
            catPen.insideSize = new Vector3(w - 0.3f, 1.6f, w - 0.8f);
            // Put a carried cat down: anywhere in the pen or at its mouth.
            catPen.putTrigger = Trigger(pen, "Put Down", new Vector3(0f, 0.8f, -0.6f), 2.6f, "Put down", catPen.PutIn);
            catPen.putTrigger.gameObject.SetActive(false);

            // Three cats out and about, and two hiding (the user found one hidden by chance, stuck in a bush,
            // and liked looking for it): each under a slab of rock, a little cave the camera can't see into,
            // open to the beach, the cat's tail just out of it.
            Transform caveWest = SlabCave(t, new Vector3(-12f, top, 5.5f), 180f, 70);
            Transform caveEast = SlabCave(t, new Vector3(9.5f, top, -9.5f), 0f, 80);
            Vector3 ringAt = t.InverseTransformPoint(caveWest.TransformPoint(new Vector3(0.75f, 0f, 0f)));
            Vector3 slabAt = t.InverseTransformPoint(caveEast.TransformPoint(new Vector3(0.75f, 0f, 0f)));
            Color[] coats = { new Color(0.95f, 0.6f, 0.28f), new Color(0.2f, 0.2f, 0.22f), new Color(0.92f, 0.9f, 0.86f), new Color(0.6f, 0.58f, 0.6f), new Color(0.75f, 0.55f, 0.38f) };
            Color[] shades = { new Color(0.6f, 0.3f, 0.12f), new Color(0.08f, 0.08f, 0.1f), new Color(0.7f, 0.66f, 0.62f), new Color(0.35f, 0.33f, 0.36f), new Color(0.3f, 0.22f, 0.16f) };
            Vector3[] starts = { new Vector3(-9f, top, -6f), new Vector3(8f, top, -8f), ringAt, new Vector3(12f, top, 3f), slabAt };
            for (int i = 0; i < 5; i++)
            {
                bool hiding = i == 2 || i == 4;
                Vector3 at = hiding ? starts[i] : new Vector3(starts[i].x * k, top, starts[i].z * k);
                var catGo = new GameObject("Cat " + (i + 1) + (hiding ? " (Hiding)" : ""));
                catGo.transform.SetParent(t, false);
                catGo.transform.localPosition = at;
                // A hiding cat faces into its cave.
                catGo.transform.localRotation = Quaternion.Euler(0f, hiding ? (i == 2 ? 90f : 270f) : i * 71f, 0f);
                var cat = catGo.AddComponent<Cat>();
                cat.material = catMat;
                cat.colour = coats[i];
                cat.shade = shades[i];
                cat.pattern = Pattern(1 + i * 2);
                cat.home = t;
                cat.roam = 19f * k;
                cat.scale = 1.4f;
                cat.hiding = hiding;
                cat.grab = Trigger(catGo.transform, "Pick Up", new Vector3(0f, 0.4f, 0f), hiding ? 1.9f : 1.3f, "Pick up", cat.PickUp);
                catPen.cats.Add(cat);
            }

            // Things to get round, all the rock models.
            int seed = 50;
            foreach (var b in new[] { new Vector2(-5f, -2f), new Vector2(6f, 0f), new Vector2(-8f, 12f), new Vector2(9f, 13f), new Vector2(0f, -6f), new Vector2(-14f, -2f), new Vector2(14f, -5f) })
                RockModel(t, "Rock", new Vector3(b.x * k, top - 0.05f, b.y * k), new Vector3(1.8f, 1.3f, 1.6f), seed++);
            foreach (var r in new[] { new Vector2(-3f, 15f), new Vector2(4f, 16f), new Vector2(-11f, -11f) })
                RockModel(t, "Rock", new Vector3(r.x * k, top - 0.05f, r.y * k), new Vector3(1.9f, 1.6f, 1.7f), seed++);

            // On the ground in front of the pen's mouth, coming up out of it once every cat is in (it was over the
            // pen's roof, out of reach).
            island.artifact = MakeArtifact(t, "cats", "Yarn", "Love's First Week", new Vector3(0f, top + 1f, 9f * k - 4.7f));
            island.hideArtifact = true;
            Moments(island, "CatsArrive", island.artifact.transform, 20f * k);
        }

        // The island's moments (IslandMoments): arriving, the artifact unseen speaks (Yarn node `node`, as "???"),
        // looked at from `spot`; and the artifact's coming out, watched.
        static IslandMoments Moments(OceanIsland island, string node, Transform spot, float arriveRadius)
        {
            var moments = island.gameObject.AddComponent<IslandMoments>();
            moments.spot = spot;
            moments.arriveRadius = arriveRadius;
            var camera = Empty(island.transform, "Moments Camera", new Vector3(0f, 6f, -20f));
            moments.view = camera.gameObject.AddComponent<Unity.Cinemachine.CinemachineCamera>();
            var lens = moments.view.Lens;
            lens.FieldOfView = 40f;
            moments.view.Lens = lens;
            camera.gameObject.SetActive(false);
            var voice = new GameObject("Voice").AddComponent<NPCTrigger>();
            voice.transform.SetParent(island.transform, false);
            voice.conversation = node;
            voice.prompt = "";
            voice.uiPromptParent = voice.transform;
            if (voice.onActivate == null) voice.onActivate = new UnityEvent();
            if (voice.onConversationStart == null) voice.onConversationStart = new UnityEvent();
            if (voice.onConversationEnd == null) voice.onConversationEnd = new UnityEvent();
            moments.voice = voice;
            return moments;
        }

        // A slab of rock on three others, a low cave under it open towards +x (turned by `yaw`), for a cat to
        // hide in. Its middle is the returned object's.
        static Transform SlabCave(Transform parent, Vector3 at, float yaw, int seed)
        {
            Transform cave = Empty(parent, "Slab Cave", at);
            cave.localRotation = Quaternion.Euler(0f, yaw, 0f);
            RockModel(cave, "Slab Foot", new Vector3(0f, -0.05f, 1.05f), new Vector3(1.6f, 1.1f, 1f), seed, 0f);
            RockModel(cave, "Slab Foot", new Vector3(0f, -0.05f, -1.05f), new Vector3(1.6f, 1.1f, 1f), seed + 1, 0f);
            RockModel(cave, "Slab Foot", new Vector3(-1.1f, -0.05f, 0f), new Vector3(0.9f, 1.1f, 1.4f), seed + 2, 0f);
            RockModel(cave, "Slab", new Vector3(-0.2f, 0.95f, 0f), new Vector3(2.8f, 0.55f, 3.2f), seed + 3, 0f);
            return cave;
        }

        // ================================================================================================ flying island

        // The shaft's wall: its distance from the middle (m) at a height (local, from the island's top). Its
        // ceiling, round the hole, is high enough to walk under from the landing (-3) right out to the wall. Below
        // its widest it goes straight down to the floor: narrowing even a little, it faced up enough for the
        // character to stand on it, in the air.
        static readonly Vector2[] ShaftWall =
        {
            new Vector2(1.9f, 0f), new Vector2(1.9f, -0.4f), new Vector2(9.6f, -0.5f), new Vector2(10f, -6f),
            new Vector2(10f, -23f),
        };
        const float ShaftFloor = -23f;

        static float WallAt(float y)
        {
            for (int i = 1; i < ShaftWall.Length; i++)
            {
                if (y >= ShaftWall[i].y)
                {
                    float k = Mathf.InverseLerp(ShaftWall[i - 1].y, ShaftWall[i].y, y);
                    return Mathf.Lerp(ShaftWall[i - 1].x, ShaftWall[i].x, k);
                }
            }
            return ShaftWall[ShaftWall.Length - 1].x;
        }

        // A ledge along the shaft's wall, from angle `from` to `to` (degrees, round from +x toward +z), at a
        // height, sticking out `depth` metres.
        static Transform Ledge(Transform parent, string name, float from, float to, float y, float depth)
        {
            float wall = WallAt(y) + 0.25f;
            float middle = (from + to) * 0.5f * Mathf.Deg2Rad;
            float r = wall - depth * 0.5f;
            float length = 2f * r * Mathf.Sin(Mathf.Abs(to - from) * 0.5f * Mathf.Deg2Rad) + 0.6f;
            Vector3 at = new Vector3(Mathf.Cos(middle) * r, y - 0.2f, Mathf.Sin(middle) * r);
            // Long side along the wall: its forward points out from the middle.
            Transform ledge = Box(parent, name, at, new Vector3(length, 0.4f, depth), rock, 0f);
            ledge.localRotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(middle), 0f, Mathf.Sin(middle)));
            return ledge;
        }

        static Transform Checkpoint(Transform parent, string name, float angle, float y, float r)
        {
            float a = angle * Mathf.Deg2Rad;
            Transform point = Empty(parent, name, new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
            point.localRotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)));
            return point;
        }

        static void Sky(Transform root)
        {
            OceanIsland island = Island(root, "Flying Island (Herbie)", SkyAt, 26f, SkyHeight, SkyYaw);
            Transform t = island.transform;

            // The outside: a flat top with the hole in its middle (grass), under it a rocky cone down to a hole
            // at its tip. Two pieces with the same wobble, so they meet at the rim.
            LatheLand Shell(string partName, Material material, Vector2[] profile)
            {
                var go = new GameObject(partName, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(t, false);
                go.GetComponent<MeshRenderer>().sharedMaterial = material;
                var piece = go.AddComponent<LatheLand>();
                piece.profile = profile;
                piece.wobble = 0.6f;
                piece.seed = 5;
                piece.sides = 64;
                piece.Build();
                return piece;
            }
            Shell("Top", sky, new[] { new Vector2(1.9f, 0f), new Vector2(8f, 0f), new Vector2(15f, 0f), new Vector2(15.6f, -1.2f) });
            // Kept a metre or more outside the shaft's wall all the way down: where it came inside it, by the floor,
            // it was solid there and not drawn (the cave view leaves out this layer).
            Shell("Underside", rock, new[]
            {
                new Vector2(15.6f, -1.2f), new Vector2(14f, -5f), new Vector2(12.2f, -14f), new Vector2(11.9f, -20f), new Vector2(11.4f, -23.6f), new Vector2(6.5f, -26.8f), new Vector2(1.6f, -28f),
            });

            // The inside: on the Cave layer, seen with the cave view (CaveZone), lit by its own lamps.
            Transform inside = Empty(t, "Inside", Vector3.zero);
            inside.gameObject.layer = CaveLayer;
            // Its ceiling round the hole on the CaveCeiling layer, which the cave view leaves out (as the desert
            // caves' ceilings), so the camera above sees down into the shaft.
            var ceilingGo = new GameObject("Shaft Ceiling", typeof(MeshFilter), typeof(MeshRenderer));
            ceilingGo.layer = CeilingLayer;
            ceilingGo.transform.SetParent(inside, false);
            ceilingGo.GetComponent<MeshRenderer>().sharedMaterial = rock;
            var ceiling = ceilingGo.AddComponent<LatheLand>();
            ceiling.profile = new[] { ShaftWall[0], ShaftWall[1], ShaftWall[2] };
            ceiling.inward = true;
            ceiling.wobble = 0f;
            ceiling.sides = 64;
            ceiling.Build();
            var wallGo = new GameObject("Shaft", typeof(MeshFilter), typeof(MeshRenderer));
            wallGo.layer = CaveLayer;
            wallGo.transform.SetParent(inside, false);
            wallGo.GetComponent<MeshRenderer>().sharedMaterial = rock;
            var wall = wallGo.AddComponent<LatheLand>();
            var below = new Vector2[ShaftWall.Length - 2];
            System.Array.Copy(ShaftWall, 2, below, 0, below.Length);
            wall.profile = below;
            wall.inward = true;
            wall.wobble = 0f;
            wall.sides = 64;
            wall.Build();
            var floorGo = new GameObject("Floor", typeof(MeshFilter), typeof(MeshRenderer));
            floorGo.layer = CaveLayer;
            floorGo.transform.SetParent(inside, false);
            floorGo.GetComponent<MeshRenderer>().sharedMaterial = sand;
            var floor = floorGo.AddComponent<LatheLand>();
            floor.profile = new[] { new Vector2(1.5f, ShaftFloor), new Vector2(10.2f, ShaftFloor) };
            floor.wobble = 0f;
            floor.sides = 64;
            floor.Build();
            var tubeGo = new GameObject("Way Out", typeof(MeshFilter), typeof(MeshRenderer));
            tubeGo.layer = CaveLayer;
            tubeGo.transform.SetParent(inside, false);
            tubeGo.GetComponent<MeshRenderer>().sharedMaterial = rock;
            var tube = tubeGo.AddComponent<LatheLand>();
            tube.profile = new[] { new Vector2(1.5f, ShaftFloor), new Vector2(1.5f, -28.2f) };
            tube.inward = true;
            tube.wobble = 0f;
            tube.sides = 32;
            tube.Build();

            // Under the hole: a round landing on a beam from the wall.
            Cylinder(inside, "Landing", new Vector3(0f, -3.4f, 0f), 2.6f, 0.4f, stone);
            // Its top a centimetre under the landing's and the ledge's, which it runs into (level, they flickered).
            Box(inside, "Landing Beam", new Vector3(5.8f, -3.21f, 0f), new Vector3(6.6f, 0.4f, 1.4f), stone);
            Ledge(inside, "Ledge A", 0f, 50f, -3f, 2f);
            Ledge(inside, "Ledge B", 44f, 110f, -6f, 1.8f);
            Ledge(inside, "Ledge C", 105f, 165f, -9f, 1.8f);
            Ledge(inside, "Dead End (from A's start)", -60f, -6f, -6.5f, 1.8f);
            // The turning arm: step onto it off C's end when it comes past, off it onto E.
            Transform arm = Empty(inside, "Arm", new Vector3(0f, -12f, 0f));
            arm.gameObject.AddComponent<Spinner>().rate = 18f;
            Cylinder(arm, "Hub", new Vector3(0f, -0.5f, 0f), 1f, 0.7f, metal);
            Box(arm, "Arm Beam", new Vector3(5.25f, -0.15f, 0f), new Vector3(8.5f, 0.3f, 1.4f), wood);
            // A lamp riding its tip, so it is seen coming round in the dark.
            Stick(arm, new Vector3(9.1f, 0f, 0f), Vector3.up);
            var armLamp = Empty(arm, "Arm Lamp", new Vector3(9.1f, TorchLength - 0.22f, 0f));
            var armLight = armLamp.gameObject.AddComponent<Light>();
            armLight.type = LightType.Point;
            armLight.color = new Color(1f, 0.55f, 0.2f);
            armLight.range = 7f;
            armLight.intensity = 5f;
            MakeFire(armLamp, "Flame", Vector3.zero, 1f, false, lampFlame);
            // On the Cave layer, as all the shaft's inside: the cave view draws nothing else (it was left out, unseen).
            foreach (Transform part in arm.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = CaveLayer;
            Ledge(inside, "Ledge E", 250f, 300f, -14.5f, 1.8f);
            Ledge(inside, "Dead End (from E's start)", 200f, 250f, -17f, 1.6f);
            Ledge(inside, "Ledge F", 295f, 350f, -17.5f, 1.8f);
            Ledge(inside, "Ledge G", 345f, 400f, -20.5f, 1.8f);

            var guard = inside.gameObject.AddComponent<FallGuard>();
            guard.zoneCentre = new Vector3(0f, -12f, 0f);
            guard.zoneSize = new Vector3(22f, 24f, 22f);
            guard.floor = ShaftFloor;
            guard.checkpoints.Add(Checkpoint(inside, "Checkpoint Landing", 0f, -3.2f, 0f));
            guard.checkpoints.Add(Checkpoint(inside, "Checkpoint C", 135f, -9f, WallAt(-9f) - 0.9f));
            guard.checkpoints.Add(Checkpoint(inside, "Checkpoint E", 275f, -14.5f, WallAt(-14.5f) - 0.9f));
            guard.checkpoints.Add(Checkpoint(inside, "Checkpoint F", 322f, -17.5f, WallAt(-17.5f) - 0.9f));

            // The cave view inside, and its lamps.
            var zoneGo = Empty(t, "Cave Zone", new Vector3(0f, -12.5f, 0f));
            var box = zoneGo.gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(21f, 23f, 21f); // wider than the shaft (up to 20 m across), so the ledges by its wall count as inside
            var zone = zoneGo.gameObject.AddComponent<CaveZone>();
            Transform lamps = Empty(inside, "Lamps", Vector3.zero);
            lamps.gameObject.layer = CaveLayer;
            zone.onlyInside = lamps.gameObject;
            foreach (var (angle, y) in new[] { (30f, -4f), (140f, -8f), (270f, -13f), (0f, -19f), (180f, -21f) })
            {
                float a = angle * Mathf.Deg2Rad;
                Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                // A torch: a stick held to the wall by a bracket, leaning out from it, the fire on its end.
                Vector3 foot = outward * (WallAt(y) - 0.08f) + Vector3.up * (y + 0.6f);
                Vector3 lean = (Vector3.up * Mathf.Cos(30f * Mathf.Deg2Rad) - outward * Mathf.Sin(30f * Mathf.Deg2Rad)).normalized;
                var torchGo = Empty(lamps, "Torch", foot);
                torchGo.localRotation = Quaternion.LookRotation(outward) ;
                Box(torchGo, "Bracket", new Vector3(0f, 0f, -0.05f), new Vector3(0.22f, 0.3f, 0.12f), metal, 0f, false);
                Stick(lamps, foot, lean);
                // The fire a little down from the end, so that it burns on it (its flames rise from where it is).
                Vector3 tip = foot + lean * (TorchLength - 0.22f);
                var lampGo = Empty(lamps, "Lamp", tip);
                var light = lampGo.gameObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1f, 0.55f, 0.2f);
                light.range = 14f;
                light.intensity = 9f;
                MakeFire(lampGo, "Flame", Vector3.zero, 1.3f, false, lampFlame);
            }
            foreach (Transform part in lamps.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = CaveLayer;

            // Its own camera, looking down the shaft (on with the lamps, over the cave camera).
            var shaftCamera = Empty(lamps, "Shaft Camera", new Vector3(0f, 10f, 0f));
            var shaftCm = shaftCamera.gameObject.AddComponent<Unity.Cinemachine.CinemachineCamera>();
            var shaftLens = shaftCm.Lens;
            shaftLens.FieldOfView = 40f;
            shaftCm.Lens = shaftLens;
            var shaftLook = shaftCamera.gameObject.AddComponent<ShaftCamera>();
            shaftLook.axis = t;
            // What can come between it and the character, below: the landing, its beam, ledges, the arm.
            var seeThrough = new List<Renderer>();
            foreach (Renderer part in inside.GetComponentsInChildren<Renderer>(true))
                if (part.name == "Landing" || part.name == "Landing Beam" || part.name.StartsWith("Ledge")
                    || part.name.StartsWith("Dead End") || part.name == "Hub" || part.name == "Arm Beam")
                    seeThrough.Add(part);
            shaftLook.seeThrough = seeThrough.ToArray();

            // Daylight down through the hole, so the ledges below can be seen from above.
            var shaftLight = Empty(lamps, "Light Through The Hole", new Vector3(0f, 1f, 0f));
            shaftLight.gameObject.layer = CaveLayer;
            shaftLight.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var down = shaftLight.gameObject.AddComponent<Light>();
            down.type = LightType.Spot;
            down.spotAngle = 70f;
            down.innerSpotAngle = 30f;
            down.range = 34f;
            down.intensity = 15f;
            down.color = new Color(0.85f, 0.92f, 1f);
            down.shadows = LightShadows.Soft;

            // The artifact waits on the floor, away from the way out.
            island.artifact = MakeArtifact(t, "flying", "Bobber", "Herbie", new Vector3(Mathf.Cos(2.1f) * 4.6f, ShaftFloor + 1f, Mathf.Sin(2.1f) * 4.6f));
            island.artifact.gameObject.layer = CaveLayer;
            foreach (Transform part in island.artifact.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = CaveLayer;
            island.hideArtifact = false;
            // Arriving is on the lift's islet, at sea level: the voice from up on the island, by the hole.
            Moments(island, "FlyingArrive", Empty(t, "Voice Spot", new Vector3(0f, 0.5f, 0f)), 21f);

            // The way out at the bottom, shut until the artifact has been touched.
            Transform hatchT = Cylinder(inside, "Hatch", new Vector3(0f, ShaftFloor - 0.15f, 0f), 1.75f, 0.2f, metal);
            var hatch = hatchT.gameObject.AddComponent<ShaftHatch>();
            hatch.island = island;
            var artifactTrigger = island.artifact.GetComponent<NPCTrigger>();
            UnityEventTools.AddPersistentListener(artifactTrigger.onActivate, hatch.Open);

            // The islet and the lift, outside the island's south edge.
            Transform islet = Empty(t, "Lift Islet", new Vector3(0f, -SkyHeight, -18.5f));
            Land(islet, 3.5f, 1f, sand, 66, 0.4f);
            var lift = Empty(islet, "Lift", Vector3.zero).gameObject.AddComponent<SkyLift>();
            Box(lift.transform, "Mast", new Vector3(0f, (SkyHeight + 3f) * 0.5f, -1.6f), new Vector3(0.4f, SkyHeight + 3f, 0.4f), metal);
            Box(lift.transform, "Mast Top", new Vector3(0f, SkyHeight + 3f, -0.8f), new Vector3(0.4f, 0.4f, 2f), metal);
            Transform platformT = Empty(lift.transform, "Platform", new Vector3(0f, 1f, 0f));
            Box(platformT, "Floor", new Vector3(0f, -0.1f, 0f), new Vector3(2.4f, 0.2f, 2.4f), wood);
            Box(platformT, "Rail", new Vector3(0f, 0.5f, -1.15f), new Vector3(2.4f, 0.08f, 0.08f), metal, 0f, false);
            Box(platformT, "Rope", new Vector3(0f, 2f, 0f), new Vector3(0.05f, 4f, 0.05f), metal, 0f, false);
            lift.platform = platformT;
            lift.bottom = 1.08f; // a little over the islet's ground (1), not in it: the two would flicker
            lift.top = SkyHeight;
            lift.trigger = Trigger(platformT, "Ride", new Vector3(0f, 1f, 0f), 1.5f, "Ride up", lift.Ride);
            // From the top of the lift onto the island.
            Box(t, "Lift Bridge", new Vector3(0f, -0.1f, -16f), new Vector3(3f, 0.2f, 2.6f), wood);
        }
    }
}
