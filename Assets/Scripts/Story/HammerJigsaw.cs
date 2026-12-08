using System.Collections;
using System.Collections.Generic;
using Collection.Controls;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Collection.Story
{
    // Before the hammer game's blows: the artifacts are put together into the hammer, as a jigsaw.
    //
    // On black, high over the character, the hammer's shape lies flat (its shadow: the hard bit on the stick, the
    // glue bottle beside them with its blob on the joint, as in the drawing), and the three pieces lie about it,
    // turned this way and that. A cursor (the left stick, WASD or the mouse) picks a piece up (Interact, or the
    // mouse button) and puts it down again; held, it turns in the picture's plane (the shoulders, Z and X, the
    // right stick or the mouse wheel). Put down near enough its place and the right way up, it snaps into it.
    // The pieces rock to and fro about the upright a little, for the look of it only.
    //
    // With all three in: the glue squeezes, the bottle goes, and the hard bit and the stick are the hammer (it
    // is built the same way, so nothing moves). The hammer then turns round to face the character and comes
    // down to it, as the view comes down to the hammer game's own.
    //
    // The board is the hammer's own space (ArtifactModelBuilder): x is to the hammer's back, the face is at -x,
    // and it is seen from +z, so its face is on the right, as drawn.
    public class HammerJigsaw : MonoBehaviour
    {
        public GameObject stick;
        public GameObject hardBit;
        public GameObject glue;
        [Tooltip("The shadow the pieces fill: drawn flat and unlit.")]
        public Material shadow;
        [Tooltip("The shadow of a piece held near enough its place to snap.")]
        public Color shadowNear = new Color(0.32f, 0.32f, 0.36f);
        public Material cursorMaterial;

        [Header("Layout")]
        [Tooltip("How far above the hammer's place the board is (m): out of sight of the character.")]
        public float above = 30f;
        public float cameraDistance = 4.6f;
        public float fieldOfView = 34f;
        public int priority = 60;
        [Tooltip("Where the pieces start, in the picture (m from its middle: right, up).")]
        public Vector2 stickStart = new Vector2(-1.5f, 0.05f);
        public Vector2 hardBitStart = new Vector2(1.45f, 0.6f);
        public Vector2 glueStart = new Vector2(1.5f, -0.65f);

        [Header("Play")]
        [Tooltip("How near its place, and how near the right way up, a piece has to be put to snap (m, degrees).")]
        public float snapDistance = 0.2f;
        public float snapAngle = 25f;
        public float cursorSpeed = 1.6f;
        [Tooltip("Degrees a second held, and a notch of the mouse wheel.")]
        public float turnSpeed = 150f;
        public float wheelStep = 15f;
        [Tooltip("How far the pieces rock about the upright (degrees), and how fast.")]
        public float wobble = 15f;
        public float wobbleSpeed = 1.3f;

        [Header("Coming down")]
        public float comeDownTime = 2.2f;

        public string grabWord = "GRAB";
        public string dropWord = "DROP";
        public string turnWord = "TURN";

        class Piece
        {
            public Transform root, rocking, shadow;
            public Vector3 target;
            public bool upsideDownToo;
            public Bounds bounds;
            public bool placed;
            public float phase;
            public List<Material> shadowMaterials = new List<Material>();
        }

        Transform board;
        readonly List<Piece> pieces = new List<Piece>();
        // The middle of the picture, on the board.
        Vector2 middle;

        // Runs the jigsaw, then brings `hammer` (made, switched off) to its place by the character, at `waiting`
        // turned `facing`, as the view comes down to where `view` is. Into the world (the view is the
        // conversation's, before the hammer game): out of the black as it starts down. Otherwise (the view is the
        // hammer game's own, on black): staying on black.
        public IEnumerator Play(Transform hammer, Vector3 waiting, Quaternion facing, UnityEngine.Pose view, int layer, bool intoTheWorld)
        {
            // The board: above the hammer's place, turned round so that the hammer on it faces the other way
            // (seen from the side the hammer game's camera is on).
            Quaternion turned = facing * Quaternion.Euler(0f, 180f, 0f);
            board = new GameObject("Hammer Jigsaw").transform;
            board.SetPositionAndRotation(waiting + Vector3.up * above, turned);

            Piece hardBitPiece = AddPiece(hardBit, Vector3.zero, false, layer);
            Piece stickPiece = AddPiece(stick, StickPlace(), true, layer);
            Piece gluePiece = AddPiece(glue, GluePlace(), false, layer);
            middle = new Vector2(0f, -0.43f);
            Scatter(stickPiece, stickStart);
            Scatter(hardBitPiece, hardBitStart);
            Scatter(gluePiece, glueStart);

            // The view: square on to the board.
            var cameraObject = new GameObject("CM Jigsaw Camera");
            cameraObject.SetActive(false);
            var camera = cameraObject.AddComponent<CinemachineCamera>();
            LensSettings lens = camera.Lens;
            lens.FieldOfView = fieldOfView;
            camera.Lens = lens;
            camera.Priority = new PrioritySettings { Enabled = true, Value = priority };
            Vector3 lookAt = board.TransformPoint(new Vector3(0f, middle.y, 0f));
            Vector3 from = board.TransformPoint(new Vector3(0f, middle.y, cameraDistance));
            cameraObject.transform.SetPositionAndRotation(from, Quaternion.LookRotation(lookAt - from, Vector3.up));
            // Only the character's layer, on black (what the pieces are on).
            Main.inst.camera.EnterStudio(cameraObject);

            Transform cursor = MakeCursor(layer);
            TextMeshProUGUI words = MakeWords();

            // Play.
            Vector2 at = middle;
            Piece held = null;
            float since = 0f;
            Vector2 mouseWas = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            while (!pieces.TrueForAll(p => p.placed))
            {
                since += Time.deltaTime;
                InputMan input = Main.inst.input;

                // The cursor: the mouse where it has moved, else the stick or the keys.
                Mouse mouse = Mouse.current;
                bool mouseMoved = false;
                if (mouse != null)
                {
                    Vector2 now = mouse.position.ReadValue();
                    mouseMoved = (now - mouseWas).sqrMagnitude > 1f;
                    mouseWas = now;
                    if (mouseMoved && Camera.main != null)
                    {
                        Ray ray = Camera.main.ScreenPointToRay(now);
                        var plane = new Plane(board.forward, board.position);
                        if (plane.Raycast(ray, out float along))
                            at = Picture(board.InverseTransformPoint(ray.GetPoint(along)));
                    }
                }
                if (!mouseMoved)
                    at += input.navigate * (cursorSpeed * Time.deltaTime);
                float halfHigh = cameraDistance * Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.95f;
                float halfWide = halfHigh * (Camera.main != null ? Camera.main.aspect : 16f / 9f);
                at.x = Mathf.Clamp(at.x, middle.x - halfWide, middle.x + halfWide);
                at.y = Mathf.Clamp(at.y, middle.y - halfHigh, middle.y + halfHigh);
                cursor.localPosition = Board(at) + Vector3.forward * 0.35f;

                // Picked up and put down.
                bool button = since > 0.3f && (input.interactPressed || (mouse != null && mouse.leftButton.wasPressedThisFrame));
                bool released = held != null && mouse != null && mouse.leftButton.wasReleasedThisFrame && held != null && mouseHeld;
                if (button && held == null)
                {
                    held = Under(at);
                    mouseHeld = mouse != null && mouse.leftButton.wasPressedThisFrame;
                    if (held != null)
                    {
                        grabbedAt = Picture(held.root.localPosition) - at;
                        UISound.PickUp();
                    }
                }
                else if ((button && !mouseHeld) || released)
                {
                    UISound.Drop();
                    Drop(held);
                    held = null;
                }

                if (held != null)
                {
                    // Turned: clockwise in the picture for the right shoulder, X, the stick right, the wheel down.
                    float turn = input.rotate;
                    Keyboard keys = Keyboard.current;
                    Gamepad pad = Gamepad.current;
                    if ((keys != null && keys.xKey.isPressed) || (pad != null && pad.rightShoulder.isPressed))
                        turn += 1f;
                    if ((keys != null && keys.zKey.isPressed) || (pad != null && pad.leftShoulder.isPressed))
                        turn -= 1f;
                    float angle = -Mathf.Clamp(turn, -1f, 1f) * turnSpeed * Time.deltaTime;
                    if (mouse != null)
                        angle += Mathf.Sign(mouse.scroll.ReadValue().y) * (Mathf.Abs(mouse.scroll.ReadValue().y) > 0.01f ? wheelStep : 0f);
                    held.root.localRotation = Quaternion.AngleAxis(angle, Vector3.forward) * held.root.localRotation;
                    Vector3 place = Board(at + grabbedAt);
                    held.root.localPosition = new Vector3(place.x, place.y, 0.15f);
                }

                foreach (Piece piece in pieces)
                {
                    piece.phase += Time.deltaTime * wobbleSpeed;
                    piece.rocking.localRotation = Quaternion.Euler(0f, Mathf.Sin(piece.phase) * wobble, 0f);
                    piece.rocking.localScale = Vector3.one * (piece == held ? 1.05f : 1f);
                    if (!piece.placed)
                        Tint(piece, piece == held && Fits(piece) ? shadowNear : shadow.color);
                }

                words.text = InputPrompts.Format(held == null
                    ? $"{Main.inst.dialogue.promptButton} {grabWord}"
                    : $"{Main.inst.dialogue.promptButton} {dropWord}     {{<Keyboard>/z|<Gamepad>/leftShoulder}} {{<Keyboard>/x|<Gamepad>/rightShoulder}} {turnWord}", out bool _);
                yield return null;
            }
            Destroy(words.gameObject);
            Destroy(cursor.gameObject);

            // Done. The rocking settles.
            for (float t = 0f; t < 0.35f; t += Time.deltaTime)
            {
                foreach (Piece piece in pieces)
                    piece.rocking.localRotation = Quaternion.Slerp(piece.rocking.localRotation, Quaternion.identity, t / 0.35f);
                yield return null;
            }

            // The glue squeezed, and the bottle off.
            Transform bottle = gluePiece.root;
            Vector3 bottleScale = bottle.localScale;
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                float squeeze = Mathf.Sin(t / 0.3f * Mathf.PI);
                bottle.localScale = Vector3.Scale(bottleScale, new Vector3(1f + 0.12f * squeeze, 1f - 0.15f * squeeze, 1f + 0.12f * squeeze));
                yield return null;
            }
            Vector3 bottleFrom = bottle.localPosition;
            for (float t = 0f; t < 0.4f; t += Time.deltaTime)
            {
                float gone = t / 0.4f;
                bottle.localPosition = bottleFrom + Vector3.Scale(new Vector3(-1.2f, 0.4f, 0f), Vector3.one * (gone * gone));
                bottle.localScale = bottleScale * (1f - gone);
                yield return null;
            }

            // The hammer, where the hard bit and the stick are, and in with a little too much.
            hammer.SetParent(board, false);
            hammer.localPosition = Vector3.zero;
            hammer.localRotation = Quaternion.identity;
            hammer.gameObject.SetActive(true);
            foreach (Piece piece in pieces)
            {
                Destroy(piece.root.gameObject);
                Destroy(piece.shadow.gameObject);
            }
            pieces.Clear();
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                float shown = t / 0.3f;
                hammer.localScale = Vector3.one * (1f + Mathf.Sin(shown * Mathf.PI) * 0.12f);
                yield return null;
            }
            hammer.localScale = Vector3.one;
            yield return new WaitForSeconds(0.3f);

            // Down to the character: the hammer turned round to face it, and the view coming down with it to
            // the hammer game's own.
            hammer.SetParent(null, true);
            if (intoTheWorld)
            {
                // Out of the black; the view goes on from here (as it is, it was the studio's).
                Main.inst.camera.ExitStudio(cameraObject);
                cameraObject.SetActive(true);
            }
            Vector3 hammerFrom = hammer.position;
            Quaternion hammerTurned = hammer.rotation;
            Vector3 viewFrom = cameraObject.transform.position;
            Quaternion viewTurned = cameraObject.transform.rotation;
            for (float t = 0f; t < comeDownTime; t += Time.deltaTime)
            {
                float done = Mathf.SmoothStep(0f, 1f, t / comeDownTime);
                hammer.SetPositionAndRotation(Vector3.Lerp(hammerFrom, waiting, done), hammerTurned * Quaternion.Euler(0f, 180f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / (comeDownTime * 0.6f))), 0f));
                cameraObject.transform.SetPositionAndRotation(Vector3.Lerp(viewFrom, view.position, done), Quaternion.Slerp(viewTurned, view.rotation, done));
                yield return null;
            }
            hammer.SetPositionAndRotation(waiting, facing);
            // (To a view where this one is now: a cut is no change.)
            Main.inst.camera.Cut();
            cameraObject.SetActive(false);
            Destroy(cameraObject);
            Destroy(board.gameObject);
        }

        bool mouseHeld;
        Vector2 grabbedAt;

        // Where the stick goes: under the hard bit, as on the hammer (ArtifactModelBuilder.Hammer).
        static Vector3 StickPlace()
        {
            const float px = 0.0028f;
            float under = (805f - 859f) * px;
            return new Vector3(0f, under - 160f * px + 8f * px, 0f);
        }

        // Where the bottle goes: its blob of glue on the joint, a little in front of it.
        Vector3 GluePlace()
        {
            const float px = 0.0028f;
            Vector3 joint = new Vector3(0f, (805f - 859f) * px, 0.06f);
            GameObject made = Instantiate(glue);
            Transform blob = null;
            foreach (Transform part in made.GetComponentsInChildren<Transform>(true))
                if (part.name.EndsWith("Blob"))
                    blob = part;
            Vector3 offset = blob != null ? made.transform.InverseTransformPoint(blob.position) : Vector3.zero;
            Destroy(made);
            return joint - offset;
        }

        Piece AddPiece(GameObject model, Vector3 target, bool upsideDownToo, int layer)
        {
            var piece = new Piece { target = target, upsideDownToo = upsideDownToo, phase = Random.Range(0f, 6.3f) };
            piece.root = new GameObject(model.name + " Piece").transform;
            piece.root.SetParent(board, false);
            piece.rocking = Instantiate(model, piece.root, false).transform;
            SetLayer(piece.root, layer);

            // Its size on the board, for picking it up.
            bool any = false;
            foreach (Renderer part in piece.rocking.GetComponentsInChildren<MeshRenderer>())
            {
                MeshFilter filter = part.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null)
                    continue;
                Bounds b = filter.sharedMesh.bounds;
                Matrix4x4 toPiece = piece.root.worldToLocalMatrix * part.transform.localToWorldMatrix;
                foreach (Vector3 corner in Corners(b))
                {
                    Vector3 p = toPiece.MultiplyPoint3x4(corner);
                    if (any)
                        piece.bounds.Encapsulate(p);
                    else
                        piece.bounds = new Bounds(p, Vector3.zero);
                    any = true;
                }
            }

            // Its shadow: flat, behind the board, where it goes.
            piece.shadow = Instantiate(model, board, false).transform;
            piece.shadow.name = model.name + " Shadow";
            foreach (TMP_Text text in piece.shadow.GetComponentsInChildren<TMP_Text>(true))
                Destroy(text.gameObject);
            foreach (Renderer part in piece.shadow.GetComponentsInChildren<Renderer>(true))
            {
                var material = new Material(shadow);
                piece.shadowMaterials.Add(material);
                part.sharedMaterial = material;
                part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            piece.shadow.localPosition = new Vector3(target.x, target.y, -0.4f);
            piece.shadow.localScale = new Vector3(1f, 1f, 0.02f);
            SetLayer(piece.shadow, layer);
            pieces.Add(piece);
            return piece;
        }

        // Somewhere about the shadow, turned well away from the right way up.
        void Scatter(Piece piece, Vector2 start)
        {
            piece.root.localPosition = Board(middle + start);
            float angle = Random.Range(40f, 140f) * (Random.value < 0.5f ? -1f : 1f);
            piece.root.localRotation = Quaternion.AngleAxis(angle, Vector3.forward);
        }

        // The piece under the cursor, if any: the one whose middle is nearest, of those it is over.
        Piece Under(Vector2 at)
        {
            Piece best = null;
            float nearest = float.MaxValue;
            Vector3 point = Board(at);
            foreach (Piece piece in pieces)
            {
                if (piece.placed)
                    continue;
                Vector3 local = piece.root.InverseTransformPoint(board.TransformPoint(point));
                Bounds b = piece.bounds;
                b.Expand(new Vector3(0.08f, 0.08f, 100f));
                if (!b.Contains(new Vector3(local.x, local.y, b.center.z)))
                    continue;
                float distance = ((Vector2)local - (Vector2)b.center).sqrMagnitude;
                if (distance < nearest)
                {
                    nearest = distance;
                    best = piece;
                }
            }
            return best;
        }

        bool Fits(Piece piece)
        {
            Vector2 off = (Vector2)(piece.root.localPosition - piece.target);
            float angle = Mathf.Abs(Mathf.DeltaAngle(Angle(piece), 0f));
            if (piece.upsideDownToo)
                angle = Mathf.Min(angle, Mathf.Abs(Mathf.DeltaAngle(Angle(piece), 180f)));
            return off.magnitude <= snapDistance && angle <= snapAngle;
        }

        static float Angle(Piece piece)
        {
            return piece.root.localEulerAngles.z;
        }

        void Drop(Piece piece)
        {
            if (piece == null)
                return;
            if (Fits(piece))
                StartCoroutine(Snap(piece));
            else
                piece.root.localPosition = new Vector3(piece.root.localPosition.x, piece.root.localPosition.y, 0f);
        }

        IEnumerator Snap(Piece piece)
        {
            piece.placed = true;
            Tint(piece, shadow.color);
            Vector3 from = piece.root.localPosition;
            Quaternion turned = piece.root.localRotation;
            for (float t = 0f; t < 0.15f; t += Time.deltaTime)
            {
                float done = Mathf.SmoothStep(0f, 1f, t / 0.15f);
                piece.root.localPosition = Vector3.Lerp(from, piece.target, done);
                piece.root.localRotation = Quaternion.Slerp(turned, Quaternion.identity, done);
                yield return null;
            }
            piece.root.localPosition = piece.target;
            piece.root.localRotation = Quaternion.identity;
            // A little bump as it goes in.
            for (float t = 0f; t < 0.2f; t += Time.deltaTime)
            {
                piece.root.localScale = Vector3.one * (1f + Mathf.Sin(t / 0.2f * Mathf.PI) * 0.06f);
                yield return null;
            }
            piece.root.localScale = Vector3.one;
        }

        static void Tint(Piece piece, Color colour)
        {
            foreach (Material material in piece.shadowMaterials)
                material.color = colour;
        }

        // The picture (right, up as seen) to the board (whose +x is to the left as seen) and back.
        static Vector3 Board(Vector2 picture)
        {
            return new Vector3(-picture.x, picture.y, 0f);
        }

        static Vector2 Picture(Vector3 onBoard)
        {
            return new Vector2(-onBoard.x, onBoard.y);
        }

        Transform MakeCursor(int layer)
        {
            GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.name = "Jigsaw Cursor";
            Destroy(dot.GetComponent<Collider>());
            dot.transform.SetParent(board, false);
            dot.transform.localScale = Vector3.one * 0.06f;
            if (cursorMaterial != null)
                dot.GetComponent<MeshRenderer>().sharedMaterial = cursorMaterial;
            dot.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dot.layer = layer;
            return dot.transform;
        }

        // The hints, low in the middle of the screen, in the prompt's letters (as HammerGame's SMASH!).
        static TextMeshProUGUI MakeWords()
        {
            DialogueMan dialogue = Main.inst.dialogue;
            TextMeshProUGUI words = Instantiate(dialogue.textPrompt, dialogue.textPrompt.canvas.transform);
            words.name = "Jigsaw Words";
            if (words.TryGetComponent(out CanvasGroup group))
                group.alpha = 1f;
            words.spriteAsset = InputPrompts.SpriteAsset(true);
            words.alignment = TextAlignmentOptions.Center;
            words.fontSize = 56f;
            words.textWrappingMode = TextWrappingModes.NoWrap;
            RectTransform rect = words.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.08f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(1400f, 120f);
            words.gameObject.SetActive(true);
            return words;
        }

        static void SetLayer(Transform root, int layer)
        {
            foreach (Transform part in root.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = layer;
        }

        static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return new Vector3(
                    (i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y,
                    (i & 4) == 0 ? b.min.z : b.max.z);
        }
    }
}
