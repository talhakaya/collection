using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Yarn.Unity;

namespace Collection.Story
{
    // What Yarn's lines and options are shown with: a name, a line, and a list of options. A line stays until
    // Interact is pressed; an option is chosen with up and down and Interact, or with the mouse.
    //
    // Who is speaking decides how a line looks (speakerStyles): most speak in the box at the bottom with their name;
    // a speaker listed as centred - "God" - is bare text in the middle of the screen, with or without a name. One
    // line can go against its speaker with a tag in the script: #centre or #box at the end of the line.
    //
    // It tells the conversation's NPCTrigger when each line starts and ends and which option was picked, which is
    // where anything that should happen in the scene is hooked up.
    //
    // A line comes up word by word (secondsPerWord, longer after a comma or the end of a sentence), its speaker's
    // voice (voices: short noises) babbling meanwhile: one noise after another with no gap, each at a new random
    // pitch, the last one let finish once the words are all up. A press while it is coming up shows the rest at once
    // (and cuts the babble); the next one moves on.
    //
    // After the user's own DialogueUI, for Yarn Spinner 3 (a presenter with async methods, where version 2 had a
    // view with callbacks).
    public class DialogueUI : DialoguePresenterBase
    {
        public bool shouldLog;
        public CanvasGroup cg;
        public DialogueRunner dialogueRunner;
        public TextMeshProUGUI textName;
        public TextMeshProUGUI textLine;
        public List<TextMeshProUGUI> textOptions;
        public GameObject lineMenu;
        public GameObject optionsMenu;

        [Header("Lines in the middle of the screen")]
        public GameObject centreMenu;
        public TextMeshProUGUI textCentre;
        [Tooltip("Optional: the same words, drawn dark behind the centred text so it reads over anything.")]
        public TextMeshProUGUI textCentreShadow;
        public TextMeshProUGUI textCentreName;
        [Tooltip("Where the options menu goes, in the canvas's units above the bottom of the screen: its bottom edge when the options follow a line in the box...")]
        public float optionsBottomForBox = 312f;
        [Tooltip("...and its top edge when they follow a centred line.")]
        public float optionsTopForCentre = 430f;

        [Serializable]
        public class SpeakerStyle
        {
            [Tooltip("The speaker's name as written in the Yarn script, before the colon.")]
            public string speaker;
            public bool centred = true;
            public bool showName;
        }

        [Tooltip("Speakers whose lines are not shown the usual way (in the box, with the name).")]
        public List<SpeakerStyle> speakerStyles = new List<SpeakerStyle> { new SpeakerStyle { speaker = "God" } };
        [Tooltip("Shown on the line's panel once the line can be moved on.")]
        public GameObject continueHint;
        [Tooltip("The same for a line in the middle of the screen.")]
        public GameObject centreContinueHint;

        [Header("Words coming up")]
        [Tooltip("Seconds between one word and the next. 0: the whole line at once.")]
        public float secondsPerWord = 0.09f;
        [Tooltip("Times as long after a word ending in a comma (or ; :) ...")]
        public float commaPause = 2.5f;
        [Tooltip("...and after one ending a sentence (. ! ? ...).")]
        public float sentencePause = 4f;

        [Serializable]
        public class Voice
        {
            [Tooltip("The speaker's name as written in the Yarn script, before the colon. Empty: anyone without a voice of their own.")]
            public string speaker;
            public List<AudioClip> noises = new List<AudioClip>();
            [Range(0f, 1f)] public float volume = 0.6f;
            public float pitchMin = 0.85f;
            public float pitchMax = 1.2f;
        }
        [Tooltip("The noises a speaker makes as its words come up.")]
        public List<Voice> voices = new List<Voice>();

        [Tooltip("Space between two options (in the canvas's units).")]
        public float optionGap = 10f;

        public Color optionColour = new Color(1f, 1f, 1f, 0.08f);
        public Color optionSelectedColour = new Color(1f, 1f, 1f, 0.95f);
        public Color optionTextColour = new Color(0.92f, 0.92f, 0.92f);
        public Color optionSelectedTextColour = new Color(0.05f, 0.05f, 0.05f);

