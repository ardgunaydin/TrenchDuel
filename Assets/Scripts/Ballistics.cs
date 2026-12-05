using System.Collections.Generic;
using UnityEngine;

// Result of one simulated shot.
public class ShotResult
{
    public List<Vector3> path = new List<Vector3>();   // (x, y, z) points in grid coordinates
    public Vector2 impact;                             // where the shell stopped
    public bool hasCell;                               // false if it left the map
    public Vector2Int cell;                            // cell where it stopped
    public string hit;                                 // "tank", "wall", "ground" or "out"
    public Tank hitTank;                               // the tank hit directly (or null)
}

// Ballistic curve (projectile motion) with wind.
// z(t) = v*sin(theta)*t - 1/2*g*t^2, horizontal speed v*cos(theta), wind = constant sideways acceleration.
public static class Ballistics
{
    // Initial velocity from heading (direction on the ground), elevation angle and power.
    public static Vector3 launch_velocity(float heading_deg, float angle_deg, float power)
    {
        float v = power * Config.POWER_SCALE;
        float th = angle_deg * Mathf.Deg2Rad, ph = heading_deg * Mathf.Deg2Rad;
        return new Vector3(v * Mathf.Cos(th) * Mathf.Cos(ph),
                           v * Mathf.Cos(th) * Mathf.Sin(ph),
                           v * Mathf.Sin(th));
    }

    // Simulates the shot in small time steps until it hits a tank, a wall, the ground or leaves the map.
    public static ShotResult simulate(Arena arena, Vector2Int start, float heading, float angle, float power,
                                      Vector2 wind, Tank[] tanks, Tank shooter, bool record = true)
    {
        var r = new ShotResult();
        float x = start.x, y = start.y, z = 0.3f;              // the barrel is a bit above the ground
        Vector3 v = launch_velocity(heading, angle, power);
        float vx = v.x, vy = v.y, vz = v.z;
        float t = 0f;
        while (t < 20f)
        {
            vx += wind.x * Config.SIM_DT;                       // wind pushes sideways
            vy += wind.y * Config.SIM_DT;
            vz -= Config.GRAVITY * Config.SIM_DT;               // gravity pulls down
            x += vx * Config.SIM_DT;
            y += vy * Config.SIM_DT;
            z += vz * Config.SIM_DT;
            t += Config.SIM_DT;
            if (record) r.path.Add(new Vector3(x, y, z));

            int cx = Mathf.RoundToInt(x), cy = Mathf.RoundToInt(y);
            r.impact = new Vector2(x, y);
            r.cell = new Vector2Int(cx, cy);
            if (!arena.InBounds(cx, cy)) { r.hasCell = false; r.hit = "out"; return r; }
            r.hasCell = true;

            // Direct hit on a tank (not the shooter) while the shell is low
            if (z < 0.6f && tanks != null)
                foreach (Tank tk in tanks)
                    if (tk != shooter && tk.Alive && tk.cell == r.cell) { r.hit = "tank"; r.hitTank = tk; return r; }

            if (arena.grid[cy, cx] != Config.EMPTY && z < Config.WALL_HEIGHT) { r.hit = "wall"; return r; }
            if (z <= 0f) { r.hit = "ground"; return r; }
        }
        r.hit = "ground";
        return r;
    }
}