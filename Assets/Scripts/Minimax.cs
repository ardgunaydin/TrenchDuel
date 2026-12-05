using System.Collections.Generic;
using UnityEngine;

// The "board" of the minimax search: only what matters for the decision.
// It is a struct, so "Board nb = b;" makes a COPY (like dict(b) in Python).
public struct Board
{
    public Vector2Int ai, human;        // positions
    public float ai_hp, human_hp;       // float, because we use expected damage
    public int ai_rep, human_rep;       // repairs left
}

// One possible move in the search.
public struct Move
{
    public string type;                 // "fire", "repair" or "move"
    public Vector2Int cell;             // target cell for "move"
}

// Hard mode AI.
// SOURCE: Tic_Tac_Toe.ipynb -> minimax(b, depth, is_maximizing), best_move(), check_winner()  +  MiniMax.pdf
// Same idea as tic-tac-toe: the AI ("O") maximizes, the player ("X") minimizes.
// Differences, because our game is much bigger:
//   - we cannot search until the end of the game -> MAX_DEPTH = 2 (AI move + player answer),
//     then evaluate() gives a score (HP difference) instead of +1 / -1 / 0
//   - moves: fire, repair, or go to one of 4 candidate cells (not all cells)
//   - result of a shot = EXPECTED damage, computed with the MLP aim (step 6)
public class Minimax
{
    public const int MAX_DEPTH = 2;
    public float aim_error = 0.2f;      // hard mode aims better than normal mode (0.4)

    Arena arena;
    Vector2 wind;
    // Cache: (from, to) -> expected damage and the aim. The same pair is asked many times.
    Dictionary<(Vector2Int, Vector2Int), float> damageCache = new Dictionary<(Vector2Int, Vector2Int), float>();
    Dictionary<(Vector2Int, Vector2Int), AIAction> aimCache = new Dictionary<(Vector2Int, Vector2Int), AIAction>();

    public Minimax(Arena arena, Vector2 wind)
    {
        this.arena = arena;
        this.wind = wind;
    }

    // If a tank at src fires at dst, how much damage do we expect?
    // Direct hit is not certain (the shell is noisy), so: 60% direct + 40% splash.
    public float expected_damage(Vector2Int src, Vector2Int dst)
    {
        var key = (src, dst);
        if (!damageCache.ContainsKey(key))
        {
            int miss;
            AIAction aim;
            if (AimModel.Load()) aim = AimModel.best_aim_cells(arena, src, dst, wind, null, null, out miss);
            else { aim = new AIAction { type = "fire" }; miss = int.MaxValue; }    // no MLP file: cannot aim
            damageCache[key] = miss == 0 ? 0.6f * Config.DIRECT_DMG + 0.4f * Config.SPLASH_DMG
                             : miss == 1 ? Config.SPLASH_DMG
                             : 0f;
            aimCache[key] = aim;
        }
        return damageCache[key];
    }

    static Board make_board(Tank me, Tank enemy)
    {
        return new Board
        {
            ai = me.cell,
            human = enemy.cell,
            ai_hp = me.hp,
            human_hp = enemy.hp,
            ai_rep = me.repairs,
            human_rep = enemy.repairs
        };
    }

    // SOURCE: Tic_Tac_Toe.ipynb -> check_winner(b, player). Here: the other tank has no HP left.
    public static bool check_winner(Board b, bool aiPlayer)
    {
        return aiPlayer ? b.human_hp <= 0 : b.ai_hp <= 0;
    }

    // Instead of every reachable cell (up to ~40) we try only 4 meaningful cells,
    // so the tree stays small: closest to the enemy, farthest, most cover + far, most cover + close.
    List<Vector2Int> candidate_cells(Vector2Int pos, Vector2Int epos)
    {
        var opts = new List<Vector2Int>();
        foreach (Vector2Int c in Pathfinding.reachable(arena, pos, Config.MOVE_RANGE, new HashSet<Vector2Int> { epos }).Keys)
            if (c != pos) opts.Add(c);
        var picks = new List<Vector2Int>();
        if (opts.Count == 0) return picks;

        Vector2Int closest = opts[0], farthest = opts[0], coverFar = opts[0], coverNear = opts[0];
        foreach (Vector2Int c in opts)
        {
            int d = Pathfinding.heuristic(c, epos);
            int cv = cover(c, epos);
            if (d < Pathfinding.heuristic(closest, epos)) closest = c;
            if (d > Pathfinding.heuristic(farthest, epos)) farthest = c;
            if (cv * 100 + d > cover(coverFar, epos) * 100 + Pathfinding.heuristic(coverFar, epos)) coverFar = c;
            if (cv * 100 - d > cover(coverNear, epos) * 100 - Pathfinding.heuristic(coverNear, epos)) coverNear = c;
        }
        foreach (Vector2Int c in new[] { closest, farthest, coverFar, coverNear })
            if (!picks.Contains(c)) picks.Add(c);
        return picks;
    }

