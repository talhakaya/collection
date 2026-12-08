using Collection.Saving;
using UnityEngine;

namespace Collection.Story
{
    // A level's final boss: a game of the collection that has to be beaten before the next level. It comes once
    // the level is otherwise over (Begin, at the end of its last conversation, on a black screen):
    //
    //   The story goes to the couch, a scene of its own between levels (TherapySession), and has a session there
    //   (talk). Then the game is offered, with no way back (StoryGames.AskBoss).
    //
    //   Beaten, the slot is at the next level (StoryLevels.MoveOn), and back on the couch first for the session
    //   after it (afterTalk), if there is one; then the next level.
    //
    // The slot keeps all of that (StorySave: bossDue, bossGame, therapy, therapyAfter): left on the way, the story
    // comes back to the couch, not to the level.
    public class LevelBoss : MonoBehaviour
    {
        [Tooltip("The game, by its name in the GameList.")]
        public string game;
        [Tooltip("The Yarn node said on the couch before the game. Skipped while it is not written.")]
        public string talk;
        [Tooltip("The Yarn node said on the couch after the game, before the next level. Empty, or not written: straight on.")]
        public string afterTalk;

        // For the end of the level's last conversation.
        public void Begin()
        {
            StorySave story = SaveManager.Slot.story;
            story.bossDue = true;
            story.bossGame = game;
            story.therapy = talk ?? "";
            story.therapyAfter = afterTalk ?? "";
            SaveManager.Save();
            StoryLevels.Load();
        }
    }
}
