using System.Collections.Generic;
using UnityEngine;

// SOURCE: BFS.ipynb -> heuristic, a_star_search  (and Best First Search.pdf)
public static class Pathfinding
{
    // SOURCE: BFS.ipynb -> heuristic  (Manhattan distance)
    public static int heuristic(Vector2Int a, Vector2Int b)
    {
        return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
    }

    // SOURCE: BFS.ipynb -> a_star_search
    // maze[y, x] == true -> blocked.
    // g  = cost from start (each step = 1)
    // f1 = h       -> Best-First Search uses this as priority
    // f2 = g + h   -> A* uses this as priority
    // Returns the path from start to goal, or null if there is no path.
    // visited_order (optional) collects expanded cells for the debug view.
    public static List<Vector2Int> a_star_search(bool[,] maze, Vector2Int start, Vector2Int goal,
                                                 List<Vector2Int> visited_order = null, bool best_first = false)
    {
        int width = maze.GetLength(1), height = maze.GetLength(0);
        var open_set = new List<(int priority, Vector2Int cell)>();       // heapq in Python
        var g_score = new Dictionary<Vector2Int, int> { [start] = 0 };
        var f1_score = new Dictionary<Vector2Int, int> { [start] = heuristic(start, goal) };
        var f2_score = new Dictionary<Vector2Int, int> { [start] = g_score[start] + f1_score[start] };
        open_set.Add((best_first ? f1_score[start] : f2_score[start], start));
        var came_from = new Dictionary<Vector2Int, Vector2Int>();
        var visited = new HashSet<Vector2Int>();
        Vector2Int[] directions = { new Vector2Int(-1, 0), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(0, 1) };

        while (open_set.Count > 0)
        {
            // heappop: take the entry with the smallest priority
            int best = 0;
            for (int i = 1; i < open_set.Count; i++)
                if (open_set[i].priority < open_set[best].priority) best = i;
            Vector2Int current = open_set[best].cell;
            open_set.RemoveAt(best);

            if (visited.Contains(current)) continue;
            visited_order?.Add(current);
            if (current == goal) break;
            visited.Add(current);

            foreach (Vector2Int d in directions)
            {
                Vector2Int neighbor = current + d;
                bool inside = 0 <= neighbor.x && neighbor.x < width && 0 <= neighbor.y && neighbor.y < height;
                if (!inside || maze[neighbor.y, neighbor.x] || visited.Contains(neighbor)) continue;

                int tentative_g = g_score[current] + 1;
                if (!g_score.ContainsKey(neighbor) || tentative_g < g_score[neighbor])
                {
                    g_score[neighbor] = tentative_g;
                    f1_score[neighbor] = heuristic(neighbor, goal);
                    f2_score[neighbor] = g_score[neighbor] + f1_score[neighbor];
                    open_set.Add((best_first ? f1_score[neighbor] : f2_score[neighbor], neighbor));
                    came_from[neighbor] = current;
                }
            }
        }

        if (goal != start && !came_from.ContainsKey(goal)) return null;   // no path

        // Rebuild the path backwards from the goal (same as the notebook)
        var path = new List<Vector2Int>();
        Vector2Int node = goal;
        while (came_from.ContainsKey(node))
        {
            path.Add(node);
            node = came_from[node];
        }
        path.Add(start);
        path.Reverse();
        return path;
    }

    // GAME RULE (not AI): all cells a tank can reach in max_steps moves, with their step count.
    // Expands layer by layer from the start (breadth-first).
    public static Dictionary<Vector2Int, int> reachable(Arena arena, Vector2Int start, int max_steps,
                                                        HashSet<Vector2Int> occupied)
    {
        var seen = new Dictionary<Vector2Int, int> { [start] = 0 };
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(start);
        Vector2Int[] directions = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
        while (queue.Count > 0)
        {
            Vector2Int cur = queue.Dequeue();
            if (seen[cur] == max_steps) continue;
            foreach (Vector2Int d in directions)
            {
                Vector2Int next = cur + d;
                if (seen.ContainsKey(next) || arena.Blocked(next.x, next.y) || occupied.Contains(next)) continue;
                seen[next] = seen[cur] + 1;
                queue.Enqueue(next);
            }
        }
        return seen;
    }
}