    // Walls between cell c and the enemy at epos (same as AIController.cover_score).
    int cover(Vector2Int c, Vector2Int epos)
    {
        int sx = epos.x > c.x ? 1 : (epos.x < c.x ? -1 : 0);
        int sy = epos.y > c.y ? 1 : (epos.y < c.y ? -1 : 0);
        int score = 0;
        if (sx != 0 && arena.Blocked(c.x + sx, c.y)) score++;
        if (sy != 0 && arena.Blocked(c.x, c.y + sy)) score++;
        if (sx != 0 && sy != 0 && arena.Blocked(c.x + sx, c.y + sy)) score++;
        return score;
    }

    // All moves of one player (in tic-tac-toe: all empty squares).
    List<Move> possible_moves(Board b, bool aiPlayer)
    {
        Vector2Int pos = aiPlayer ? b.ai : b.human;
        Vector2Int epos = aiPlayer ? b.human : b.ai;
        float hp = aiPlayer ? b.ai_hp : b.human_hp;
        int rep = aiPlayer ? b.ai_rep : b.human_rep;

        var moves = new List<Move>();
        foreach (Vector2Int c in candidate_cells(pos, epos)) moves.Add(new Move { type = "move", cell = c });
        if (rep > 0 && hp < Config.MAX_HP) moves.Add(new Move { type = "repair" });
        moves.Add(new Move { type = "fire" });          // always possible (0 damage if it cannot hit = "wait")
        return moves;
    }

    // Returns the NEW board after the move (in tic-tac-toe: b[i] = "O", and later b[i] = " ").
    Board apply_move(Board b, Move m, bool aiPlayer)
    {
        Board nb = b;                                   // copy
        if (m.type == "fire")
        {
            if (aiPlayer) nb.human_hp -= expected_damage(b.ai, b.human);
            else nb.ai_hp -= expected_damage(b.human, b.ai);
        }
        else if (m.type == "repair")
        {
            if (aiPlayer) { nb.ai_rep--; nb.ai_hp = Mathf.Min(Config.MAX_HP, b.ai_hp + Config.REPAIR_HP); }
            else { nb.human_rep--; nb.human_hp = Mathf.Min(Config.MAX_HP, b.human_hp + Config.REPAIR_HP); }
        }
        else
        {
            if (aiPlayer) nb.ai = m.cell; else nb.human = m.cell;
        }
        return nb;
    }

    // The search stopped before the end of the game: how good is this board for the AI?
    // HP difference + half of "who can hit whom from here next turn" (cover is worth something)
    // - a small penalty for being too far away (otherwise the AI would never come closer).
    float evaluate(Board b)
    {
        int d = Pathfinding.heuristic(b.ai, b.human);
        return b.ai_hp - b.human_hp
             + 0.5f * expected_damage(b.ai, b.human)
             - 0.5f * expected_damage(b.human, b.ai)
             - 0.5f * Mathf.Max(0, d - 12);
    }

    // ------------------------------------------------------------------
    // SOURCE: Tic_Tac_Toe.ipynb -> minimax(b, depth, is_maximizing)
    // ------------------------------------------------------------------
    public float minimax(Board b, int depth, bool is_maximizing)
    {
        if (check_winner(b, true)) return 1000 - depth;          // AI wins (tic-tac-toe: +1)
        if (check_winner(b, false)) return -1000 + depth;        // player wins (tic-tac-toe: -1)
        if (depth >= MAX_DEPTH) return evaluate(b);               // depth limit (not in tic-tac-toe)

        if (is_maximizing)
        {
            float best_score = float.NegativeInfinity;
            foreach (Move m in possible_moves(b, true))
            {
                float score = minimax(apply_move(b, m, true), depth + 1, false);
                best_score = Mathf.Max(score, best_score);
            }
            return best_score;
        }
        else
        {
            float best_score = float.PositiveInfinity;
            foreach (Move m in possible_moves(b, false))
            {
                float score = minimax(apply_move(b, m, false), depth + 1, true);
                best_score = Mathf.Min(score, best_score);
            }
            return best_score;
        }
    }

    // ------------------------------------------------------------------
    // SOURCE: Tic_Tac_Toe.ipynb -> best_move()
    // Tries every AI move, scores it with minimax (the player answers next), keeps the best one.
    // ------------------------------------------------------------------
    public AIAction best_move(Tank me, Tank enemy, out float best_score, out string moveName)
    {
        Board board = make_board(me, enemy);
        best_score = float.NegativeInfinity;
        Move move = new Move { type = "fire" };
        foreach (Move m in possible_moves(board, true))
        {
            float score = minimax(apply_move(board, m, true), 1, false);
            if (score > best_score)
            {
                best_score = score;
                move = m;
            }
        }

        moveName = move.type == "move" ? $"move to ({move.cell.x},{move.cell.y})" : move.type;
        if (move.type == "repair") return new AIAction { type = "repair" };
        if (move.type == "move")
        {
            var occupied = new HashSet<Vector2Int> { enemy.cell };
            var path = Pathfinding.a_star_search(arena.AsMaze(occupied), me.cell, move.cell);
            if (path != null && path.Count > 1) return new AIAction { type = "move", path = path };
        }
        expected_damage(board.ai, board.human);                   // makes sure the aim is in the cache
        AIAction aim = aimCache[(board.ai, board.human)];
        aim.heading += Random.Range(-4f, 4f) * aim_error;         // small error, like AIController.Noisy
        aim.power += Random.Range(-0.5f, 0.5f) * aim_error;
        return aim;
    }
}