        [HideInInspector] public bool isActive;
        [HideInInspector] public NPCTrigger currentNpcTrigger;

        // A press does not count for this long after a line or the options come up (real seconds), so the press
        // that brought them up does not also dismiss them.
        const float InputDelay = 0.3f;

        AudioSource voiceSource;
        AudioClip lastNoise;
        int selectedOption;
        int verticalHeld;
        bool lastLineCentred;

        void Awake()
        {
            voiceSource = gameObject.AddComponent<AudioSource>();
            voiceSource.playOnAwake = false;
            voiceSource.spatialBlend = 0f;
            lineMenu.SetActive(false);
            optionsMenu.SetActive(false);
            if (centreMenu != null)
                centreMenu.SetActive(false);
        }

        // How a line is shown: by its speaker, unless the line itself is tagged #centre (or #center) or #box.
        void StyleFor(LocalizedLine line, out bool centred, out bool showName)
        {
            centred = false;
            showName = true;
            string speaker = line.CharacterName;
            if (!string.IsNullOrEmpty(speaker))
            {
                foreach (SpeakerStyle style in speakerStyles)
                {
                    if (style.speaker == speaker)
                    {
                        centred = style.centred;
                        showName = style.showName;
                        break;
                    }
                }
            }

            if (line.Metadata != null)
            {
                foreach (string tag in line.Metadata)
                {
                    if (tag == "centre" || tag == "center")
                        centred = true;
                    else if (tag == "box")
                        centred = false;
                }
            }

            if (centreMenu == null)
                centred = false;
        }

        // Takes the text off the screen while the conversation is still going (for a cutscene in the middle of it).
        public void HideLines()
        {
            lineMenu.SetActive(false);
            optionsMenu.SetActive(false);
            if (centreMenu != null)
                centreMenu.SetActive(false);
        }

        public override YarnTask OnDialogueStartedAsync()
        {
            if (shouldLog) Debug.Log($"{name} DialogueStarted", this);
            isActive = true;
            textName.text = "";
            textLine.text = "";
            DialogueMan.OnDialogueStarted?.Invoke();
            return YarnTask.CompletedTask;
        }

        public override YarnTask OnDialogueCompleteAsync()
        {
            if (shouldLog) Debug.Log($"{name} DialogueComplete", this);
            // Cut off by the scene going (the story left in the middle of a conversation, the application
            // closing): the dialogue runner stops the conversation as it is destroyed, and that is not the
            // conversation having been had. Nothing of its end happens - it is not kept in the save as had, no
            // cutscene's end is run on things already destroyed, no artifact asks whether to play its game.
            if (!gameObject.scene.isLoaded)
            {
                isActive = false;
                currentNpcTrigger = null;
                return YarnTask.CompletedTask;
            }
            lineMenu.SetActive(false);
            optionsMenu.SetActive(false);
            if (centreMenu != null)
                centreMenu.SetActive(false);
            isActive = false;
            NPCTrigger trigger = currentNpcTrigger;
            currentNpcTrigger = null;
            if (trigger != null)
                trigger.OnDialogueComplete();
            DialogueMan.OnDialogueComplete?.Invoke();
            return YarnTask.CompletedTask;
        }

