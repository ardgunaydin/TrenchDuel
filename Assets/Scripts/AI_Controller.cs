using System.Collections.Generic;
using UnityEngine;

// What the AI wants to do this turn.
public class AIAction
{
    public string type;                 // "fire", "move" or "repair"
    public float heading, angle, power; // for "fire"
    public List<Vector2Int> path;       // for "move"
}

// The AI brain. One turn:
//   1) the neural network finds the best shot          -> function_approximation_PY.ipynb
//   2) describe the situation with attribute values    -> features
//   3) the decision tree (ID3, entropy) chooses the action -> decision_tree.pdf
//   4) if it moves, A* finds the path                  -> BFS.ipynb
public class AIController
{
    public Personality p = new Personality();
    public float aim_error = 0.4f;      // 0 = perfect aim, bigger = more random error

    // For the HUD / debugging
    public Dictionary<string, string> lastFeatures;
    public string lastAction = "";

    public AIAction Decide(Arena arena, Tank me, Tank enemy, Vector2 wind, Tank[] tanks)
    {
        // 1) Aim: MLP if aim_mlp.json exists, otherwise the slow brute force search
        int miss;
        AIAction aim = AimModel.Load()
            ? AimModel.best_aim(arena, me, enemy, wind, tanks, out miss)
            : brute_force_aim(arena, me, enemy, wind, tanks, out miss);
        bool line = miss <= 1;                                    // can hit or splash the enemy

        // 2) Features
        int dist = Pathfinding.heuristic(me.cell, enemy.cell);
        var f = DecisionTree.features(me, enemy, line, dist, p);

        // 3) Decision tree
        string action = DecisionTree.choose_action(f);
        lastFeatures = f;
        lastAction = action;

        if (action == "repair" && me.repairs > 0)
            return new AIAction { type = "repair" };
        if (action == "attack" && line)
            return Noisy(aim);

        // 4) hide / approach: choose a goal cell, then A*
        var occupied = new HashSet<Vector2Int> { enemy.cell };
        var options = Pathfinding.reachable(arena, me.cell, Config.MOVE_RANGE, occupied);
        Vector2Int goal = pick_goal(arena, options.Keys, enemy, action);
        var path = Pathfinding.a_star_search(arena.AsMaze(occupied), me.cell, goal);
        if (path != null && path.Count > 1)
            return new AIAction { type = "move", path = path };
        if (line) return Noisy(aim);                              // cannot move -> fire anyway
        return new AIAction { type = "repair" };
    }

    // Adds a small random error so the AI is beatable.
    AIAction Noisy(AIAction aim)
    {
        aim.heading += Random.Range(-4f, 4f) * aim_error;
        aim.power += Random.Range(-0.5f, 0.5f) * aim_error;
        return aim;
    }

    // How many walls are between this cell and the enemy (cover).
    public static int cover_score(Arena arena, Vector2Int c, Tank enemy)
    {
        int sx = enemy.cell.x > c.x ? 1 : (enemy.cell.x < c.x ? -1 : 0);
        int sy = enemy.cell.y > c.y ? 1 : (enemy.cell.y < c.y ? -1 : 0);
        int score = 0;
        if (sx != 0 && arena.Blocked(c.x + sx, c.y)) score++;
        if (sy != 0 && arena.Blocked(c.x, c.y + sy)) score++;
        if (sx != 0 && sy != 0 && arena.Blocked(c.x + sx, c.y + sy)) score++;
        return score;
    }

    // hide     -> the cell with the most cover, then the farthest from the enemy
    // approach -> the cell whose distance to the enemy is closest to keep_dist, prefer cover
    Vector2Int pick_goal(Arena arena, IEnumerable<Vector2Int> options, Tank enemy, string action)
    {
        Vector2Int best = enemy.cell;
        float bestScore = float.MinValue;
        foreach (Vector2Int c in options)
        {
            int d = Pathfinding.heuristic(c, enemy.cell);
            int cover = cover_score(arena, c, enemy);
            float score = action == "hide"
                ? cover * 100 + d
                : -Mathf.Abs(d - p.keep_dist) * 10 + cover;
            if (score > bestScore) { bestScore = score; best = c; }
        }
        return best;
    }

    // BACKUP aim (only if aim_mlp.json is missing): try 13 x 19 = 247 angle/power combinations,
    // keep the one that lands closest to the enemy. miss = 0 direct hit, 1 = next to the enemy.
    public static AIAction brute_force_aim(Arena arena, Tank me, Tank enemy, Vector2 wind, Tank[] tanks, out int miss)
    {
        var best = new AIAction { type = "fire", angle = 45, power = 5 };
        miss = int.MaxValue;
        float heading = Mathf.Atan2(enemy.cell.y - me.cell.y, enemy.cell.x - me.cell.x) * Mathf.Rad2Deg;
        best.heading = heading;
        for (float a = Config.ANGLE_MIN; a <= Config.ANGLE_MAX; a += 5f)
            for (float pw = Config.POWER_MIN; pw <= Config.POWER_MAX; pw += 0.5f)
            {
                ShotResult r = Ballistics.simulate(arena, me.cell, heading, a, pw, wind, tanks, me, false);
                int m = r.hitTank == enemy ? 0
                      : r.hasCell ? Mathf.Max(Mathf.Abs(r.cell.x - enemy.cell.x), Mathf.Abs(r.cell.y - enemy.cell.y))
                      : int.MaxValue;
                if (m < miss) { miss = m; best.angle = a; best.power = pw; }
            }
        return best;
    }
}