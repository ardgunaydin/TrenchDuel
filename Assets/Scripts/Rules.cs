using UnityEngine;

// Game rules without graphics. Used by the game and later by AI-vs-AI simulations (genetic algorithm).
public static class Rules
{
    // A shell landed: damage walls and tanks. Returns the message to show.
    public static string apply_shot(Arena arena, Tank[] tanks, Tank shooter, ShotResult res)
    {
        if (res.hit == "wall") arena.HitWall(res.cell.x, res.cell.y);
        if (!res.hasCell) return "Missed (left the map)";
        string msg = "Missed";
        foreach (Tank tk in tanks)
        {
            if (!tk.Alive) continue;
            int dist = Mathf.Max(Mathf.Abs(tk.cell.x - res.cell.x), Mathf.Abs(tk.cell.y - res.cell.y));
            if (res.hitTank == tk)
            {
                tk.hp -= Config.DIRECT_DMG;
                msg = $"Direct hit! {tk.tankName} -{Config.DIRECT_DMG}";
            }
            else if (tk != shooter && dist <= 1)               // landed next to the tank
            {
                tk.hp -= Config.SPLASH_DMG;
                msg = $"Splash hit: {tk.tankName} -{Config.SPLASH_DMG}";
            }
            tk.hp = Mathf.Max(0, tk.hp);
        }
        return msg;
    }

    public static bool do_repair(Tank t)
    {
        if (t.repairs <= 0) return false;
        t.repairs -= 1;
        t.hp = Mathf.Min(Config.MAX_HP, t.hp + Config.REPAIR_HP);
        return true;
    }
}