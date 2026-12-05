using UnityEngine;

// Plays a whole round AI against AI without animation (no coroutines, no waiting).
// Used by the genetic algorithm to measure how good a personality is (fitness).
public static class Simulator
{
    public const int MAX_TURNS = 60;     // stop endless rounds (both hiding)

    // Returns 1 if ai0 wins, 0 otherwise. hpDiff = HP of tank 0 minus HP of tank 1 at the end.
    // The seed fixes the map, the wind and the aim errors, so every individual plays the SAME matches.
    public static int play_match(Arena arena, Tank[] tanks, AIController ai0, AIController ai1, int seed, out int hpDiff)
    {
        MazeGenerator.random = new System.Random(seed);   // same map for the same seed
        Random.InitState(seed);                           // same wind and aim errors
        arena.Generate();
        var ais = new[] { ai0, ai1 };
        for (int i = 0; i < 2; i++)
        {
            tanks[i].hp = Config.MAX_HP;
            tanks[i].repairs = Config.MAX_REPAIRS;
            tanks[i].Place(arena, arena.spawns[(i + seed) % 2]);   // swap start corners every other seed
        }

        int turn = seed % 2;                                       // swap who starts too
        for (int n = 0; n < MAX_TURNS && tanks[0].Alive && tanks[1].Alive; n++)
        {
            Tank me = tanks[turn], enemy = tanks[1 - turn];
            float a = Random.Range(0f, 2f * Mathf.PI), s = Random.Range(0f, Config.WIND_MAX);
            Vector2 wind = new Vector2(Mathf.Cos(a) * s, Mathf.Sin(a) * s);

            AIAction act = ais[turn].Decide(arena, me, enemy, wind, tanks);
            if (act.type == "fire")
            {
                ShotResult r = Ballistics.simulate(arena, me.cell, act.heading, act.angle, act.power, wind, tanks, me, false);
                Rules.apply_shot(arena, tanks, me, r);
            }
            else if (act.type == "move") me.Place(arena, act.path[act.path.Count - 1]);   // jump to the end of the A* path
            else Rules.do_repair(me);
            turn = 1 - turn;
        }
        hpDiff = tanks[0].hp - tanks[1].hp;
        return (tanks[0].Alive && !tanks[1].Alive) ? 1 : 0;
    }
}