        public override async YarnTask RunLineAsync(LocalizedLine line, LineCancellationToken token)
        {
            if (shouldLog) Debug.Log($"{name} RunLine {line.TextID}", this);
            if (currentNpcTrigger != null)
                currentNpcTrigger.OnLineStart();

            string text = line.TextWithoutCharacterName.Text;
            text = text.Replace("<br>", "\n");
            text = text.Replace("<c>", ":");

            StyleFor(line, out bool centred, out bool showName);
            lastLineCentred = centred;
            string speaker = showName ? line.CharacterName ?? "" : "";
            optionsMenu.SetActive(false);
            lineMenu.SetActive(!centred);
            if (centreMenu != null)
                centreMenu.SetActive(centred);
            if (centred)
            {
                textCentre.text = text;
                if (textCentreShadow != null)
                    textCentreShadow.text = text;
                if (textCentreName != null)
                    textCentreName.text = speaker;
            }
            else
            {
                textName.text = speaker;
                textLine.text = text;
            }
            GameObject hint = centred && centreContinueHint != null ? centreContinueHint : continueHint;
            if (hint != null)
                hint.SetActive(false);

            // Word by word.
            var shown = new List<TextMeshProUGUI>();
            if (centred)
            {
                shown.Add(textCentre);
                if (textCentreShadow != null)
                    shown.Add(textCentreShadow);
            }
            else
                shown.Add(textLine);
            float ready = Time.unscaledTime + InputDelay;
            if (secondsPerWord > 0f)
            {
                Voice voice = VoiceOf(line.CharacterName);
                foreach (TextMeshProUGUI t in shown)
                {
                    t.maxVisibleCharacters = 0;
                    t.ForceMeshUpdate();
                }
                TMP_TextInfo info = shown[0].textInfo;
                int count = info.characterCount;
                int at = 0;
                float next = Time.unscaledTime;
                while (this != null && at < count && !token.NextContentToken.IsCancellationRequested)
                {
                    if (voice != null && !voiceSource.isPlaying)
                        Speak(voice);
                    if (Time.unscaledTime >= ready && (Main.inst.input.interactPressed || Clicked()))
                    {
                        voiceSource.Stop();
                        at = count;
                        ready = Time.unscaledTime + InputDelay;
                        break;
                    }
                    if (Time.unscaledTime >= next)
                    {
                        // The next word: past any spaces, then up to the next space (its punctuation with it).
                        while (at < count && char.IsWhiteSpace(info.characterInfo[at].character))
                            at++;
                        while (at < count && !char.IsWhiteSpace(info.characterInfo[at].character))
                            at++;
                        foreach (TextMeshProUGUI t in shown)
                            t.maxVisibleCharacters = at;
                        char last = at > 0 ? info.characterInfo[at - 1].character : ' ';
                        float wait = secondsPerWord;
                        if (last == '.' || last == '!' || last == '?')
                            wait *= sentencePause;
                        else if (last == ',' || last == ';' || last == ':')
                            wait *= commaPause;
                        next = Time.unscaledTime + wait;
                    }
                    await YarnTask.Yield();
                }
            }
            if (this == null)
                return;
            foreach (TextMeshProUGUI t in shown)
                t.maxVisibleCharacters = 99999;

            while (this != null && !token.NextContentToken.IsCancellationRequested)
            {
                await YarnTask.Yield();
                if (Time.unscaledTime < ready)
                    continue;
                if (hint != null && !hint.activeSelf)
                    hint.SetActive(true);
                if (Main.inst.input.interactPressed || Clicked())
                {
                    UISound.Select();
                    break;
                }
            }

            if (this == null)
                return;
            if (hint != null)
                hint.SetActive(false);
            if (currentNpcTrigger != null)
                currentNpcTrigger.OnLineEnd();
        }

