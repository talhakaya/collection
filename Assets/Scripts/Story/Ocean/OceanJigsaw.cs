using System.Collections;
using UnityEngine;

namespace Collection.Story
{
    // The ocean's crafting (the user's drawing, 2026-12-26): the raft's oar, the reel, the bobber, the yarn and
    // the hook put together as a jigsaw (Jigsaw) into a fishing rod. Their shadow is the drawing's "Fishing Rod":
    // the oar lying across, the reel by its handle, the bobber hanging under the blade end, the yarn under that and
    // the hook at the bottom. With all of them in, the yarn unwinds into the line and the rod is whole (the Fishing
    // Rod prefab, whose own parts the shadows are laid out from, so the change is seamless).
    //
    // OceanEnding runs it.
    public class OceanJigsaw : Jigsaw
    {
        public GameObject oar;
        public GameObject reel;
        public GameObject bobber;
        public GameObject yarn;
        public GameObject hook;
        [Tooltip("The rod made (Fishing Rod): the pieces' places are its own parts' (its Reel, Bobber, Hook), its Rod Line is the yarn unwound.")]
        public GameObject rod;

        [Header("Where it goes (picture: m right, up)")]
        [Tooltip("The middle of the oar's blade.")]
        public Vector2 bladeAt = new Vector2(-1.45f, 0.55f);
        [Tooltip("Where the yarn's shadow hangs, from the blade's middle.")]
        public Vector2 yarnFromBlade = new Vector2(0.78f, -0.78f);

        [Header("Where they start (from the picture's middle)")]
        public Vector2 oarStart = new Vector2(-1.15f, 1.15f);
        public float oarStartTurn = 4f;
        public Vector2 reelStart = new Vector2(2.3f, -0.35f);
        public Vector2 bobberStart = new Vector2(-2.2f, -0.75f);
        public Vector2 yarnStart = new Vector2(1.5f, -0.95f);
        public Vector2 hookStart = new Vector2(0.35f, -1.05f);

        [Tooltip("Seconds the made rod is looked at before the view goes back.")]
        public float admire = 1.6f;

        // The models face the board's +z and are turned round to it, so that their +x is to the right as seen.
        static readonly Quaternion Facing = Quaternion.Euler(0f, 180f, 0f);

        // The jigsaw, over `at` (the character); ends on black, the board gone, the studio view off: OceanEnding
        // brings the world back.
        public IEnumerator Play(Vector3 at, int layer)
        {
            Light sun = RenderSettings.sun;
            Vector3 toSun = sun != null ? Vector3.ProjectOnPlane(-sun.transform.forward, Vector3.up) : Vector3.forward;
            if (toSun.sqrMagnitude < 0.0001f)
                toSun = Vector3.forward;
            MakeBoard("Ocean Jigsaw", at + Vector3.up * above, Quaternion.LookRotation(toSun.normalized, Vector3.up));
            middle = new Vector2(0f, -0.1f);

            Piece oarPiece = AddPiece(oar, Board(bladeAt), false, layer, Facing);
            Piece reelPiece = AddPiece(reel, Board(bladeAt + PartMiddle("Reel")), true, layer, Facing);
            Piece bobberPiece = AddPiece(bobber, Board(bladeAt + PartMiddle("Bobber")), false, layer, Facing);
            Piece hookPiece = AddPiece(hook, Board(bladeAt + PartMiddle("Hook")), false, layer, Facing);
            Piece yarnPiece = AddPiece(yarn, Board(bladeAt + yarnFromBlade), false, layer, Facing);
            // The reel beside the oar, in front of it (as on the made rod, whose -z side is the drawing's).
            reelPiece.target.z = 0.085f;
            // Round: it goes in turned any way.
            reelPiece.anyTurn = true;

            // The oar only a little turned: across the picture it is too long to stand on end.
            oarPiece.root.localPosition = Board(middle + oarStart);
            oarPiece.root.localRotation = Quaternion.AngleAxis(oarStartTurn, Vector3.forward);
            Scatter(reelPiece, reelStart);
            Scatter(bobberPiece, bobberStart);
            Scatter(yarnPiece, yarnStart);
            Scatter(hookPiece, hookStart);

            yield return Assemble(layer);
            foreach (Piece piece in pieces)
                piece.shadow.gameObject.SetActive(false);

            // The rod itself in place of the pieces, but for the yarn, which unwinds into its line.
            GameObject made = null;
            if (rod != null)
            {
                made = Instantiate(rod, board, false);
                made.transform.localPosition = Board(bladeAt);
                made.transform.localRotation = Facing;
                SetLayer(made.transform, layer);
                // The reel as it was put in, turned any way: turned about the board's depth, the same as about
                // the reel's own face.
                Transform madeReel = made.transform.Find("Reel");
                if (madeReel != null)
                    madeReel.rotation = Quaternion.AngleAxis(reelPiece.root.localEulerAngles.z, board.forward) * madeReel.rotation;
                Transform line = made.transform.Find("Rod Line");
                foreach (Piece piece in pieces)
                    if (piece != yarnPiece)
                        piece.root.gameObject.SetActive(false);
                if (line != null)
                    line.gameObject.SetActive(false);
                for (float t = 0f; t < 0.7f; t += Time.deltaTime)
                {
                    yarnPiece.root.localScale = Vector3.one * Mathf.SmoothStep(1f, 0f, t / 0.7f);
                    yarnPiece.root.localRotation = Quaternion.AngleAxis(t * 900f, Vector3.forward);
                    if (line != null && t > 0.25f)
                        line.gameObject.SetActive(true);
                    yield return null;
                }
                yarnPiece.root.gameObject.SetActive(false);
                if (line != null)
                    line.gameObject.SetActive(true);
            }
            yield return new WaitForSeconds(admire);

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

        // Where a part of the rod has its middle (its bounds'), from the blade's middle, as seen (the prefabs of
        // the pieces are about their own middles).
        Vector2 PartMiddle(string part)
        {
            Transform found = rod != null ? rod.transform.Find(part) : null;
            if (found == null)
                return Vector2.zero;
            bool any = false;
            var bounds = new Bounds();
            foreach (MeshFilter filter in found.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null)
                    continue;
                Matrix4x4 toRod = rod.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                foreach (Vector3 corner in Corners(filter.sharedMesh.bounds))
                {
                    Vector3 p = toRod.MultiplyPoint3x4(corner);
                    if (any)
                        bounds.Encapsulate(p);
                    else
                        bounds = new Bounds(p, Vector3.zero);
                    any = true;
                }
            }
            return new Vector2(bounds.center.x, bounds.center.y);
        }
    }
}
