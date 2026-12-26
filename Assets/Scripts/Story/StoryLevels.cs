using Collection.Controls;
using Collection.Saving;
using Collection.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Collection.Story
{
    // The story's levels: one scene each, played in order (GameContext.StoryLevelScenes). Which one a save slot
    // is at is kept in the slot. There is no going back to an earlier one.
    public static class StoryLevels
    {
        public static int Count => GameContext.StoryLevelScenes.Length;

        // The level the slot being played is at.
        public static int Current
        {
            get
            {
                int level = SaveManager.Slot.story.level;
                return level < 0 ? 0 : level >= Count ? Count - 1 : level;
            }
        }

        public static string CurrentName => GameContext.StoryLevelNames[Current];

        // The scene of the slot's level. A level that has no scene in the build yet falls back to the first.
        public static string CurrentScene
        {
            get
            {
                string scene = GameContext.StoryLevelScenes[Current];
                return SceneUtility.GetBuildIndexByScenePath(scene) >= 0 ? scene : GameContext.StoryLevelScenes[0];
            }
        }

        // Whether the slot is between levels, on the couch: a session there is due, or the boss is.
        public static bool OnTheCouch
        {
            get
            {
                StorySave story = SaveManager.Slot.story;
                return (story.bossDue || !string.IsNullOrEmpty(story.therapy))
                    && SceneUtility.GetBuildIndexByScenePath(GameContext.TherapyScene) >= 0;
            }
        }

        // Loads the slot's level, or the couch if that is where it is: on starting or continuing a slot, on coming
        // back from a game, and on going on from either.
        public static void Load()
        {
#if UNITY_EDITOR
            // A level opened and played in the editor while the slot is at another one: back to it, not to the
            // slot's (to try its games without the slot having come that far). Its boss (and the couch) goes on as
            // in the game, though, and on from there to the level after the one played (MoveOn).
            if (EditorLevel != null && !OnTheCouch)
            {
                LoadingScreen.Load(EditorLevel);
                return;
            }
#endif
            LoadingScreen.Load(OnTheCouch ? GameContext.TherapyScene : CurrentScene);
        }

        // In the editor: the level scene being played, when it is not the slot's level (StoryDirector says so as
        // it starts). Forgotten on going on to the next level and on starting the story from the menu.
        public static string EditorLevel { get; private set; }

        // And where the character was in it on leaving for a game (StoryDirector.SavePlace), to come back to
        // there and not to the level's start (the slot keeps the place only for its own level).
        public static bool EditorPlaceKept { get; private set; }
        public static Vector3 EditorPlace { get; private set; }
        public static float EditorFacing { get; private set; }

        public static void PlayingInEditor(string scene, bool slotsLevel)
        {
#if UNITY_EDITOR
            string before = EditorLevel;
            EditorLevel = slotsLevel ? null : scene;
            if (EditorLevel != before)
            {
                EditorPlaceKept = false;
                EditorRaftKept = false;
            }
#endif
        }

        public static void KeepEditorPlace(Vector3 place, float facing)
        {
            if (EditorLevel == null)
                return;
            EditorPlaceKept = true;
            EditorPlace = place;
            EditorFacing = facing;
        }

        // The same for the level's raft (the slot's place for it is only for the slot's level).
        public static bool EditorRaftKept { get; private set; }
        public static Vector3 EditorRaft { get; private set; }
        public static float EditorRaftFacing { get; private set; }

        public static void KeepEditorRaft(Vector3 place, float facing)
        {
            if (EditorLevel == null)
                return;
            EditorRaftKept = true;
            EditorRaft = place;
            EditorRaftFacing = facing;
        }

        public static void ForgetEditorLevel()
        {
            EditorLevel = null;
            EditorPlaceKept = false;
            EditorRaftKept = false;
        }

        // Each time the game starts in the editor, even where its statics are kept from the last time.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetOnStart()
        {
            ForgetEditorLevel();
        }

        // On to the next level, for the end of the cutscene between two. The character starts the new level where
        // it stands in that level's scene. Does nothing on the last level.
        public static void Advance()
        {
            if (MoveOn())
                Load();
        }

        // The slot put at the next level, without loading it yet. False on the last level.
        public static bool MoveOn()
        {
            StorySave story = SaveManager.Slot.story;
            int from = Current;
#if UNITY_EDITOR
            // A level played in the editor while the slot was at another: on from the one played.
            if (EditorLevel != null)
            {
                int played = System.Array.IndexOf(GameContext.StoryLevelScenes, EditorLevel);
                if (played >= 0)
                    from = played;
            }
#endif
            if (from >= Count - 1)
                return false;
            ForgetEditorLevel();
            story.level = from + 1;
            story.placeSaved = false;
            story.bikeSaved = false;
            story.raftSaved = false;
            story.bossDue = false;
            // The session that comes after the boss, if the level has one, before this level is come to.
            story.therapy = story.therapyAfter ?? "";
            story.therapyAfter = "";
            SaveManager.Save();
            return true;
        }
    }
}
