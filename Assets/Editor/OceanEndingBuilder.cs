using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;

namespace Collection.Story.EditorTools
{
    // Sets up the ocean's ending (OceanEnding) in the open ocean scene: Collection > Story > Build Ocean Ending.
    // Made again each time: the root "Ocean Ending" (the ending, its jigsaw, the level's boss, the artifacts'
    // voices) and, on the raft, the "Craft" and "Fish" triggers. Build the ocean artifact models first.
    public static class OceanEndingBuilder
    {
        const string RootName = "Ocean Ending";
        const string Artifacts = "Assets/Story/Artifacts/";

        [MenuItem("Collection/Story/Build Ocean Ending")]
        public static void Build()
        {
            var director = Object.FindFirstObjectByType<StoryDirector>();
            var raft = Object.FindFirstObjectByType<Raft>();
            if (director == null || raft == null)
            {
                Debug.LogError("Build Ocean Ending: open the ocean scene (no StoryDirector or Raft).");
                return;
            }

            GameObject old = GameObject.Find(RootName);
            if (old != null)
                Object.DestroyImmediate(old);
            foreach (string name in new[] { "Craft", "Fish" })
            {
                Transform was = raft.transform.Find(name);
                if (was != null)
                    Object.DestroyImmediate(was.gameObject);
            }

            var root = new GameObject(RootName).transform;
            var ending = root.gameObject.AddComponent<OceanEnding>();
            ending.director = director;
            ending.raft = raft;
            ending.rodPrefab = Load("Fishing Rod");
            ending.junk = new[] { Load("Tyre"), Load("Boot"), Load("Junk TV") };
            // The user's fish, which swallows the character at the end.
            ending.fish = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/fish.png");

            var jigsaw = root.gameObject.AddComponent<OceanJigsaw>();
            jigsaw.shadow = AssetDatabase.LoadAssetAtPath<Material>(Artifacts + "Jigsaw Shadow.mat");
            jigsaw.cursorMaterial = AssetDatabase.LoadAssetAtPath<Material>(Artifacts + "Jigsaw Cursor.mat");
            jigsaw.oar = Load("Oar");
            jigsaw.reel = Load("Reel");
            jigsaw.bobber = Load("Bobber");
            jigsaw.yarn = Load("Yarn");
            jigsaw.hook = Load("Hook");
            jigsaw.rod = ending.rodPrefab;
            // The rod is wide: further back than the field's.
            jigsaw.cameraDistance = 5.2f;
            ending.jigsaw = jigsaw;

            var boss = root.gameObject.AddComponent<LevelBoss>();
            boss.game = "Nykrig";
            boss.talk = "OceanBoss";
            boss.afterTalk = "OceanBossAfter";
            ending.boss = boss;

            ending.allFiveVoice = Voice(root, "All Five Voice", "OceanAllFive");
            ending.tooMuchLand = Voice(root, "Too Much Land Voice", "OceanTooMuchLand");
            ending.firstTalk = Voice(root, "First Cast Voice", "OceanFishing1");
            ending.secondTalk = Voice(root, "Second Cast Voice", "OceanFishing2");

            // On the deck, about its middle; as the oar's Steer trigger is made.
            int layer = raft.steerTrigger != null ? raft.steerTrigger.gameObject.layer : raft.gameObject.layer;
            ending.craftTrigger = Trigger(raft.transform, "Craft", layer, ending.Craft);
            ending.fishTrigger = Trigger(raft.transform, "Fish", layer, ending.Fish);

            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            Debug.Log("Ocean ending built.");
        }

        static GameObject Load(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Artifacts + name + ".prefab");
            if (prefab == null)
                Debug.LogError($"Build Ocean Ending: no {name}.prefab: build the ocean artifact models first.");
            return prefab;
        }

        // An artifact speaking with no prompt and nothing to walk into: started from code.
        static NPCTrigger Voice(Transform parent, string name, string conversation)
        {
            var trigger = new GameObject(name).AddComponent<NPCTrigger>();
            trigger.transform.SetParent(parent, false);
            trigger.conversation = conversation;
            trigger.prompt = "";
            trigger.uiPromptParent = trigger.transform;
            Events(trigger);
            return trigger;
        }

        static NPCTrigger Trigger(Transform raft, string prompt, int layer, UnityAction action)
        {
            var go = new GameObject(prompt);
            go.transform.SetParent(raft, false);
            go.transform.localPosition = new Vector3(0f, 0.8f, 0.4f);
            go.layer = layer;
            var sphere = go.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = 1.7f;
            var trigger = go.AddComponent<NPCTrigger>();
            trigger.prompt = prompt;
            trigger.uiPromptParent = go.transform;
            Events(trigger);
            UnityEventTools.AddPersistentListener(trigger.onActivate, action);
            // Switched on by the ending when it is time.
            go.SetActive(false);
            return trigger;
        }

        // A component added from code has its events made only when it is next loaded.
        static void Events(NPCTrigger trigger)
        {
            if (trigger.onActivate == null) trigger.onActivate = new UnityEvent();
            if (trigger.onConversationStart == null) trigger.onConversationStart = new UnityEvent();
            if (trigger.onConversationEnd == null) trigger.onConversationEnd = new UnityEvent();
        }
    }
}
