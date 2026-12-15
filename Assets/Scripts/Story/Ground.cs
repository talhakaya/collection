using UnityEngine;

namespace Collection.Story
{
    // What there is to stand on under a place (Under): one answer for everything that puts something down on the ground
    // (the character getting up after a fall, getting off the bicycle, the bicycle being stood up, a saved place
    // being checked).
    //
    // It is the nearest thing below, not the highest thing there: in a cave the highest is the land over the
    // cave. Triggers are not ground.
    public static class Ground
    {
        // The height of the nearest thing within `reach` metres below `from`. `not`: whose own colliders, and
        // those of everything under them, do not count (the character itself, the bicycle). False when there is
        // nothing.
        public static bool Under(Vector3 from, float reach, LayerMask mask, out float height, params Transform[] not)
        {
            height = float.MinValue;
            foreach (RaycastHit hit in Physics.RaycastAll(from, Vector3.down, reach, mask, QueryTriggerInteraction.Ignore))
            {
                if (hit.point.y <= height || Among(hit.collider.transform, not))
                    continue;
                height = hit.point.y;
            }
            return height > float.MinValue;
        }

        // The height of the land's surface at a place: of the terrain there, wherever it is at the moment (the
        // desert's comes up out of the sea). What is over or under the land - a cave's floor, a rock - is not
        // in it. Far below everything where there is no land.
        public static float Land(Vector3 at)
        {
            foreach (Terrain tile in Terrain.activeTerrains)
            {
                Vector3 corner = tile.transform.position;
                Vector3 size = tile.terrainData.size;
                float x = (at.x - corner.x) / size.x;
                float z = (at.z - corner.z) / size.z;
                if (x < 0f || x > 1f || z < 0f || z > 1f)
                    continue;
                return corner.y + tile.terrainData.GetInterpolatedHeight(x, z);
            }
            return float.MinValue;
        }

        // ---- Water -----------------------------------------------------------------------------------------------

        // The surfaces of still water in the scene (Pond), each a height everywhere: the land under it is wet.
        static readonly System.Collections.Generic.List<Transform> waters = new System.Collections.Generic.List<Transform>();

        public static void AddWater(Transform surface)
        {
            if (!waters.Contains(surface))
                waters.Add(surface);
        }

        public static void RemoveWater(Transform surface)
        {
            waters.Remove(surface);
        }

        // Whether the land at a place is under water, or within `margin` metres over it: a pond's shore, which
        // drops away steeply under the water and is too steep to walk back up.
        public static bool Wet(Vector3 at, float margin = 0.3f)
        {
            if (waters.Count == 0)
                return false;
            float land = Land(at);
            if (land == float.MinValue)
                return false;
            foreach (Transform water in waters)
                if (water != null && water.gameObject.activeInHierarchy && land < water.position.y + margin)
                    return true;
            return false;
        }

        // The nearest place to `at`, along the ground, that is land at least `dryBy` metres over the water, with room
        // to stand (`radius` wide, `height` tall, nothing solid in the way but `not`'s own colliders). `at` itself
        // when it is that already, or when there is no such place within `within` metres. Its height is the land's.
        public static Vector3 Dry(Vector3 at, float radius, float height, float within, float dryBy, params Transform[] not)
        {
            if (!Wet(at, dryBy))
                return at;
            const int Directions = 24;
            for (float r = 0.5f; r <= within; r += 0.5f)
            {
                for (int d = 0; d < Directions; d++)
                {
                    float angle = d * Mathf.PI * 2f / Directions;
                    Vector3 place = at + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * r;
                    if (Wet(place, dryBy))
                        continue;
                    place.y = Land(place);
                    if (Roomy(place, radius, height, not))
                        return place;
                }
            }
            return at;
        }

        // Whether there is room to stand at `feet` (as Dry has it).
        public static bool Room(Vector3 feet, float radius, float height, params Transform[] not) => Roomy(feet, radius, height, not);

        static bool Roomy(Vector3 feet, float radius, float height, Transform[] not)
        {
            Vector3 bottom = feet + Vector3.up * (radius + 0.15f);
            Vector3 top = feet + Vector3.up * Mathf.Max(radius + 0.15f, height - radius);
            foreach (Collider hit in Physics.OverlapCapsule(bottom, top, radius, ~0, QueryTriggerInteraction.Ignore))
                if (!Among(hit.transform, not))
                    return false;
            return true;
        }

        static bool Among(Transform what, Transform[] not)
        {
            foreach (Transform one in not)
                if (one != null && what.IsChildOf(one))
                    return true;
            return false;
        }
    }
}
