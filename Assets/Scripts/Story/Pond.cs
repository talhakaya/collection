using UnityEngine;

namespace Collection.Story
{
    // Still water: its surface, at this object's height everywhere, makes the land under it wet (Ground.Wet). Whatever
    // puts the character or the bicycle down somewhere (getting up after a fall, getting off or on the bicycle)
    // puts it on the nearest dry land instead of in the water, where the steep shore under the surface would keep
    // it.
    public class Pond : MonoBehaviour
    {
        void OnEnable()
        {
            Ground.AddWater(transform);
        }

        void OnDisable()
        {
            Ground.RemoveWater(transform);
        }
    }
}
