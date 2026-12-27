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

        public IEnumerator TapDown() => Tap(pad.dpad.down);

        public IEnumerator TapRight() => Tap(pad.dpad.right);

        /// <summary>The Start (menu) button.</summary>
        public IEnumerator TapStart() => Tap(pad.startButton);

        /// <summary>B: back / cancel.</summary>
        public IEnumerator TapB() => Tap(pad.buttonEast);

        private IEnumerator Tap(ButtonControl button)
        {
            input.Set(pad.leftStick, Vector2.zero);
            input.Press(button);
            yield return null;
            input.Release(button);
            yield return null;
        }

        /// <summary>A button that has focus and is on screen, as a player sees it.</summary>
        public static bool FocusOnScreen()
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return selected != null && selected.activeInHierarchy && selected.GetComponent<Selectable>() != null &&
                selected.GetComponent<Selectable>().IsInteractable();
        }

        public void Stop() => input.Set(pad.leftStick, Vector2.zero);

        /// <summary>Hold the stick one way for a moment, then let go.</summary>
        public IEnumerator Push(Vector2 way, float seconds = 0.3f)
        {
            input.Set(pad.leftStick, way);
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until)
                yield return null;
            Stop();
            yield return null;
        }

        /// <summary>
        /// Walks until <paramref name="reached"/> holds. Sets <see cref="Problem"/>
        /// and stops when there is no route or the walker gets stuck.
        /// </summary>
        public IEnumerator WalkTo(string what, Func<Vector2> position, Func<Vector2, bool> walkable,
            Rect bounds, float step, Vector2 goal, Func<bool> reached, float seconds = 60f,
            float speed = RpgStageWalk.WalkSpeed, float moved = 0.5f)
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
                        speed * Time.unscaledDeltaTime * 1.5f);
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
                    if ((position() - last).sqrMagnitude > moved * moved)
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
            // Half a step in from the edge: on a stage map the points then sit
            // inside cells, never on a cell edge where the walker would slide
            // along a seam it cannot cross.
            float half = step * 0.5f;
            Func<int, int, Vector2> point = (x, y) =>
                new Vector2(bounds.xMin + half + x * step, bounds.yMin + half + y * step);
            int sx = Mathf.Clamp(Mathf.RoundToInt((start.x - bounds.xMin - half) / step), 0, width - 1);
            int sy = Mathf.Clamp(Mathf.RoundToInt((start.y - bounds.yMin - half) / step), 0, height - 1);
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
            if (Problem != null && walk != null)
                Problem += "\n" + CellsAround(world, walk.WalkerPosition);
            if (Problem == null && walk != null && !walk.HasArrived)
                yield return TapA();
        }

        // What stops the walker: the walk mask (#) or a standing character (@).
        private static string CellsAround(RpgStageWorld world, Vector2 walker)
        {
            Vector2 feet = world.Map.StageToWorld(new Vector2(walker.x, StageLaneY + walker.y));
            int cx = Mathf.FloorToInt(feet.x), cy = Mathf.FloorToInt(feet.y);
            var text = new StringBuilder("Feet at cell (" + feet.x.ToString("0.00") + ", " +
                feet.y.ToString("0.00") + "); around it, top row first:\n");
            for (int y = cy + 2; y >= cy - 2; y--)
            {
                for (int x = cx - 3; x <= cx + 3; x++)
                {
                    var cell = new Vector2Int(x, y);
                    text.Append(x == cx && y == cy ? 'P' : world.Map.IsBlocked(x, y) ? '#'
                        : world.IsOccupied(cell) ? '@' : '.');
                }
                text.Append('\n');
            }
            return text.ToString();
        }

        // ---- large maps (the M04 wharf, campaign roads, Red Salt harbor, the mine camp) ----

        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly FieldInfo ExplorerWidth = typeof(RpgLargeMapExplorerController).GetField("width", Fields);
        private static readonly FieldInfo ExplorerHeight = typeof(RpgLargeMapExplorerController).GetField("height", Fields);
        private static readonly FieldInfo ExplorerTriggers = typeof(RpgLargeMapExplorerController).GetField("triggers", Fields);
        private static readonly MethodInfo ExplorerFootprint =
            typeof(RpgLargeMapExplorerController).GetMethod("IsPositionWalkable", Fields);

        /// <summary>
        /// The first large-map walker held by one of <paramref name="roots"/>
        /// (or by an object they hold, a few levels down), or null.
        /// </summary>
        public static RpgLargeMapExplorerController FindExplorer(IEnumerable<object> roots)
        {
            var seen = new HashSet<object>(new ReferenceComparer());
            foreach (object root in roots)
            {
                RpgLargeMapExplorerController found = FindExplorer(root, 3, seen);
                if (found != null)
                    return found;
            }
            return null;
        }

        /// <summary>The walker of a harbor-survey map (M05) held by one of the roots, or null.</summary>
        public static RpgMapExplorationHost FindSurveyHost(IEnumerable<object> roots)
        {
            var seen = new HashSet<object>(new ReferenceComparer());
            foreach (object root in roots)
                if (Find<RpgMapExplorationHost>(root, 3, seen) is RpgMapExplorationHost host && !host.IsDisposed)
                    return host;
            return null;
        }

        private static RpgLargeMapExplorerController FindExplorer(object owner, int depth, HashSet<object> seen) =>
            Find<RpgLargeMapExplorerController>(owner, depth, seen);

        private static T Find<T>(object owner, int depth, HashSet<object> seen) where T : class
        {
            if (owner == null || !seen.Add(owner))
                return null;
            if (owner is T direct)
                return direct;
            if (owner is Object unityObject && unityObject == null)
                return null;
            if (owner is Behaviour behaviour && !behaviour.isActiveAndEnabled)
                return null;
            for (Type type = owner.GetType(); type != null && type != typeof(object); type = type.BaseType)
            {
                if (type.Namespace == null || !type.Namespace.StartsWith("Rpg"))
                    break;
                foreach (FieldInfo field in type.GetFields(Fields | BindingFlags.DeclaredOnly))
                {
                    if (field.FieldType == typeof(T))
                    {
                        if (field.GetValue(owner) is T found)
                            return found;
                        continue;
                    }
                    if (depth <= 0 || field.FieldType.IsValueType || field.FieldType == typeof(string) ||
                        field.FieldType.Namespace == null || !field.FieldType.Namespace.StartsWith("Rpg"))
                        continue;
                    T below = Find<T>(field.GetValue(owner), depth - 1, seen);
                    if (below != null)
                        return below;
                }
            }
            return null;
        }

        private sealed class ReferenceComparer : IEqualityComparer<object>
        {
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
        }

        /// <summary>The ids of a large map's interaction points, in the map's own order.</summary>
        public static List<string> TriggerIds(RpgLargeMapExplorerController explorer)
        {
            var ids = new List<string>();
            if (ExplorerTriggers?.GetValue(explorer) is IEnumerable<RpgMapTriggerAnchor> anchors)
                foreach (RpgMapTriggerAnchor anchor in anchors)
                    ids.Add(anchor.Id);
            return ids;
        }

        public static string TriggerHere(RpgLargeMapExplorerController explorer) =>
            explorer.TryFindNearestTrigger(out RpgMapTriggerAnchor here) ? here.Id : null;

        /// <summary>Walk a large map to one of its interaction points with the stick, and press A there.</summary>
        public IEnumerator WalkMap(RpgLargeMapExplorerController explorer, string triggerId)
        {
            int width = (int)ExplorerWidth.GetValue(explorer);
            int height = (int)ExplorerHeight.GetValue(explorer);
            Vector2 goal = explorer.Position;
            foreach (RpgMapTriggerAnchor anchor in (IEnumerable<RpgMapTriggerAnchor>)ExplorerTriggers.GetValue(explorer))
                if (anchor.Id == triggerId)
                    goal = new Vector2(anchor.Tile.x + 0.5f, anchor.Tile.y + 0.5f);
            Func<Vector2, bool> walkable = p => (bool)ExplorerFootprint.Invoke(explorer, new object[] { p });
            yield return WalkTo("map → " + triggerId, () => explorer.Position, walkable,
                Window(explorer.Position, goal, new Rect(0f, 0f, width, height)), 0.5f, goal, () => TriggerHere(explorer) == triggerId,
                speed: explorer.MoveSpeedTilesPerSecond, moved: 0.3f);
            if (Problem != null)
                Problem += "\n" + TilesAround(explorer, walkable);
            if (Problem == null)
                yield return TapA();
        }

        private static readonly MethodInfo HostFootprint =
            typeof(RpgMapExplorationHost).GetMethod("IsPositionWalkable", Fields);

        /// <summary>Where the survey map's guide points now, as a player reads it off the HUD.</summary>
        public static bool SurveyGoal(RpgMapExplorationHost host, out RpgWayfindingReading reading) =>
            host.Tracker.TryGetWayfindingReading(host.PlayerPosition, out reading);

        /// <summary>Walk a survey map to the guide's target with the stick, and press A there.</summary>
        public IEnumerator WalkSurvey(RpgMapExplorationHost host, RpgWayfindingReading target) =>
            WalkSurvey(host, target.TargetTile, target.TargetId + " " + target.TitleZh);

        /// <summary>Walk a survey map to a tile with the stick, and press A there.</summary>
        public IEnumerator WalkSurvey(RpgMapExplorationHost host, Vector2Int tile, string what)
        {
            var goal = new Vector2(tile.x + 0.5f, tile.y + 0.5f);
            Func<Vector2, bool> walkable = p => (bool)HostFootprint.Invoke(host, new object[] { p });
            var bounds = Window(host.PlayerPosition, goal, new Rect(0f, 0f, host.Layout.Width, host.Layout.Height));
            yield return WalkTo("survey → " + what, () => host.PlayerPosition,
                walkable, bounds, 0.5f, goal,
                () => host.IsDisposed || (host.PlayerPosition - goal).sqrMagnitude <= 1.5f * 1.5f,
                seconds: 90f, speed: host.BaseMoveSpeed, moved: 0.3f);
            if (Problem != null && !host.IsDisposed)
            {
                Vector2 at = host.PlayerPosition;
                var text = new StringBuilder("\nWalker at (" + at.x.ToString("0.00") + ", " + at.y.ToString("0.00") +
                    "); walkable (.) or not (#), top row first:\n");
                for (int y = Mathf.FloorToInt(at.y) + 2; y >= Mathf.FloorToInt(at.y) - 2; y--)
                {
                    for (int x = Mathf.FloorToInt(at.x) - 3; x <= Mathf.FloorToInt(at.x) + 3; x++)
                        text.Append(x == Mathf.FloorToInt(at.x) && y == Mathf.FloorToInt(at.y) ? 'P'
                            : walkable(new Vector2(x + 0.5f, y + 0.5f)) ? '.' : '#');
                    text.Append('\n');
                }
                Problem += text.ToString();
            }
            if (Problem == null)
                yield return TapA();
        }

        // Plan inside the box around the walker and the goal, with a margin to
        // go round walls: a whole expanded map is too many points to search.
        private static Rect Window(Vector2 from, Vector2 to, Rect map, float margin = 40f)
        {
            float xMin = Mathf.Max(map.xMin, Mathf.Min(from.x, to.x) - margin);
            float yMin = Mathf.Max(map.yMin, Mathf.Min(from.y, to.y) - margin);
            float xMax = Mathf.Min(map.xMax, Mathf.Max(from.x, to.x) + margin);
            float yMax = Mathf.Min(map.yMax, Mathf.Max(from.y, to.y) + margin);
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        private static string TilesAround(RpgLargeMapExplorerController explorer, Func<Vector2, bool> walkable)
        {
            Vector2 at = explorer.Position;
            int cx = Mathf.FloorToInt(at.x), cy = Mathf.FloorToInt(at.y);
            var text = new StringBuilder("Walker at (" + at.x.ToString("0.00") + ", " + at.y.ToString("0.00") +
                "); footprint fits (.) or not (#), top row first:\n");
            for (int y = cy + 2; y >= cy - 2; y--)
            {
                for (int x = cx - 3; x <= cx + 3; x++)
                    text.Append(x == cx && y == cy ? 'P' : walkable(new Vector2(x + 0.5f, y + 0.5f)) ? '.' : '#');
                text.Append('\n');
            }
            return text.ToString();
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
