using System.Collections;
using Collection.Saving;
using UnityEngine;

namespace Collection.Story
{
    // A level's final boss: a game of the collection that has to be beaten before the next level. It comes once
    // the level is otherwise over (Begin, at the end of its last conversation, in place of StoryDirector.NextLevel):
    //
    //   The screen is black (it is already, at the end of the desert), and a conversation is had on it, once in
    //   a save slot (talk; skipped while its Yarn node is not written yet).
    //
    //   Then the game is offered, with no way back (StoryGames.AskBoss). Beaten, it goes on to the next level
    //   (StoryGames, on its "Game complete" screen).
    //
    // From the moment it begins, the slot remembers that the boss is due (bossDue): left before it is beaten, the
    // level comes back to the black screen and the offer, and not to the level.
    public class LevelBoss : MonoBehaviour
    {
        [Tooltip("The game, by its name in the GameList.")]
        public string game;
        [Tooltip("Says the conversation on the black screen before the game: a trigger of its own, onlyOnce, that does nothing by itself (not playOnTrigger or playOnAwake, no collider).")]
        public NPCTrigger talk;

        Canvas dialogueCanvas;
        int dialogueOrderBefore;

        void Start()
        {
            if (SaveManager.Slot.story.bossDue)
                StartCoroutine(Run());
        }

        // For the end of the level's last conversation.
        public void Begin()
        {
            SaveManager.Slot.story.bossDue = true;
            SaveManager.Save();
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            Main.inst.input.Hold();
            CanvasGroup black = Main.inst.camera.screenFade;
            if (black != null)
                black.alpha = 1f;

            // Whatever was being said is over first (Begin comes at the very end of a conversation), and
            // everything else in a scene just loaded has had its Start.
            yield return null;
            DialogueMan dialogue = Main.inst.dialogue;
            while (dialogue.IsTalking())
                yield return null;

            if (talk != null && !SaveManager.Slot.story.conversations.Contains(talk.conversation))
            {
                var runner = dialogue.dialogueUIMain.dialogueRunner;
                if (runner.YarnProject != null && System.Linq.Enumerable.Contains(runner.YarnProject.NodeNames, talk.conversation))
                {
                    // Over the black, which is drawn over everything else of the level.
                    dialogueCanvas = dialogue.dialogueUIMain.GetComponentInParent<Canvas>().rootCanvas;
                    dialogueOrderBefore = dialogueCanvas.sortingOrder;
                    if (black != null)
                        dialogueCanvas.sortingOrder = black.GetComponentInParent<Canvas>().rootCanvas.sortingOrder + 1;

                    talk.gameObject.SetActive(true);
                    talk.TryStartDialogue();
                    yield return null;
                    while (dialogue.IsTalking())
                        yield return null;

                    dialogueCanvas.sortingOrder = dialogueOrderBefore;
                }
                else
                {
                    Debug.LogWarning($"LevelBoss: the Yarn script has no node \"{talk.conversation}\" yet; straight on to the game.");
                }
            }

            StoryGames.AskBoss(game);
        }
    }
}
