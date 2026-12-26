using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Plays a scene the way a controller player does, for playthrough tests:
    /// it only pushes the gamepad's left stick and taps A. To walk somewhere it
    /// plans a route over the scene's own walkability check (the same one the
    /// walker uses) and steers along it with the stick, so walls, props and
    /// standing characters block it exactly as they block a player. It never
    /// places the walker. When the walker stops moving although the stick is
    /// pushed, it reports where.
    /// </summary>
    internal sealed class RpgPlayPilot
    {
        private readonly InputTestFixture input;
        private readonly Gamepad pad;
        public readonly StringBuilder Log = new StringBuilder();

        public RpgPlayPilot(InputTestFixture input, Gamepad pad)
        {
            this.input = input;
            this.pad = pad;
        }

        public string Problem { get; private set; }

        public IEnumerator TapA()
        {
            input.Set(pad.leftStick, Vector2.zero);
            input.Press(pad.buttonSouth);
            yield return null;
            input.Release(pad.buttonSouth);
            yield return null;
        }

        public void Stop() => input.Set(pad.leftStick, Vector2.zero);

        /// <summary>
        /// Walks until <paramref name="reached"/> holds. Sets <see cref="Problem"/>
        /// and stops when there is no route or the walker gets stuck.
        /// </summary>
        public IEnumerator WalkTo(string what, Func<Vector2> position, Func<Vector2, bool> walkable,
            Rect bounds, float step, Vector2 goal, Func<bool> reached, float seconds = 60f)
        {
            Problem = null;
            float end = Time.realtimeSinceStartup + seconds;
            int replans = 0;
            while (!reached())
            {
                List<Vector2> route = Plan(position(), goal, walkable, bounds, step);
                if (route == null)
                {
                    Problem = what + ": no walkable route from " + position() + " toward " + goal;
                    Stop();
                    yield break;
                }
                bool stuck = false;
                Vector2 last = position();
                float lastMoved = Time.realtimeSinceStartup;
                int index = 0;
                while (!reached())
                {
                    if (Time.realtimeSinceStartup > end)
                    {
                        Problem = what + ": still walking after " + seconds + " s at " + position();
                        Stop();
                        yield break;
                    }
                    Vector2 here = position();
                    Vector2 aim = index < route.Count ? route[index] : goal;
                    float tolerance = Mathf.Max(step * 0.6f,
                        RpgStageWalk.WalkSpeed * Time.unscaledDeltaTime * 1.5f);
                    if (index < route.Count && (aim - here).magnitude <= tolerance)
                    {
                        index++;
                        continue;
                    }
                    Vector2 toward = aim - here;
                    if (index >= route.Count && toward.magnitude < 1f)
                        break;
                    input.Set(pad.leftStick, toward.normalized);
                    yield return null;
                    if ((position() - last).sqrMagnitude > 0.25f)
                    {
                        last = position();
                        lastMoved = Time.realtimeSinceStartup;
                    }
                    else if (Time.realtimeSinceStartup - lastMoved > 2.5f)
                    {
                        stuck = true;
                        break;
                    }
                }
                Stop();
                if (reached())
                    yield break;
                if (!stuck || ++replans > 2)
                {
                    Problem = what + (stuck ? ": walker stuck at " : ": route ended short of the goal at ") +
                        position() + " (goal " + goal + ")";
                    yield break;
                }
                yield return null;
            }
            Stop();
        }

        // Breadth-first over a grid of walkable points; the last point is the
        // reachable one closest to the goal.
        private static List<Vector2> Plan(Vector2 start, Vector2 goal, Func<Vector2, bool> walkable,
            Rect bounds, float step)
        {
            int width = Mathf.CeilToInt(bounds.width / step) + 1;
            int height = Mathf.CeilToInt(bounds.height / step) + 1;
            Func<int, int, Vector2> point = (x, y) => new Vector2(bounds.xMin + x * step, bounds.yMin + y * step);
            int sx = Mathf.Clamp(Mathf.RoundToInt((start.x - bounds.xMin) / step), 0, width - 1);
            int sy = Mathf.Clamp(Mathf.RoundToInt((start.y - bounds.yMin) / step), 0, height - 1);
            var from = new Dictionary<int, int>();
            var queue = new Queue<int>();
            int startId = sy * width + sx;
            from[startId] = -1;
            queue.Enqueue(startId);
            int best = startId;
            float bestDistance = (point(sx, sy) - goal).sqrMagnitude;
            while (queue.Count > 0)
            {
                int id = queue.Dequeue();
                int x = id % width, y = id / width;
                for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0)
                        continue;
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= width || ny >= height)
                        continue;
                    int next = ny * width + nx;
                    if (from.ContainsKey(next))
                        continue;
                    Vector2 p = point(nx, ny);
                    // Diagonals only where both sides are open, so the route
                    // never cuts a corner the walker would slide on.
                    if (!walkable(p) || (dx != 0 && dy != 0 &&
                        (!walkable(point(x + dx, y)) || !walkable(point(x, y + dy)))))
                        continue;
                    from[next] = id;
                    queue.Enqueue(next);
                    float distance = (p - goal).sqrMagnitude;
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = next;
                    }
                }
            }
            var route = new List<Vector2>();
            for (int id = best; id != -1; id = from[id])
                route.Add(point(id % width, id / width));
            route.Reverse();
            return route;
        }

        // ---- stage walks (Linchao town, the old guard camp) ----

        private const float StageLaneY = 12f;

        public static RpgStageWalk ActiveStageWalk() =>
            Object.FindObjectsByType<RpgStageWalk>(FindObjectsSortMode.None).FirstOrDefault(walk =>
                walk.isActiveAndEnabled && !walk.HasArrived && !walk.IsHolding &&
                walk.StageWorld != null && !walk.StageWorld.IsDisposed && walk.StageWorld.Map != null);

        public static Rect StageBounds(RpgStageWorld world)
        {
            Vector2 a = world.Map.WorldToStage(Vector2.zero);
            Vector2 b = world.Map.WorldToStage(new Vector2(world.Map.Width, world.Map.Height));
            Rect rect = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y) - StageLaneY,
                Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y) - StageLaneY);
            return rect;
        }

        public static float StageStep(RpgStageWorld world) =>
            Mathf.Max(4f, world.Map.StagePixelsPerCell * 0.5f);

        public static Vector2 CellToWalker(RpgStageWorld world, Vector2Int cell) =>
            world.Map.WorldToStage(new Vector2(cell.x + 0.5f, cell.y + 0.5f)) - new Vector2(0f, StageLaneY);

        public static Func<Vector2, bool> StageWalkable(RpgStageWorld world) =>
            p => world.IsWalkableStage(new Vector2(p.x, StageLaneY + p.y));

        private static readonly FieldInfo SpotsField = typeof(RpgStageWalk).GetField("spots",
            BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>The spot keys of a spot walk, in the order the scene added them.</summary>
        public static List<string> SpotKeys(RpgStageWalk walk)
        {
            var keys = new List<string>();
            if (SpotsField?.GetValue(walk) is IEnumerable list)
                foreach (object spot in list)
                    keys.Add((string)spot.GetType().GetField("Key").GetValue(spot));
            return keys;
        }

        /// <summary>Walk a stage walk to its door, or to one of its spots, and press A there.</summary>
        public IEnumerator WalkStage(RpgStageWalk walk, string spotKey)
        {
            RpgStageWorld world = walk.StageWorld;
            Vector2Int cell = walk.TargetCell;
            Func<bool> reached = () => walk == null || walk.HasArrived || walk.CanArrive;
            if (spotKey != null)
            {
                walk.TryGetSpotCell(spotKey, out cell);
                reached = () => walk == null || walk.HasArrived || walk.IsHolding || walk.SpotInReach == spotKey;
            }
            yield return WalkTo(walk.name + (spotKey != null ? " → " + spotKey : " → door"),
                () => walk.WalkerPosition, StageWalkable(world), StageBounds(world), StageStep(world),
                CellToWalker(world, cell), reached);
            if (Problem == null && walk != null && !walk.HasArrived)
                yield return TapA();
        }

        // ---- what is on screen ----

        public static string Selected()
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == null)
                return "(nothing focused)";
            var label = selected.GetComponentInChildren<Text>();
            return selected.name + (label != null ? " “" + Flat(label.text) + "”" : string.Empty) +
                (selected.activeInHierarchy ? string.Empty : " [hidden]");
        }

        public static Canvas FocusedCanvas()
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            Canvas canvas = selected != null ? selected.GetComponentInParent<Canvas>() : null;
            return canvas != null ? canvas.rootCanvas : null;
        }

        public static string ScreenText(int max = 6)
        {
            var lines = new List<string>();
            foreach (Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!canvas.isActiveAndEnabled || !canvas.isRootCanvas)
                    continue;
                foreach (Text text in canvas.GetComponentsInChildren<Text>())
                    if (!string.IsNullOrWhiteSpace(text.text) && lines.Count < max)
                        lines.Add(canvas.name + ": " + Flat(text.text));
            }
            return string.Join("\n", lines);
        }

        public static string Flat(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;
            text = text.Replace("\n", " ");
            return text.Length > 90 ? text.Substring(0, 90) + "…" : text;
        }
    }
}
