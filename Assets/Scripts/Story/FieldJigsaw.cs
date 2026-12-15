using System.Collections;
using UnityEngine;

namespace Collection.Story
{
    // The grassy field's crafting (the user's drawing, 2026-12-15): the gasoline, the flint, the kindling and the
    // coal put together as a jigsaw (Jigsaw) into a fire. Their shadow is the drawing's: the coal heaped in the
    // middle, the kindling lying across it, the gasoline on its side to the left, the flint to the right. With all
    // four in, the fire takes on the coal and the other three shrink away into it.
    //
    // FieldStory.Craft runs it, and puts the campfire on the roof as it ends.
    public class FieldJigsaw : Jigsaw
    {
        public GameObject gasoline;
        public GameObject flint;
        public GameObject kindling;
        public GameObject coal;
        [Tooltip("The fire that takes on the coal (a Fire, as on the Campfire): made on the board once the pieces are in.")]
        public Fire fire;

        [Header("Where the pieces go (picture: m right, up; degrees round as seen, and the model's own turn)")]
        public Vector2 coalAt = new Vector2(0.05f, -0.3f);
        public Vector2 kindlingAt = new Vector2(0.1f, -0.1f);
        public Vector3 kindlingTurn = new Vector3(0f, 20f, 125f);
        public Vector2 gasolineAt = new Vector2(-0.5f, -0.12f);
        public Vector3 gasolineTurn = new Vector3(0f, 200f, -20f);
        public Vector2 flintAt = new Vector2(0.6f, -0.22f);
        public Vector3 flintTurn = new Vector3(0f, 0f, 80f);

        [Header("Where they start")]
        public Vector2 gasolineStart = new Vector2(-0.85f, 0.45f);
        public Vector2 flintStart = new Vector2(0.95f, 0.35f);
        public Vector2 kindlingStart = new Vector2(-0.95f, -0.45f);
        public Vector2 coalStart = new Vector2(0.9f, -0.45f);

        [Header("The fire")]
        [Tooltip("Seconds the fire burns on the board before the view goes back to the roof.")]
        public float burn = 2.2f;
        [Tooltip("How big the fire is on the board, against the campfire's.")]
        public float fireScale = 0.6f;

        // The jigsaw, over `at` (the character), seen from the side the sun is on; and the fire made of it.
        // Ends on black, the board gone, the studio view off: FieldStory brings the world back.
        public IEnumerator Play(Vector3 at, int layer)
        {
            Light sun = RenderSettings.sun;
            Vector3 toSun = sun != null ? Vector3.ProjectOnPlane(-sun.transform.forward, Vector3.up) : Vector3.forward;
            if (toSun.sqrMagnitude < 0.0001f)
                toSun = Vector3.forward;
            MakeBoard("Field Jigsaw", at + Vector3.up * above, Quaternion.LookRotation(toSun.normalized, Vector3.up));

            middle = new Vector2(0f, -0.05f);
            Piece coalPiece = AddPiece(coal, Board(coalAt), false, layer);
            Piece kindlingPiece = AddPiece(kindling, Board(kindlingAt), true, layer, Quaternion.Euler(kindlingTurn));
            Piece gasolinePiece = AddPiece(gasoline, Board(gasolineAt), false, layer, Quaternion.Euler(gasolineTurn));
            Piece flintPiece = AddPiece(flint, Board(flintAt), false, layer, Quaternion.Euler(flintTurn));
            // The kindling in front of the coal it lies on.
            kindlingPiece.target.z = 0.14f;
            Scatter(gasolinePiece, gasolineStart);
            Scatter(flintPiece, flintStart);
            Scatter(kindlingPiece, kindlingStart);
            Scatter(coalPiece, coalStart);

            yield return Assemble(layer);
            // The shadows are filled: away with them.
            foreach (Piece piece in pieces)
                piece.shadow.gameObject.SetActive(false);

            // The fire takes on the coal, and the rest shrink away into it.
            Fire made = null;
            if (fire != null)
            {
                made = Instantiate(fire, coalPiece.root, false);
                made.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                made.transform.localScale = Vector3.one * fireScale;
                SetLayer(made.transform, layer);
                made.Light();
            }
            Piece[] rest = { kindlingPiece, gasolinePiece, flintPiece };
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                foreach (Piece piece in rest)
                    piece.root.localScale = Vector3.one * Mathf.SmoothStep(1f, 0f, t / 0.8f);
                yield return null;
            }
            foreach (Piece piece in rest)
                piece.root.gameObject.SetActive(false);
            yield return new WaitForSeconds(burn);

            // To black, and the board away.
            CanvasGroup black = Main.inst.camera.screenFade;
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                black.alpha = t / 0.5f;
                yield return null;
            }
            black.alpha = 1f;
            Main.inst.camera.ExitStudio(boardCamera);
            Destroy(boardCamera);
            Destroy(board.gameObject);
            pieces.Clear();
        }
    }
}
