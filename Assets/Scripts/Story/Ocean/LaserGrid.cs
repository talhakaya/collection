using System.Collections.Generic;
using UnityEngine;

namespace Collection.Story
{
    // The laser island (Slime Fight's): a beam crosses a square of ground in cells, from a lamp at one edge. The
    // mirrors standing in some cells each turn a quarter round when used (Interact, "Turn"); their shiny side
    // sends the beam off at a right angle, their back stops it, and so do the rocks. Where the beam leaves the
    // square it may meet one of the old televisions round the edge, which switches on and stays on. All of them
    // on: the island is solved (OceanIsland.Solve) and its artifact comes up.
    //
    // The beam is worked out on the cells, not by rays through the world: cell (0, 0) is this object's corner,
    // x along its right and y along its forward, `cell` metres each. What stands in the cells is given by cell
    // (LaserMirror.cell, `rocks`, LaserTV.cell: just outside the square, on the side the beam comes out of).
    public class LaserGrid : MonoBehaviour
    {
        public int size = 6;
        public float cell = 3f;
        [Tooltip("How high above the ground the beam runs (m).")]
        public float beamHeight = 1.1f;
        [Tooltip("The lamp: the cell just outside the square it shines from, and the way it shines (a step in cells).")]
        public Vector2Int lampCell = new Vector2Int(-1, 5);
        public Vector2Int lampWay = new Vector2Int(1, 0);
        public List<LaserMirror> mirrors = new List<LaserMirror>();
        public List<Vector2Int> rocks = new List<Vector2Int>();
        public List<LaserTV> televisions = new List<LaserTV>();
        public LineRenderer beam;
        public OceanIsland island;
        public LaserShow show;

        readonly List<Vector3> points = new List<Vector3>();

        void Start()
        {
            if (island != null && island.SolvedBefore)
                foreach (LaserTV tv in televisions)
                    tv.SwitchOn(false);
        }

        public Vector3 CellPoint(Vector2Int at)
        {
            return transform.TransformPoint(new Vector3((at.x + 0.5f) * cell, beamHeight, (at.y + 0.5f) * cell));
        }

        bool Inside(Vector2Int at) => at.x >= 0 && at.y >= 0 && at.x < size && at.y < size;

        void Update()
        {
            points.Clear();
            Vector2Int at = lampCell;
            Vector2Int way = lampWay;
            points.Add(CellPoint(at));
            var seen = new HashSet<(Vector2Int, Vector2Int)>();
            LaserTV reached = null;
            for (int steps = 0; steps < 200; steps++)
            {
                at += way;
                if (!Inside(at))
                {
                    reached = televisions.Find(tv => tv != null && tv.cell == at);
                    // On to the edge of the square, or into the television.
                    points.Add(reached != null ? reached.ScreenPoint : CellPoint(at) - Dir(way) * (cell * 0.5f));
                    break;
                }
                if (!seen.Add((at, way)) || rocks.Contains(at))
                {
                    points.Add(CellPoint(at) - Dir(way) * (cell * 0.35f));
                    break;
                }
                LaserMirror mirror = mirrors.Find(m => m != null && m.cell == at);
                if (mirror == null)
                    continue;
                Vector2Int normal = mirror.Normal;
                int dot = way.x * normal.x + way.y * normal.y;
                if (dot >= 0)
                {
                    // Its back: stopped.
                    points.Add(CellPoint(at) - Dir(way) * (cell * 0.12f));
                    break;
                }
                points.Add(CellPoint(at));
                way = new Vector2Int(way.x - dot * normal.x, way.y - dot * normal.y);
            }

            if (reached != null && !reached.On)
            {
                reached.SwitchOn(true);
                // Shown (LaserShow), which solves the island after the last; or straight away.
                if (show != null)
                    show.SwitchedOn(reached);
                else if (island != null && televisions.TrueForAll(tv => tv == null || tv.On))
                    island.Solve();
            }

            if (beam != null)
            {
                beam.positionCount = points.Count;
                beam.SetPositions(points.ToArray());
                float width = 0.2f + 0.04f * Mathf.Sin(Time.time * 18f);
                beam.startWidth = beam.endWidth = width;
            }
        }

        Vector3 Dir(Vector2Int way)
        {
            return transform.TransformDirection(new Vector3(way.x, 0f, way.y)).normalized;
        }
    }
}
