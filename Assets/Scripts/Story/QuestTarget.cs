using System.Collections.Generic;
using UnityEngine;

namespace Collection.Story
{
    // Something a level's story points the player to (QuestPointers), beyond what every level has (its artifacts,
    // its bicycle): someone to go and talk to. Pointed to while `pointed` is set - by whatever runs the level's
    // story (FieldStory) - and the object is on.
    public class QuestTarget : MonoBehaviour
    {
        [Tooltip("How high above this object's place the arrow points, and seeing that counts as seeing it (m).")]
        public float height = 1.8f;
        public Color colour = new Color(0.75f, 0.9f, 1f, 0.95f);
        [System.NonSerialized] public bool pointed;

        public static readonly List<QuestTarget> All = new List<QuestTarget>();

        public Vector3 Point => transform.position + Vector3.up * height;

        void OnEnable()
        {
            All.Add(this);
        }

        void OnDisable()
        {
            All.Remove(this);
        }
    }
}