        public override async YarnTask<DialogueOption> RunOptionsAsync(DialogueOption[] dialogueOptions, LineCancellationToken token)
        {
            if (shouldLog) Debug.Log($"{name} RunOptions {dialogueOptions.Length}", this);
            if (continueHint != null)
                continueHint.SetActive(false);
            optionsMenu.SetActive(true);
            int count = Mathf.Min(dialogueOptions.Length, textOptions.Count);
            if (dialogueOptions.Length > textOptions.Count)
                Debug.LogWarning($"{name}: {dialogueOptions.Length} options, but only {textOptions.Count} places to show them.", this);
            // Under a centred line the options hang below the text; otherwise they sit on the box.
            var menu = (RectTransform)optionsMenu.transform;
            float rowHeight = ((RectTransform)textOptions[0].transform.parent).sizeDelta.y;
            float stackHeight = count * rowHeight + (count - 1) * optionGap;
            Vector2 menuPosition = menu.anchoredPosition;
            menuPosition.y = lastLineCentred ? optionsTopForCentre - stackHeight : optionsBottomForBox;
            menu.anchoredPosition = menuPosition;

            for (int i = 0; i < textOptions.Count; i++)
            {
                var row = (RectTransform)textOptions[i].transform.parent;
                row.gameObject.SetActive(i < count);
                if (i >= count)
                    continue;
                textOptions[i].text = dialogueOptions[i].Line.TextWithoutCharacterName.Text;

                // The rows are stacked up from the bottom of the menu, so that however many options there are,
                // the last one sits just above the line.
                Vector2 position = row.anchoredPosition;
                position.y = (count - 1 - i) * (row.sizeDelta.y + optionGap);
                row.anchoredPosition = position;
            }

            selectedOption = 0;
            verticalHeld = Vertical();
            ShowSelection(count);

            int picked = -1;
            float ready = Time.unscaledTime + InputDelay;
            while (this != null && picked < 0 && !token.NextContentToken.IsCancellationRequested)
            {
                await YarnTask.Yield();

                // Up and down, one step for each push.
                int vertical = Vertical();
                if (vertical != verticalHeld)
                {
                    verticalHeld = vertical;
                    if (vertical != 0)
                    {
                        selectedOption = ((selectedOption - vertical) % count + count) % count;
                        UISound.Select();
                    }
                }

                // The mouse: the option under it is the selected one, and a click picks it.
                int under = OptionUnderMouse(count);
                if (under >= 0 && MouseMoved() && under != selectedOption)
                {
                    selectedOption = under;
                    UISound.Select();
                }

                ShowSelection(count);
                if (Time.unscaledTime < ready)
                    continue;
                if (Main.inst.input.interactPressed)
                    picked = selectedOption;
                else if (under >= 0 && Clicked())
                    picked = under;
            }

            if (this == null || picked < 0)
                return null;

            UISound.Press();
            optionsMenu.SetActive(false);
            if (currentNpcTrigger != null)
                currentNpcTrigger.OnOptionSelected(picked);
            return dialogueOptions[picked];
        }

        int Vertical()
        {
            float y = Main.inst.input.navigate.y;
            return y > 0.5f ? 1 : y < -0.5f ? -1 : 0;
        }

        void ShowSelection(int count)
        {
            for (int i = 0; i < count; i++)
            {
                bool selected = i == selectedOption;
                textOptions[i].color = selected ? optionSelectedTextColour : optionTextColour;
                if (textOptions[i].transform.parent.TryGetComponent(out Image back))
                    back.color = selected ? optionSelectedColour : optionColour;
            }
        }

        int OptionUnderMouse(int count)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
                return -1;
            Vector2 position = mouse.position.ReadValue();
            for (int i = 0; i < count; i++)
            {
                var row = (RectTransform)textOptions[i].transform.parent;
                if (RectTransformUtility.RectangleContainsScreenPoint(row, position, null))
                    return i;
            }
            return -1;
        }

        static bool MouseMoved()
        {
            Mouse mouse = Mouse.current;
            return mouse != null && mouse.delta.ReadValue() != Vector2.zero;
        }

        // The speaker's voice, or the one for anyone (no speaker named), or none.
        Voice VoiceOf(string speaker)
        {
            Voice anyone = null;
            foreach (Voice voice in voices)
            {
                if (voice.noises.Count == 0)
                    continue;
                if (!string.IsNullOrEmpty(speaker) && voice.speaker == speaker)
                    return voice;
                if (string.IsNullOrEmpty(voice.speaker))
                    anyone = voice;
            }
            return anyone;
        }

        // One of its noises, at random but not the last one again, at a random pitch.
        void Speak(Voice voice)
        {
            int index = UnityEngine.Random.Range(0, voice.noises.Count);
            if (voice.noises[index] == lastNoise && voice.noises.Count > 1)
                index = (index + UnityEngine.Random.Range(1, voice.noises.Count)) % voice.noises.Count;
            lastNoise = voice.noises[index];
            if (lastNoise == null)
                return;
            voiceSource.pitch = UnityEngine.Random.Range(voice.pitchMin, voice.pitchMax);
            voiceSource.clip = lastNoise;
            voiceSource.volume = voice.volume;
            voiceSource.Play();
        }

        static bool Clicked()
        {
            Mouse mouse = Mouse.current;
            return mouse != null && !Collection.Controls.TaloketoInputManager.Blocked && mouse.leftButton.wasPressedThisFrame;
        }
    }
}
