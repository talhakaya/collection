using System.Collections.Generic;
using System.IO;
using Collection.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Collection.EditorTools
{
    // Builds the grassy field from a drawn map: Assets/Story/Terrain/Field Map.jpg, looked at from above with the
    // top of the picture away from the camera, stretched over all the field's terrain tiles.
    //
    //   dark green   grass, planted (StoryGrassPlanter)
    //   light green  the grass's ground with nothing on it
    //   white        path
    //   blue         water: the land goes down under the ponds' level, which is the same everywhere, and
    //                invisible walls a little way out from every shore keep the character out of it
    //   black        mountain: rises steeply, far above the character, too steep to walk up
    //   pink         a house: walls, a roof and a floor, gone into like a cave (CaveZone)
    //   dark red     a house's door, as a gap in the wall nearest it
    //   yellow       where a game's cube stands (the children of "Artifacts", in the order they come)
    //
    // Collection > Story > Build Field From Map, with the field's scene open. It redoes everything each time, so
    // the map can be drawn again and the field rebuilt from it: the heights, the paint and the grass of every
    // tile, the houses (the object "Village"), and where the cubes are. The other things standing on the land
    // (rocks, ramps, barrels, the bicycle, the villager and the character) are kept where they are across the
    // land and moved up or down with it; any that end up in the water, a mountain or a house are listed in the
    // console.
    public static class StoryFieldBuilder
    {
        const string MapPath = "Assets/Story/Terrain/Field Map.jpg";
        const string TerrainFolder = "Assets/Story/Terrain/Grass/";
        const string MaterialFolder = "Assets/Story/Materials/";
        const string VillageName = "Village";
        const string WaterName = "Ponds";
        static readonly string[] Movable = { "Rocks", "Ramps", "Barrels", "Artifacts" };
        static readonly string[] MovableAlone = { "Villager", "Bicycle", "Player" };

        enum Kind { Grass, Bare, Path, Water, Mountain, House, Door, Cube }

        // The colours drawn with; every pixel is taken to be the nearest of them.
        static readonly (Kind kind, Color32 colour)[] Palette =
        {
            (Kind.Grass, new Color32(59, 64, 34, 255)),
            (Kind.Bare, new Color32(180, 199, 144, 255)),
            (Kind.Path, new Color32(255, 255, 255, 255)),
            (Kind.Water, new Color32(132, 172, 180, 255)),
            (Kind.Mountain, new Color32(0, 0, 0, 255)),
            (Kind.House, new Color32(196, 136, 146, 255)),
            (Kind.Door, new Color32(89, 51, 48, 255)),
            (Kind.Cube, new Color32(243, 229, 128, 255)),
        };

        // Heights, all in metres. The land stands `LandAbove` over the water, with bumps of up to `LandBumps` that
        // are `BumpSize` across, and comes down to just under the water over `ShoreOver`; under the water it goes
        // on down to `WaterDepth` over `DeepOver`, steepest at the shore: about a metre down for each metre out at
        // first, so the water's shallow see-through edge (the water shader's) is a couple of metres wide.
        const float LandAbove = 2.2f, LandBumps = 0.6f, BumpSize = 30f, ShoreOver = 6f, ShoreUnder = 0.4f;
        const float WaterDepth = 4.5f, DeepOver = 8f, PathAbove = 0.8f, CausewaySide = 5f, CausewayFoot = 0.8f;
        // A mountain starts as a cliff, `CliffHeight` high over `CliffOver` (far too steep to walk up, and taller than
        // the character), then goes on up at `Rise` metres a metre, to `MountainHeight` at most, with
        // `MountainBumps` more on top, `MountainBumpSize` across. Behind the cliff it rises less steeply than the
        // camera looks down (45 degrees), or a mountain behind the character would come between it and the camera.
        const float CliffHeight = 3.5f, CliffOver = 1.5f, Rise = 0.75f, MountainHeight = 24f, MountainBumps = 1.5f, MountainBumpSize = 20f;
        // The terrain tiles' own height range, which has to take the mountains.
        const float TerrainBottom = -10f, TerrainHeight = 40f;
        // Grass is planted fully from this far inside the dark green, and less and less of it out into the light
        // green, to none `GrassFade` out; never nearer a path than `PathClearance`, so its patches stay off them.
        const float GrassInset = 0.8f, GrassFade = 3f, PathClearance = 0.8f;
        // The edges of the path and the mountain paint are soft over about this much.
        const float PathEdge = 0.6f, MountainEdge = 1f;
        // How much the drawn edges are rounded: a blur this many pixels either side, done this many times.
        const int SmoothPixels = 2, SmoothPasses = 2;
        // The invisible walls in the water: where it is `WadeDepth` deep, so the character can wade in a little
        // (to about the knees) before being stopped, from `WallBelow` under the water to `WallAbove` over it.
        // Followed along the map every `WallStep` pixels.
        const float WadeDepth = 0.6f, WallBelow = 5f, WallAbove = 12f;
        const int WallStep = 2;
        const string WallsName = "Water Walls", WallLayer = "WaterWall";

        // Houses: wall height and thickness, the door's width and height, and how far the ground around one is
        // levelled.
        const float WallHeight = 4f, Wall = 0.4f, DoorWidth = 2.6f, DoorHeight = 3f, Levelled = 1.5f, LevelledBlend = 3f;
        const float HouseClearance = 2f;
        const float StairsRun = 7f, StairsWidth = 2f, StepRise = 0.3f, StairsHole = 0.65f, StairsLanding = 2f, RoofHouseWide = 6.5f, RoofHouseDeep = 5f;
        // The smallest drawn house or cube, in pixels, so specks left at the edges of other colours are not taken
        // for one.
        const int SmallestHouse = 60, SmallestCube = 15;

        // The map, as kinds, and distances in metres to the edges of the kinds that need them: positive inside,
        // negative outside.
        static int mapWidth, mapHeight;
        static Kind[] map;
        static float[] land, mountain, path, grass;
        static Rect area;
        static float metresPerPixel, water;

        struct House
        {
            public Rect rect;
            public Vector2 door;
        }

        [MenuItem("Collection/Story/Build Field From Map")]
        public static void Build()
        {
            Terrain[] terrains = Terrain.activeTerrains;
            if (terrains.Length == 0)
            {
                Debug.LogError("StoryFieldBuilder: no terrain in the open scene.");
                return;
            }
            if (!File.Exists(MapPath))
            {
                Debug.LogError($"StoryFieldBuilder: no map at {MapPath}.");
                return;
            }
            GameObject waterObject = GameObject.Find(WaterName);
            if (waterObject == null)
            {
                Debug.LogError($"StoryFieldBuilder: no \"{WaterName}\" in the open scene.");
                return;
            }
            water = waterObject.transform.position.y;

            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            foreach (Terrain terrain in terrains)
            {
                Vector3 corner = terrain.transform.position, size = terrain.terrainData.size;
                minX = Mathf.Min(minX, corner.x);
                minZ = Mathf.Min(minZ, corner.z);
                maxX = Mathf.Max(maxX, corner.x + size.x);
                maxZ = Mathf.Max(maxZ, corner.z + size.z);
            }
            area = Rect.MinMaxRect(minX, minZ, maxX, maxZ);

            ReadMap();
            List<House> houses = FindHouses();
            List<Vector2> cubes = FindCubes();

            // Where everything stands above the land now, to keep it there on the new land.
            var standing = new List<(Transform thing, float above)>();
            foreach (string name in Movable)
            {
                GameObject parent = GameObject.Find(name);
                if (parent != null)
                    foreach (Transform child in parent.transform)
                        standing.Add((child, child.position.y - GroundAt(terrains, child.position)));
            }
            foreach (string name in MovableAlone)
            {
                GameObject thing = GameObject.Find(name);
                if (thing != null)
                    standing.Add((thing.transform, thing.transform.position.y - GroundAt(terrains, thing.transform.position)));
            }

            TerrainLayer[] layers =
            {
                AssetDatabase.LoadAssetAtPath<TerrainLayer>(TerrainFolder + "GrassFieldLayer.terrainlayer"),
                Layer("PathLayer", "Assets/Textures/Terrain/Path_Seamless.png", 6f),
                Layer("MountainLayer", "Assets/Textures/Terrain/Mountain_Seamless.png", 16f),
            };

            foreach (Terrain terrain in terrains)
            {
                TerrainData data = terrain.terrainData;
                Undo.RegisterCompleteObjectUndo(data, "Build Field From Map");
                Undo.RecordObject(terrain.transform, "Build Field From Map");
                Vector3 position = terrain.transform.position;
                terrain.transform.position = new Vector3(position.x, TerrainBottom, position.z);
                data.size = new Vector3(data.size.x, TerrainHeight, data.size.z);
                data.terrainLayers = layers;
                Shape(terrain, houses);
                Paint(terrain);
                terrain.Flush();
                EditorUtility.SetDirty(data);
            }

            Undo.IncrementCurrentGroup();
            BuildVillage(houses);
            BuildWaterWalls(houses);
            foreach ((Transform thing, float above) in standing)
            {
                Undo.RecordObject(thing, "Build Field From Map");
                Vector3 at = thing.position;
                thing.position = new Vector3(at.x, GroundAt(terrains, at) + above, at.z);
            }
            PlaceCubes(terrains, cubes, standing);

            StoryGrassPlanter.Plant((x, z) => Grows(x, z, houses));
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(terrains[0].gameObject.scene);

            foreach ((Transform thing, float _) in standing)
            {
                Kind kind = KindAt(thing.position.x, thing.position.z);
                if (kind == Kind.Water || kind == Kind.Mountain || kind == Kind.House || kind == Kind.Door)
                    Debug.LogWarning($"StoryFieldBuilder: {thing.name} is now in {kind}, at {thing.position}.", thing);
            }
            Debug.Log($"StoryFieldBuilder: built {terrains.Length} tiles from the map, {houses.Count} houses, {cubes.Count} cube places.");
        }

        static void ReadMap()
        {
            var texture = new Texture2D(2, 2);
            texture.LoadImage(File.ReadAllBytes(MapPath));
            mapWidth = texture.width;
            mapHeight = texture.height;
            Color32[] pixels = texture.GetPixels32();
            Object.DestroyImmediate(texture);

            var kinds = new Kind[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 c = pixels[i];
                int best = int.MaxValue;
                foreach ((Kind kind, Color32 colour) in Palette)
                {
                    int r = c.r - colour.r, g = c.g - colour.g, b = c.b - colour.b;
                    int distance = r * r + g * g + b * b;
                    if (distance < best)
                    {
                        best = distance;
                        kinds[i] = kind;
                    }
                }
            }

            // Each pixel becomes the commonest kind around it, to lose the odd pixel at the edges between colours
            // (a blur between two colours can be nearest to a third).
            map = new Kind[kinds.Length];
            var counts = new int[Palette.Length];
            for (int y = 0; y < mapHeight; y++)
            {
                for (int x = 0; x < mapWidth; x++)
                {
                    System.Array.Clear(counts, 0, counts.Length);
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                            counts[(int)kinds[Mathf.Clamp(y + dy, 0, mapHeight - 1) * mapWidth + Mathf.Clamp(x + dx, 0, mapWidth - 1)]]++;
                    int most = (int)kinds[y * mapWidth + x];
                    for (int k = 0; k < counts.Length; k++)
                        if (counts[k] > counts[most])
                            most = k;
                    map[y * mapWidth + x] = (Kind)most;
                }
            }

            metresPerPixel = area.width / mapWidth;
            land = Distances(k => k != Kind.Water);
            mountain = Distances(k => k == Kind.Mountain);
            path = Distances(k => k == Kind.Path);
            grass = Distances(k => k == Kind.Grass);
        }

        // How far each pixel is from the edge of where `inside` holds (m), positive inside and negative outside.
        static float[] Distances(System.Func<Kind, bool> inside)
        {
            int count = map.Length;
            var isInside = new bool[count];
            for (int i = 0; i < count; i++)
                isInside[i] = inside(map[i]);
            float[] toOutside = Chamfer(isInside, true);
            float[] toInside = Chamfer(isInside, false);
            var signed = new float[count];
            for (int i = 0; i < count; i++)
                signed[i] = (isInside[i] ? toOutside[i] - 0.5f : 0.5f - toInside[i]) * metresPerPixel;
            Smooth(signed);
            return signed;
        }

        // The edges as drawn go in steps of a pixel, which show on the land as a staircase along a
        // path or a shore. Blurring the distances rounds the steps off; the edges stay where they
        // were drawn, only sharp corners being rounded a little.
        static void Smooth(float[] values)
        {
            var scratch = new float[values.Length];
            for (int pass = 0; pass < SmoothPasses; pass++)
            {
                BoxBlur(values, scratch, true);
                BoxBlur(scratch, values, false);
            }
        }

        // A running average `SmoothPixels` either side, across the map or up it.
        static void BoxBlur(float[] from, float[] to, bool across)
        {
            int w = mapWidth, h = mapHeight, r = SmoothPixels;
            int lines = across ? h : w, length = across ? w : h;
            for (int line = 0; line < lines; line++)
            {
                int Index(int along) => across ? line * w + Mathf.Clamp(along, 0, w - 1) : Mathf.Clamp(along, 0, h - 1) * w + line;
                float sum = 0f;
                for (int k = -r; k <= r; k++)
                    sum += from[Index(k)];
                for (int along = 0; along < length; along++)
                {
                    to[Index(along)] = sum / (2 * r + 1);
                    sum += from[Index(along + r + 1)] - from[Index(along - r)];
                }
            }
        }

        // The distance in pixels from each pixel where isInside is `from` to the nearest where it isn't: two
        // sweeps across the picture, near enough for land.
        static float[] Chamfer(bool[] isInside, bool from)
        {
            const float Straight = 1f, Diagonal = 1.4142f;
            int w = mapWidth, h = mapHeight;
            var d = new float[w * h];
            for (int i = 0; i < d.Length; i++)
                d[i] = isInside[i] == from ? 1e6f : 0f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (d[i] == 0f)
                        continue;
                    if (x > 0) d[i] = Mathf.Min(d[i], d[i - 1] + Straight);
                    if (y > 0)
                    {
                        d[i] = Mathf.Min(d[i], d[i - w] + Straight);
                        if (x > 0) d[i] = Mathf.Min(d[i], d[i - w - 1] + Diagonal);
                        if (x < w - 1) d[i] = Mathf.Min(d[i], d[i - w + 1] + Diagonal);
                    }
                }
            }
            for (int y = h - 1; y >= 0; y--)
            {
                for (int x = w - 1; x >= 0; x--)
                {
                    int i = y * w + x;
                    if (d[i] == 0f)
                        continue;
                    if (x < w - 1) d[i] = Mathf.Min(d[i], d[i + 1] + Straight);
                    if (y < h - 1)
                    {
                        d[i] = Mathf.Min(d[i], d[i + w] + Straight);
                        if (x < w - 1) d[i] = Mathf.Min(d[i], d[i + w + 1] + Diagonal);
                        if (x > 0) d[i] = Mathf.Min(d[i], d[i + w - 1] + Diagonal);
                    }
                }
            }
            return d;
        }

        // The pixels of one colour that touch, each group as its pixels' positions.
        static List<List<Vector2Int>> Groups(System.Func<Kind, bool> of)
        {
            var groups = new List<List<Vector2Int>>();
            var seen = new bool[map.Length];
            var stack = new Stack<Vector2Int>();
            for (int start = 0; start < map.Length; start++)
            {
                if (seen[start] || !of(map[start]))
                    continue;
                var group = new List<Vector2Int>();
                seen[start] = true;
                stack.Push(new Vector2Int(start % mapWidth, start / mapWidth));
                while (stack.Count > 0)
                {
                    Vector2Int p = stack.Pop();
                    group.Add(p);
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int x = p.x + dx, y = p.y + dy;
                            if (x < 0 || y < 0 || x >= mapWidth || y >= mapHeight)
                                continue;
                            int i = y * mapWidth + x;
                            if (seen[i] || !of(map[i]))
                                continue;
                            seen[i] = true;
                            stack.Push(new Vector2Int(x, y));
                        }
                    }
                }
                groups.Add(group);
            }
            return groups;
        }

        // Each pink shape as the rectangle round it, with its door where the dark red in it is.
        static List<House> FindHouses()
        {
            var houses = new List<House>();
            foreach (List<Vector2Int> group in Groups(k => k == Kind.House || k == Kind.Door))
            {
                if (group.Count < SmallestHouse)
                    continue;
                Vector2Int min = group[0], max = group[0];
                Vector2 door = Vector2.zero;
                int doorPixels = 0;
                foreach (Vector2Int p in group)
                {
                    min = Vector2Int.Min(min, p);
                    max = Vector2Int.Max(max, p);
                    if (map[p.y * mapWidth + p.x] == Kind.Door)
                    {
                        door += p;
                        doorPixels++;
                    }
                }
                Vector2 from = ToWorld(min.x, min.y), to = ToWorld(max.x + 1, max.y + 1);
                var house = new House { rect = Rect.MinMaxRect(from.x, from.y, to.x, to.y) };
                // No door drawn: one in the middle of the side toward the camera.
                house.door = doorPixels > 0 ? ToWorld(door.x / doorPixels + 0.5f, door.y / doorPixels + 0.5f) : new Vector2(house.rect.center.x, house.rect.yMin);
                houses.Add(house);
            }
            return houses;
        }

        // The middle of each yellow dot, from the top of the map down.
        static List<Vector2> FindCubes()
        {
            var cubes = new List<Vector2>();
            foreach (List<Vector2Int> group in Groups(k => k == Kind.Cube))
            {
                if (group.Count < SmallestCube)
                    continue;
                Vector2 sum = Vector2.zero;
                foreach (Vector2Int p in group)
                    sum += p;
                cubes.Add(ToWorld(sum.x / group.Count + 0.5f, sum.y / group.Count + 0.5f));
            }
            cubes.Sort((a, b) => b.y.CompareTo(a.y));
            return cubes;
        }

        static Vector2 ToWorld(float px, float py)
        {
            return new Vector2(area.xMin + px / mapWidth * area.width, area.yMin + py / mapHeight * area.height);
        }

        // A value of one of the distance maps at a place, between its pixels.
        static float Sample(float[] values, float x, float z)
        {
            float px = Mathf.Clamp((x - area.xMin) / area.width * mapWidth - 0.5f, 0f, mapWidth - 1.001f);
            float py = Mathf.Clamp((z - area.yMin) / area.height * mapHeight - 0.5f, 0f, mapHeight - 1.001f);
            int x0 = (int)px, y0 = (int)py;
            float fx = px - x0, fy = py - y0;
            int i = y0 * mapWidth + x0;
            float bottom = Mathf.Lerp(values[i], values[i + 1], fx);
            float top = Mathf.Lerp(values[i + mapWidth], values[i + mapWidth + 1], fx);
            return Mathf.Lerp(bottom, top, fy);
        }

        static Kind KindAt(float x, float z)
        {
            int px = Mathf.Clamp(Mathf.FloorToInt((x - area.xMin) / area.width * mapWidth), 0, mapWidth - 1);
            int py = Mathf.Clamp(Mathf.FloorToInt((z - area.yMin) / area.height * mapHeight), 0, mapHeight - 1);
            return map[py * mapWidth + px];
        }

        // Whether grass grows at a place: all of it in the dark green, thinning out over the light green next to
        // it, which of the places there have it being the same each time the field is built.
        static bool Grows(float x, float z, List<House> houses)
        {
            if (Sample(path, x, z) > -PathClearance || Sample(mountain, x, z) > 0f)
                return false;
            // Clear of the walls by more than a plant is wide, so that none leans in through them.
            foreach (House house in houses)
                if (x > house.rect.xMin - HouseClearance && x < house.rect.xMax + HouseClearance
                    && z > house.rect.yMin - HouseClearance && z < house.rect.yMax + HouseClearance)
                    return false;
            float chance = Mathf.InverseLerp(-GrassFade, GrassInset, Sample(grass, x, z));
            float scattered = Mathf.Abs(Mathf.Sin(x * 12.9898f + z * 78.233f) * 43758.5453f) % 1f;
            return scattered < chance * chance;
        }

        static float Height(float x, float z, List<House> houses)
        {
            float landHeight = water + LandAbove + (Mathf.PerlinNoise(x / BumpSize + 41.3f, z / BumpSize + 17.9f) - 0.5f) * 2f * LandBumps;

            // Level under and round the houses, at the land's own height without its bumps.
            float levelled = 0f;
            foreach (House house in houses)
            {
                float dx = Mathf.Max(house.rect.xMin - x, 0f, x - house.rect.xMax);
                float dz = Mathf.Max(house.rect.yMin - z, 0f, z - house.rect.yMax);
                float outside = Mathf.Sqrt(dx * dx + dz * dz);
                levelled = Mathf.Max(levelled, 1f - Mathf.SmoothStep(0f, 1f, (outside - Levelled) / LevelledBlend));
            }
            landHeight = Mathf.Lerp(landHeight, water + LandAbove, levelled);

            float s = Sample(land, x, z);
            float height;
            if (s >= 0f)
            {
                float t = Mathf.Clamp01(s / ShoreOver);
                height = Mathf.Lerp(water - ShoreUnder, landHeight, 1f - (1f - t) * (1f - t));
            }
            else
            {
                float t = Mathf.Clamp01(-s / DeepOver);
                height = water - ShoreUnder - (WaterDepth - ShoreUnder) * (1f - (1f - t) * (1f - t));
            }

            // A path is never under the water: one drawn across it is a causeway, a mound `PathAbove` over the
            // water along the path, its sides sloping down over `CausewaySide` into shallow water as a shore does,
            // so that the water lightens toward it and does not meet a sheer edge.
            // Past its foot it goes on down, a metre for each metre out, so it never lifts the bed of the water
            // around it.
            float fromPath = Mathf.Max(0f, -Sample(path, x, z));
            float causeway = water + PathAbove - (PathAbove + CausewayFoot) * Mathf.SmoothStep(0f, 1f, fromPath / CausewaySide)
                - Mathf.Max(0f, fromPath - CausewaySide);
            height = Mathf.Max(height, causeway);

            float m = Sample(mountain, x, z);
            if (m > 0f)
            {
                float t = Mathf.Clamp01(m / CliffOver);
                float cliff = (1f - (1f - t) * (1f - t)) * CliffHeight;
                float slope = Mathf.Min(Mathf.Max(0f, m - CliffOver) * Rise, MountainHeight - CliffHeight);
                float bumps = Mathf.PerlinNoise(x / MountainBumpSize + 7.1f, z / MountainBumpSize + 93.4f) * MountainBumps;
                height += cliff + slope + bumps * Mathf.Clamp01((m - CliffOver) / 6f);
            }
            return height;
        }

        static void Shape(Terrain terrain, List<House> houses)
        {
            TerrainData data = terrain.terrainData;
            int resolution = data.heightmapResolution;
            Vector3 corner = terrain.transform.position, size = data.size;
            var heights = new float[resolution, resolution];
            for (int iz = 0; iz < resolution; iz++)
            {
                for (int ix = 0; ix < resolution; ix++)
                {
                    float x = corner.x + ix / (resolution - 1f) * size.x;
                    float z = corner.z + iz / (resolution - 1f) * size.z;
                    heights[iz, ix] = Mathf.Clamp01((Height(x, z, houses) - corner.y) / size.y);
                }
            }
            data.SetHeights(0, 0, heights);
        }

        // Grass everywhere (under the water too), the path's ground on the paths and the mountain's on the mountains.
        static void Paint(Terrain terrain)
        {
            TerrainData data = terrain.terrainData;
            int resolution = data.alphamapResolution;
            Vector3 corner = terrain.transform.position, size = data.size;
            var weights = new float[resolution, resolution, 3];
            for (int iz = 0; iz < resolution; iz++)
            {
                for (int ix = 0; ix < resolution; ix++)
                {
                    float x = corner.x + (ix + 0.5f) / resolution * size.x;
                    float z = corner.z + (iz + 0.5f) / resolution * size.z;
                    float rock = Mathf.SmoothStep(0f, 1f, Sample(mountain, x, z) / MountainEdge + 0.5f);
                    float dirt = Mathf.SmoothStep(0f, 1f, Sample(path, x, z) / PathEdge + 0.5f) * (1f - rock);
                    weights[iz, ix, 0] = 1f - rock - dirt;
                    weights[iz, ix, 1] = dirt;
                    weights[iz, ix, 2] = rock;
                }
            }
            data.SetAlphamaps(0, 0, weights);
        }

        static TerrainLayer Layer(string name, string texturePath, float tileSize)
        {
            string path = TerrainFolder + name + ".terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer != null)
                return layer;
            layer = new TerrainLayer
            {
                diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath),
                tileSize = new Vector2(tileSize, tileSize),
                smoothness = 0f,
                metallic = 0f,
            };
            AssetDatabase.CreateAsset(layer, path);
            return layer;
        }

        static Material HouseMaterial(string name, Color colour)
        {
            string path = MaterialFolder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Smoothness", 0f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // Each house: a floor, four walls with a gap for the door in one, a roof, a light, and a CaveZone over its
        // inside, so going in changes the view to the cave view as a cave does. The walls and floor are on the
        // Cave layer, which is all that view draws; the roof and the wall nearest the camera (the south one) are
        // on CaveCeiling, which it leaves out, so the inside can be seen from above and in front.
        static void BuildVillage(List<House> houses)
        {
            GameObject old = GameObject.Find(VillageName);
            if (old != null)
                Undo.DestroyObjectImmediate(old);
            var village = new GameObject(VillageName);
            Undo.RegisterCreatedObjectUndo(village, "Build Field From Map");

            float ground = water + LandAbove;

            // The biggest house (the pub) has stairs up onto its roof and a little house up there.
            int biggest = -1;
            for (int h = 0; h < houses.Count; h++)
                if (biggest < 0 || houses[h].rect.width * houses[h].rect.height > houses[biggest].rect.width * houses[biggest].rect.height)
                    biggest = h;

            for (int h = 0; h < houses.Count; h++)
            {
                Rect r = houses[h].rect;
                Vector2 door = houses[h].door;
                int side = DoorSide(r, door);
                Rect? hole = null;
                Rect top = default;
                if (h == biggest)
                    UpTheStairs(r, side, out hole, out top);

                CaveZone zone = BuildHouse(village.transform, $"House {h + 1}", r, door, side, ground, hole);
                if (h != biggest)
                    continue;
                Transform house = zone.transform.parent;
                BuildStairs(house, r, side, ground);
                if (top.width <= 0f)
                    continue;

                // The little house's door is in the same side as the big one's, in the middle of it.
                Vector2 topDoor = side == 0 ? new Vector2(top.center.x, top.yMin) : side == 1 ? new Vector2(top.center.x, top.yMax)
                    : side == 2 ? new Vector2(top.xMin, top.center.y) : new Vector2(top.xMax, top.center.y);
                CaveZone topZone = BuildHouse(village.transform, $"House {h + 1} Roof", top, topDoor, side, ground + WallHeight + 0.3f, null);

                // Each hidden from inside the other, which the cave view would otherwise draw over or around it.
                zone.hiddenInside = new[] { topZone.transform.parent.gameObject };
                topZone.hiddenInside = new[] { house.gameObject };
            }
        }

        // Which side of the house the door is in: the one its dot is nearest. 0 south, 1 north, 2 west, 3 east.
        static int DoorSide(Rect r, Vector2 door)
        {
            float[] toSide = { door.y - r.yMin, r.yMax - door.y, door.x - r.xMin, r.xMax - door.x };
            int side = 0;
            for (int i = 1; i < toSide.Length; i++)
                if (toSide[i] < toSide[side])
                    side = i;
            return side;
        }

        // The way in through a house's door (into it) and the way to the left of someone going in.
        static void Facing(int side, out Vector2 forward, out Vector2 left)
        {
            forward = side == 0 ? Vector2.up : side == 1 ? Vector2.down : side == 2 ? Vector2.right : Vector2.left;
            left = new Vector2(-forward.y, forward.x);
        }

        // A world rect from one in the house's own terms: across it (to the left, from its middle) and into it
        // (from its middle).
        static Rect HouseRect(Rect r, int side, float acrossFrom, float acrossTo, float inFrom, float inTo)
        {
            Facing(side, out Vector2 forward, out Vector2 left);
            Vector2 a = r.center + left * acrossFrom + forward * inFrom, b = r.center + left * acrossTo + forward * inTo;
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        // How wide (left to right, coming in) and deep (door to back) a house is.
        static void Extent(Rect r, int side, out float wide, out float deep)
        {
            wide = side < 2 ? r.width : r.height;
            deep = side < 2 ? r.height : r.width;
        }

        // The stairs go along the back wall from its middle, climbing to the left, and come up through a hole in
        // the roof over their top part (where there is not head room under it); the little house on the roof
        // takes its back left corner, short of the stairs' top so there is roof to step out onto.
        static void UpTheStairs(Rect r, int side, out Rect? hole, out Rect top)
        {
            Extent(r, side, out float wide, out float deep);
            float back = deep / 2f - Wall;
            float run = Mathf.Min(StairsRun, wide / 2f - Wall - 0.5f);
            hole = HouseRect(r, side, run * (1f - StairsHole), run, back - StairsWidth - 0.4f, back);

            float topFrom = run + StairsLanding, topTo = wide / 2f;
            float topWide = Mathf.Min(RoofHouseWide, topTo - topFrom);
            top = topWide < RoofHouseWide / 2f ? default
                : HouseRect(r, side, topTo - topWide, topTo, deep / 2f - Mathf.Min(RoofHouseDeep, deep - 2f), deep / 2f);
        }

        // Steps to look at, without colliders, and one sloping collider over them to walk up, which a character
        // goes up more smoothly than steps.
        static void BuildStairs(Transform house, Rect r, int side, float ground)
        {
            Extent(r, side, out float wide, out float deep);
            Facing(side, out Vector2 forward, out Vector2 left);
            float back = deep / 2f - Wall;
            float run = Mathf.Min(StairsRun, wide / 2f - Wall - 0.5f);
            float rise = WallHeight + 0.3f;
            int steps = Mathf.Max(2, Mathf.RoundToInt(rise / StepRise));
            float tread = run / steps;
            Material material = HouseMaterial("House Floor", new Color(0.42f, 0.3f, 0.22f));
            int cave = LayerMask.NameToLayer("Cave");

            var stairs = new GameObject("Stairs").transform;
            stairs.SetParent(house, false);
            for (int i = 0; i < steps; i++)
            {
                float height = rise * (i + 1) / steps;
                Rect step = HouseRect(r, side, tread * i, tread * (i + 1), back - StairsWidth, back);
                Box(stairs, $"Step {i + 1}", new Vector3(step.center.x, ground + height / 2f, step.center.y), new Vector3(step.width, height, step.height), material, cave);
                if (i < steps - 1)
                    Object.DestroyImmediate(stairs.GetChild(i).GetComponent<BoxCollider>());
            }

            // Through the front edge of every step, from the floor a step short of the first to the top step,
            // which is stood on as it is.
            Vector2 middle = r.center + left * (run / 2f - tread) + forward * (back - StairsWidth / 2f);
            float length = Mathf.Sqrt(run * run + rise * rise);
            var ramp = new GameObject("Ramp");
            ramp.layer = cave;
            ramp.transform.SetParent(stairs, false);
            ramp.transform.rotation = Quaternion.LookRotation(new Vector3(left.x, 0f, left.y)) * Quaternion.Euler(-Mathf.Atan2(rise, run) * Mathf.Rad2Deg, 0f, 0f);
            ramp.transform.position = new Vector3(middle.x, ground + rise / 2f, middle.y) - ramp.transform.up * 0.1f;
            ramp.AddComponent<BoxCollider>().size = new Vector3(StairsWidth, 0.2f, length);
        }

        // A house: a floor, four walls with a gap for the door in one, a roof (with a hole in it, if there is one),
        // a light, and a CaveZone over its inside, so going in changes the view to the cave view as a cave does.
        static CaveZone BuildHouse(Transform village, string name, Rect r, Vector2 door, int side, float ground, Rect? hole)
        {
            Material wall = HouseMaterial("House Wall", new Color(0.77f, 0.53f, 0.57f));
            Material roof = HouseMaterial("House Roof", new Color(0.55f, 0.33f, 0.36f));
            Material floor = HouseMaterial("House Floor", new Color(0.42f, 0.3f, 0.22f));
            int cave = LayerMask.NameToLayer("Cave"), ceiling = LayerMask.NameToLayer("CaveCeiling");

            var house = new GameObject(name).transform;
            house.SetParent(village, false);
            house.position = new Vector3(r.center.x, ground, r.center.y);

            Box(house, "Floor", new Vector3(r.center.x, ground - 0.1f, r.center.y), new Vector3(r.width, 0.3f, r.height), floor, cave);
            Rect over = Rect.MinMaxRect(r.xMin - 0.3f, r.yMin - 0.3f, r.xMax + 0.3f, r.yMax + 0.3f);
            foreach (Rect piece in Around(over, hole))
                Box(house, "Roof", new Vector3(piece.center.x, ground + WallHeight + 0.15f, piece.center.y), new Vector3(piece.width, 0.3f, piece.height), roof, ceiling);

            WallAlongX(house, "South Wall", r.xMin, r.xMax, r.yMin + Wall / 2f, ground, side == 0 ? door.x : (float?)null, wall, ceiling);
            WallAlongX(house, "North Wall", r.xMin, r.xMax, r.yMax - Wall / 2f, ground, side == 1 ? door.x : (float?)null, wall, cave);
            WallAlongZ(house, "West Wall", r.yMin + Wall, r.yMax - Wall, r.xMin + Wall / 2f, ground, side == 2 ? door.y : (float?)null, wall, cave);
            WallAlongZ(house, "East Wall", r.yMin + Wall, r.yMax - Wall, r.xMax - Wall / 2f, ground, side == 3 ? door.y : (float?)null, wall, cave);

            var inside = new GameObject("Inside");
            inside.transform.SetParent(house, false);
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(inside.transform, false);
            light.transform.position = new Vector3(r.center.x, ground + WallHeight - 1f, r.center.y);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.75f, 0.5f);
            light.intensity = 4f;
            light.range = Mathf.Max(r.width, r.height) * 0.75f + 3f;
            light.shadows = LightShadows.None;

            var zone = new GameObject("Cave Zone");
            zone.transform.SetParent(house, false);
            zone.transform.position = new Vector3(r.center.x, ground + WallHeight / 2f, r.center.y);
            var box = zone.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(r.width - Wall * 2f, WallHeight, r.height - Wall * 2f);
            var caveZone = zone.AddComponent<CaveZone>();
            caveZone.onlyInside = inside;
            return caveZone;
        }

        // A rect in pieces around a hole in it: the strips either side of the hole, and above and below it.
        static IEnumerable<Rect> Around(Rect whole, Rect? hole)
        {
            if (hole == null)
            {
                yield return whole;
                yield break;
            }
            Rect h = hole.Value;
            yield return Rect.MinMaxRect(whole.xMin, whole.yMin, h.xMin, whole.yMax);
            yield return Rect.MinMaxRect(h.xMax, whole.yMin, whole.xMax, whole.yMax);
            yield return Rect.MinMaxRect(h.xMin, whole.yMin, h.xMax, h.yMin);
            yield return Rect.MinMaxRect(h.xMin, h.yMax, h.xMax, whole.yMax);
        }

        // Invisible walls a little way out into every water, along its shore: the line where the land is
        // `WadeDepth` under the water, found a square of the map at a time (marching squares) and stood up as a
        // wall of upright quads, both ways round so that it stops from either side. From the land's heights
        // rather than the drawing, so that it follows the water as it is, a causeway's sloping sides and all. One
        // mesh collider, on its own layer (WaterWall), so that something that should go on the water - a boat -
        // can be let through.
        static void BuildWaterWalls(List<House> houses)
        {
            // How far above the wading depth the land is, at every `WallStep`th pixel of the map.
            int across = (mapWidth - 1) / WallStep + 1, up = (mapHeight - 1) / WallStep + 1;
            var above = new float[across * up];
            for (int gy = 0; gy < up; gy++)
            {
                for (int gx = 0; gx < across; gx++)
                {
                    Vector2 at = ToWorld(gx * WallStep + 0.5f, gy * WallStep + 0.5f);
                    above[gy * across + gx] = Height(at.x, at.y, houses) - (water - WadeDepth);
                }
            }

            GameObject old = GameObject.Find(WallsName);
            if (old != null)
                Undo.DestroyObjectImmediate(old);

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            float bottom = water - WallBelow, top = water + WallAbove;
            var crossings = new List<Vector2>(4);
            for (int cy = 0; cy < up - 1; cy++)
            {
                for (int cx = 0; cx < across - 1; cx++)
                {
                    // The square's corners, round from bottom left, and how far each is past the line.
                    Vector2Int[] corners = { new Vector2Int(cx, cy), new Vector2Int(cx + 1, cy), new Vector2Int(cx + 1, cy + 1), new Vector2Int(cx, cy + 1) };
                    crossings.Clear();
                    for (int e = 0; e < 4; e++)
                    {
                        Vector2Int a = corners[e], b = corners[(e + 1) % 4];
                        float va = above[a.y * across + a.x], vb = above[b.y * across + b.x];
                        if ((va > 0f) == (vb > 0f))
                            continue;
                        Vector2 at = Vector2.Lerp(a, b, va / (va - vb)) * WallStep;
                        crossings.Add(ToWorld(at.x + 0.5f, at.y + 0.5f));
                    }
                    for (int c = 0; c + 1 < crossings.Count; c += 2)
                        AddWall(vertices, triangles, crossings[c], crossings[c + 1], bottom, top);
                }
            }

            var mesh = new Mesh { name = WallsName, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            string path = TerrainFolder + "WaterWalls.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                saved = mesh;
            }
            else
            {
                saved.Clear();
                saved.indexFormat = mesh.indexFormat;
                saved.SetVertices(vertices);
                saved.SetTriangles(triangles, 0);
                saved.RecalculateBounds();
                EditorUtility.SetDirty(saved);
                Object.DestroyImmediate(mesh);
            }

            var walls = new GameObject(WallsName);
            Undo.RegisterCreatedObjectUndo(walls, "Build Field From Map");
            int layer = LayerMask.NameToLayer(WallLayer);
            if (layer >= 0)
                walls.layer = layer;
            else
                Debug.LogWarning($"StoryFieldBuilder: no layer called \"{WallLayer}\"; the water walls are on Default.");
            walls.AddComponent<MeshCollider>().sharedMesh = saved;
        }

        static void AddWall(List<Vector3> vertices, List<int> triangles, Vector2 from, Vector2 to, float bottom, float top)
        {
            int at = vertices.Count;
            vertices.Add(new Vector3(from.x, bottom, from.y));
            vertices.Add(new Vector3(to.x, bottom, to.y));
            vertices.Add(new Vector3(to.x, top, to.y));
            vertices.Add(new Vector3(from.x, top, from.y));
            triangles.AddRange(new[] { at, at + 1, at + 2, at, at + 2, at + 3, at, at + 2, at + 1, at, at + 3, at + 2 });
        }

        // A wall from x0 to x1 at z, with a door gap at `door` along it if there is one.
        static void WallAlongX(Transform house, string name, float x0, float x1, float z, float ground, float? door, Material material, int layer)
        {
            foreach ((float from, float to, float bottom) in Pieces(x0, x1, door))
                Box(house, name, new Vector3((from + to) / 2f, ground + (bottom + WallHeight) / 2f, z), new Vector3(to - from, WallHeight - bottom, Wall), material, layer);
        }

        static void WallAlongZ(Transform house, string name, float z0, float z1, float x, float ground, float? door, Material material, int layer)
        {
            foreach ((float from, float to, float bottom) in Pieces(z0, z1, door))
                Box(house, name, new Vector3(x, ground + (bottom + WallHeight) / 2f, (from + to) / 2f), new Vector3(Wall, WallHeight - bottom, to - from), material, layer);
        }

        // A wall's pieces along it: the whole of it, or the two sides of a door and the bit above it.
        static IEnumerable<(float from, float to, float bottom)> Pieces(float from, float to, float? door)
        {
            if (door == null || to - from < DoorWidth + 1f)
            {
                yield return (from, to, 0f);
                yield break;
            }
            float middle = Mathf.Clamp(door.Value, from + DoorWidth / 2f + 0.5f, to - DoorWidth / 2f - 0.5f);
            yield return (from, middle - DoorWidth / 2f, 0f);
            yield return (middle + DoorWidth / 2f, to, 0f);
            yield return (middle - DoorWidth / 2f, middle + DoorWidth / 2f, DoorHeight);
        }

        static void Box(Transform parent, string name, Vector3 centre, Vector3 size, Material material, int layer)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.layer = layer;
            box.transform.SetParent(parent, false);
            box.transform.position = centre;
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        // The cubes on the yellow dots, as high above the ground as each stood before.
        static void PlaceCubes(Terrain[] terrains, List<Vector2> places, List<(Transform thing, float above)> standing)
        {
            GameObject parent = GameObject.Find("Artifacts");
            if (parent == null)
                return;
            int count = Mathf.Min(places.Count, parent.transform.childCount);
            for (int i = 0; i < count; i++)
            {
                Transform cube = parent.transform.GetChild(i);
                float above = standing.Find(s => s.thing == cube).above;
                var at = new Vector3(places[i].x, 0f, places[i].y);
                at.y = GroundAt(terrains, at) + above;
                cube.position = at;
            }
            if (places.Count != parent.transform.childCount)
                Debug.LogWarning($"StoryFieldBuilder: the map has {places.Count} cube places and there are {parent.transform.childCount} cubes; {count} placed.");
        }

        static float GroundAt(Terrain[] terrains, Vector3 at)
        {
            foreach (Terrain terrain in terrains)
            {
                Vector3 corner = terrain.transform.position, size = terrain.terrainData.size;
                if (at.x >= corner.x && at.x <= corner.x + size.x && at.z >= corner.z && at.z <= corner.z + size.z)
                    return corner.y + terrain.terrainData.GetInterpolatedHeight((at.x - corner.x) / size.x, (at.z - corner.z) / size.z);
            }
            return at.y;
        }
    }
}
