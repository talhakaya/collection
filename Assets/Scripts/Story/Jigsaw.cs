using System.Collections;
using System.Collections.Generic;
using Collection.Controls;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Collection.Story
{
    // The crafting jigsaw a level's artifacts are put together with (the desert's: HammerJigsaw; the field's:
    // FieldJigsaw), on black, out of sight high over the character.
    //
    // What is made lies flat as a shadow, and the pieces lie about it, turned this way and that. A cursor (the
    // left stick, WASD or the mouse) picks a piece up (Interact, or the mouse button) and puts it down again; held,
    // it turns in the picture's plane (the shoulders, Z and X, the right stick or the mouse wheel). Put down near
    // enough its place and the right way up, it snaps into it. The pieces rock to and fro about the upright a
    // little, for the look of it only.
    //
    // A level's jigsaw makes the board (MakeBoard), adds its pieces (AddPiece, Scatter), runs Assemble, and then
    // does what that level's crafting does with them. The board is seen from its +z: its +x is to the left as seen.
    public abstract class Jigsaw : MonoBehaviour
    {
        [Tooltip("The shadow the pieces fill: drawn flat and unlit.")]
        public Material shadow;
        [Tooltip("The shadow of a piece held near enough its place to snap.")]
        public Color shadowNear = new Color(0.32f, 0.32f, 0.36f);
        public Material cursorMaterial;

        [Header("Layout")]
        [Tooltip("How far above the character the board is (m): out of sight of it.")]
        public float above = 30f;
        public float cameraDistance = 4.6f;
        public float fieldOfView = 34f;
        public int priority = 60;
        [Tooltip("How bright the board's own light is.")]
        public float boardLight = 2.5f;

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

        public string grabWord = "GRAB";
        public string dropWord = "DROP";
        public string turnWord = "TURN";

        protected class Piece
        {
            public Transform root, rocking, shadow;
            public Vector3 target;
            public bool upsideDownToo;
            // Round (as seen): fits turned any way, and stays turned as it was put in.
            public bool anyTurn;
            public Bounds bounds;
            public bool placed;
            public float phase;
            public List<Material> shadowMaterials = new List<Material>();
        }

        protected Transform board;
        protected readonly List<Piece> pieces = new List<Piece>();
        // The middle of the picture, on the board.
        protected Vector2 middle;
        // The view of the board: the studio's (only the character's layer, on black) while Assemble runs.
        protected GameObject boardCamera;

        bool mouseHeld;
        Vector2 grabbedAt;

        protected void MakeBoard(string name, Vector3 at, Quaternion turned)
        {
            board = new GameObject(name).transform;
            board.SetPositionAndRotation(at, turned);
            pieces.Clear();
        }

        // The view comes on (square on to the board, the studio's), and the player puts the pieces in; the rocking
        // settles at the end. The view is left on, in `boardCamera`.
        protected IEnumerator Assemble(int layer)
        {
            boardCamera = new GameObject("CM Jigsaw Camera");
            boardCamera.SetActive(false);
            var camera = boardCamera.AddComponent<CinemachineCamera>();
            LensSettings lens = camera.Lens;
            lens.FieldOfView = fieldOfView;
            camera.Lens = lens;
            camera.Priority = new PrioritySettings { Enabled = true, Value = priority };
            Vector3 lookAt = board.TransformPoint(new Vector3(0f, middle.y, 0f));
            Vector3 from = board.TransformPoint(new Vector3(0f, middle.y, cameraDistance));
            boardCamera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(lookAt - from, Vector3.up));
            // Only the character's layer, on black (what the pieces are on).
            Main.inst.camera.EnterStudio(boardCamera);

            // A light of its own, from over the view's shoulder, for the pieces only: the world's sun may be off
            // (indoors) or low, and the pieces are to be seen whatever it is doing.
            var lamp = new GameObject("Jigsaw Light").AddComponent<Light>();
            lamp.transform.SetParent(board, false);
            lamp.transform.localPosition = new Vector3(-cameraDistance * 0.4f, middle.y + cameraDistance * 0.6f, cameraDistance * 0.9f);
            lamp.type = LightType.Point;
            lamp.range = cameraDistance * 4f;
            lamp.intensity = boardLight;
            lamp.cullingMask = 1 << layer;
            lamp.shadows = LightShadows.None;

            Transform cursor = MakeCursor(layer);
            TextMeshProUGUI words = MakeWords();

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
                bool released = held != null && mouse != null && mouse.leftButton.wasReleasedThisFrame && mouseHeld;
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
        }

        // A piece made from `model`, whose place is `target` on the board (where its shadow is), turned there by
        // `turned` within the picture's plane and the model's own way (the right way up for the piece is then no
        // turn at all).
        protected Piece AddPiece(GameObject model, Vector3 target, bool upsideDownToo, int layer) =>
            AddPiece(model, target, upsideDownToo, layer, Quaternion.identity);

        protected Piece AddPiece(GameObject model, Vector3 target, bool upsideDownToo, int layer, Quaternion turned)
        {
            var piece = new Piece { target = target, upsideDownToo = upsideDownToo, phase = Random.Range(0f, 6.3f) };
            piece.root = new GameObject(model.name + " Piece").transform;
            piece.root.SetParent(board, false);
            piece.rocking = new GameObject("Rocking").transform;
            piece.rocking.SetParent(piece.root, false);
            Transform made = Instantiate(model, piece.rocking, false).transform;
            made.localRotation = turned;
            SetLayer(piece.root, layer);

            // Its size on the board, for picking it up.
            bool any = false;
            foreach (Renderer part in made.GetComponentsInChildren<MeshRenderer>())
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
            piece.shadow = new GameObject(model.name + " Shadow").transform;
            piece.shadow.SetParent(board, false);
            Transform flat = Instantiate(model, piece.shadow, false).transform;
            flat.localRotation = turned;
            foreach (TMP_Text text in flat.GetComponentsInChildren<TMP_Text>(true))
                Destroy(text.gameObject);
            foreach (Fire fire in flat.GetComponentsInChildren<Fire>(true))
                Destroy(fire.gameObject);
            foreach (Renderer part in flat.GetComponentsInChildren<Renderer>(true))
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
        protected void Scatter(Piece piece, Vector2 start)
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
            if (piece.anyTurn)
                angle = 0f;
            else if (piece.upsideDownToo)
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
            Quaternion right = piece.anyTurn ? turned : Quaternion.identity;
            for (float t = 0f; t < 0.15f; t += Time.deltaTime)
            {
                float done = Mathf.SmoothStep(0f, 1f, t / 0.15f);
                piece.root.localPosition = Vector3.Lerp(from, piece.target, done);
                piece.root.localRotation = Quaternion.Slerp(turned, right, done);
                yield return null;
            }
            piece.root.localPosition = piece.target;
            piece.root.localRotation = right;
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
        protected static Vector3 Board(Vector2 picture)
        {
            return new Vector3(-picture.x, picture.y, 0f);
        }

        protected static Vector2 Picture(Vector3 onBoard)
        {
            return new Vector2(-onBoard.x, onBoard.y);
        }

        Transform MakeCursor(int layer)
        {
            GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.name = "Jigsaw Cursor";
            Destroy(dot.GetComponent<Collider>());
            dot.transform.SetParent(board, false);
            dot.transform.localScale = Vector3.one * 0.06f * (cameraDistance / 4.6f);
            if (cursorMaterial != null)
                dot.GetComponent<MeshRenderer>().sharedMaterial = cursorMaterial;
            dot.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dot.layer = layer;
            return dot.transform;
        }

        // The hints, low in the middle of the screen, in the prompt's letters (as HammerGame's SMASH!).
        internal static TextMeshProUGUI MakeWords()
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

        protected static void SetLayer(Transform root, int layer)
        {
            foreach (Transform part in root.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = layer;
        }

        protected static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return new Vector3(
                    (i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y,
                    (i & 4) == 0 ? b.min.z : b.max.z);
        }
    }
}
