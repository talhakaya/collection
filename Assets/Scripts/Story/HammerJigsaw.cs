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
    // The board and the play are Jigsaw's. Here the hammer's shape lies flat (its shadow: the hard bit on the stick,
    // the glue bottle beside them with its blob on the joint, as in the drawing), and the three pieces lie about it.
    //
    // With all three in: the glue squeezes, the bottle goes, and the hard bit and the stick are the hammer (it
    // is built the same way, so nothing moves). The hammer then turns round to face the character and comes
    // down to it, as the view comes down to the hammer game's own.
    //
    // The board is the hammer's own space (ArtifactModelBuilder): x is to the hammer's back, the face is at -x,
    // and it is seen from +z, so its face is on the right, as drawn.
    public class HammerJigsaw : Jigsaw
    {
        public GameObject stick;
        public GameObject hardBit;
        public GameObject glue;

        [Header("Where the pieces start")]
        [Tooltip("In the picture (m from its middle: right, up).")]
        public Vector2 stickStart = new Vector2(-1.5f, 0.05f);
        public Vector2 hardBitStart = new Vector2(1.45f, 0.6f);
        public Vector2 glueStart = new Vector2(1.5f, -0.65f);

        [Header("Coming down")]
        public float comeDownTime = 2.2f;

        // Runs the jigsaw, then brings `hammer` (made, switched off) to its place by the character, at `waiting`
        // turned `facing`, as the view comes down to where `view` is. Into the world (the view is the
        // conversation's, before the hammer game): out of the black as it starts down. Otherwise (the view is the
        // hammer game's own, on black): staying on black.
        public IEnumerator Play(Transform hammer, Vector3 waiting, Quaternion facing, UnityEngine.Pose view, int layer, bool intoTheWorld)
        {
            // The board: above the hammer's place, turned round so that the hammer on it faces the other way
            // (seen from the side the hammer game's camera is on).
            Quaternion turned = facing * Quaternion.Euler(0f, 180f, 0f);
            MakeBoard("Hammer Jigsaw", waiting + Vector3.up * above, turned);

            Piece hardBitPiece = AddPiece(hardBit, Vector3.zero, false, layer);
            Piece stickPiece = AddPiece(stick, StickPlace(), true, layer);
            Piece gluePiece = AddPiece(glue, GluePlace(), false, layer);
            middle = new Vector2(0f, -0.43f);
            Scatter(stickPiece, stickStart);
            Scatter(hardBitPiece, hardBitStart);
            Scatter(gluePiece, glueStart);

            yield return Assemble(layer);
            GameObject cameraObject = boardCamera;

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
    }
}
