using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Runs the game: menu, rounds, turns, player input, shooting and the AI turn.
public class GameManager : MonoBehaviour
{
    public Arena arena;
    public Sprite tankSprite;     // Circle (also used for the shell)
    public Sprite cellSprite;     // Square (move highlights and the barrel)

    Tank[] tanks;
    int turn = 0;                 // 0 = player, 1 = AI
    bool busy = false;            // true while something is animating
    bool gameOver = false;
    int[] score = new int[2];
    Vector2 wind;                 // changes every turn
    string message = "";
    List<GameObject> highlights = new List<GameObject>();
    GameObject shell, shadow;
    List<GameObject> aimDots = new List<GameObject>();   // predicted path (no wind)
    GameObject landMarker;                               // where the shot would land without wind
    GameObject windShaft, windHead;                      // wind arrow above the map
    AIController ai = new AIController();
    string mode = "";                                    // "Easy", "Normal", "Hard" or "PvP"
    bool inMenu = true;                                  // the menu is shown at the start and after Esc
    string aiInfo = "";                                  // what the AI decided last time (HUD)

    Tank Current => tanks[turn];
    Tank Other => tanks[1 - turn];

    void Start()
    {
        tanks = new[] {
            CreateTank("Player", new Color(0.35f, 0.63f, 0.9f), false),
            CreateTank("AI", new Color(0.9f, 0.39f, 0.35f), true)
        };
        shell = MakeDot("Shell", new Color(1f, 0.95f, 0.8f), 6);
        shadow = MakeDot("Shadow", new Color(0f, 0f, 0f, 0.5f), 5);
        for (int i = 0; i < 40; i++)
            aimDots.Add(MakeDot("AimDot", new Color(1f, 1f, 1f, 0.6f), 4));
        landMarker = MakeDot("LandMarker", new Color(1f, 0.85f, 0.2f, 0.7f), 4);
        landMarker.transform.localScale = Vector3.one * 0.5f;
        windShaft = new GameObject("WindShaft");
        var ws = windShaft.AddComponent<SpriteRenderer>();
        ws.sprite = cellSprite; ws.color = new Color(0.7f, 0.85f, 1f); ws.sortingOrder = 4;
        windHead = MakeDot("WindHead", new Color(0.7f, 0.85f, 1f), 4);
        windHead.transform.localScale = Vector3.one * 0.35f;
        windHead.SetActive(true);
        Debug.Log(DecisionTree.Describe());          // prints the rule base entropies and the tree
        NewRound();                                  // a map in the background of the menu
    }

    // Menu choice. The four modes use different AI algorithms.
    void StartGame(string newMode)
    {
        mode = newMode;
        inMenu = false;
        gameOver = false;
        score = new int[2];
        aiInfo = "";
        tanks[1].isAI = mode != "PvP";
        tanks[0].tankName = mode == "PvP" ? "Player 1" : "Player";
        tanks[1].tankName = mode == "PvP" ? "Player 2" : "AI";
        if (mode == "Easy")
        {
            ai.p = new Personality();                // default thresholds
            ai.aim_error = 0.8f;                     // aims badly
        }
        else if (mode == "Normal")
        {
            ai.p = Personality.LoadBest();           // thresholds found by the genetic algorithm
            ai.aim_error = 0.4f;
        }
        Debug.Log($"Mode {mode}, AI personality: {ai.p}");
        NewRound();
    }

    Tank CreateTank(string tankName, Color color, bool isAI)
    {
        var go = new GameObject(tankName);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = tankSprite;
        sr.color = color;
        sr.sortingOrder = 2;                       // draw above cells and highlights
        go.transform.localScale = Vector3.one * 0.8f;
        var t = go.AddComponent<Tank>();
        t.tankName = tankName;
        t.isAI = isAI;
        t.Init(cellSprite);
        return t;
    }

    GameObject MakeDot(string dotName, Color color, int order)
    {
        var go = new GameObject(dotName);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = tankSprite;
        sr.color = color;
        sr.sortingOrder = order;
        go.transform.localScale = Vector3.one * 0.2f;
        go.SetActive(false);
        return go;
    }

    void NewRound()
    {
        StopAllCoroutines();
        shell.SetActive(false);
        shadow.SetActive(false);
        arena.Generate();
        for (int i = 0; i < 2; i++)
        {
            tanks[i].hp = Config.MAX_HP;
            tanks[i].repairs = Config.MAX_REPAIRS;
            tanks[i].Place(arena, arena.spawns[i]);
        }
        turn = 0;
        busy = false;
        message = "New round";
        NewWind();
        ShowReachable();
    }

    void NewWind()
    {
        float a = Random.Range(0f, 2f * Mathf.PI);
        float s = Random.Range(0f, Config.WIND_MAX);
        wind = new Vector2(Mathf.Cos(a) * s, Mathf.Sin(a) * s);
        UpdateWindArrow();
    }

    // Arrow above the map: points where the wind blows, longer = stronger.
    void UpdateWindArrow()
    {
        float strength = Mathf.Sqrt(wind.x * wind.x + wind.y * wind.y);
        float len = 0.4f + 1.6f * strength / Config.WIND_MAX;
        float deg = Mathf.Atan2(-wind.y, wind.x) * Mathf.Rad2Deg;          // grid y is flipped on screen
        Vector3 dir = new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad), 0);
        Vector3 origin = new Vector3(Config.GRID_W - 4, 1.6f, -0.2f);
        windShaft.transform.position = origin + dir * (len / 2f);
        windShaft.transform.localRotation = Quaternion.Euler(0, 0, deg);
        windShaft.transform.localScale = new Vector3(len, 0.15f, 1f);
        windHead.transform.position = origin + dir * len;
    }

    // Dotted line + yellow marker: where the shot would go WITHOUT wind.
    // The player still has to correct for the wind himself (skill).
    void UpdateAimPreview()
    {
        bool show = !busy && !gameOver && !inMenu && !Current.isAI;
        ShotResult r = null;
        if (show)
            r = Ballistics.simulate(arena, Current.cell, Current.heading, Current.angle, Current.power,
                                    new Vector2(0f, 0f), tanks, Current);
        for (int i = 0; i < aimDots.Count; i++)
        {
            int idx = i * 6;
            bool on = show && idx < r.path.Count;
            aimDots[i].SetActive(on);
            if (on)
            {
                Vector3 p = r.path[idx];
                aimDots[i].transform.position = new Vector3(p.x, -p.y + p.z * 0.5f, -0.25f);
                aimDots[i].transform.localScale = Vector3.one * 0.1f;
            }
        }
        landMarker.SetActive(show);
        if (show) landMarker.transform.position = new Vector3(r.impact.x, -r.impact.y, -0.25f);
    }

    HashSet<Vector2Int> Occupied() => new HashSet<Vector2Int> { Other.cell };

    // Green cells = where the player can move this turn.
    void ShowReachable()
    {
        foreach (var h in highlights) Destroy(h);
        highlights.Clear();
        if (busy || gameOver || inMenu || Current.isAI) return;
        foreach (Vector2Int c in Pathfinding.reachable(arena, Current.cell, Config.MOVE_RANGE, Occupied()).Keys)
        {
            if (c == Current.cell) continue;
            var go = new GameObject("Highlight");
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = cellSprite;
            sr.color = new Color(0.5f, 0.9f, 0.5f, 0.35f);
            sr.sortingOrder = 1;
            go.transform.position = arena.CellToWorld(c.x, c.y);
            go.transform.localScale = Vector3.one * 0.95f;
            highlights.Add(go);
        }
    }

    void Update()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        if (inMenu)
        {
            // Keys 1-4 do the same as the menu buttons
            if (kb.digit1Key.wasPressedThisFrame) StartGame("Easy");
            if (kb.digit2Key.wasPressedThisFrame) StartGame("Normal");
            if (kb.digit3Key.wasPressedThisFrame) StartGame("Hard");
            if (kb.digit4Key.wasPressedThisFrame) StartGame("PvP");
            return;
        }
        if (kb.escapeKey.wasPressedThisFrame)            // back to the menu
        {
            StopAllCoroutines();
            busy = false;
            inMenu = true;
            UpdateAimPreview();
            ShowReachable();
            return;
        }

        if (kb.nKey.wasPressedThisFrame)
        {
            if (gameOver) { score = new int[2]; gameOver = false; }
            NewRound();
            return;
        }
        if (busy || gameOver || Current.isAI) { UpdateAimPreview(); return; }

        Tank t = Current;
        float dt = Time.deltaTime;
        if (kb.upArrowKey.isPressed) t.angle = Mathf.Min(Config.ANGLE_MAX, t.angle + 30f * dt);
        if (kb.downArrowKey.isPressed) t.angle = Mathf.Max(Config.ANGLE_MIN, t.angle - 30f * dt);
        if (kb.rightArrowKey.isPressed) t.power = Mathf.Min(Config.POWER_MAX, t.power + 4f * dt);
        if (kb.leftArrowKey.isPressed) t.power = Mathf.Max(Config.POWER_MIN, t.power - 4f * dt);

        // The barrel follows the mouse
        Vector3 w = Camera.main.ScreenToWorldPoint(mouse.position.ReadValue());
        Vector2 g = new Vector2(w.x, -w.y);                       // world -> grid coordinates
        t.heading = Mathf.Atan2(g.y - t.cell.y, g.x - t.cell.x) * Mathf.Rad2Deg;
        t.UpdateBarrel();

        UpdateAimPreview();

        if (kb.spaceKey.wasPressedThisFrame) { Fire(t.heading, t.angle, t.power); UpdateAimPreview(); return; }
        if (kb.rKey.wasPressedThisFrame) { Repair(); return; }

        if (mouse.leftButton.wasPressedThisFrame)
        {
            var cell = new Vector2Int(Mathf.RoundToInt(g.x), Mathf.RoundToInt(g.y));
            var options = Pathfinding.reachable(arena, t.cell, Config.MOVE_RANGE, Occupied());
            if (options.ContainsKey(cell) && cell != t.cell)
            {
                var path = Pathfinding.a_star_search(arena.AsMaze(Occupied()), t.cell, cell);
                if (path != null) StartCoroutine(MoveAlong(t, path));
            }
        }
    }

    // ---------- actions ----------

    void Fire(float heading, float angle, float power)
    {
        ShotResult res = Ballistics.simulate(arena, Current.cell, heading, angle, power, wind, tanks, Current);
        StartCoroutine(AnimateShot(res));
    }

    // Plays back the simulated path: the shadow stays on the ground, the shell is drawn higher when z is higher.
    IEnumerator AnimateShot(ShotResult res)
    {
        busy = true;
        ShowReachable();
        shell.SetActive(true);
        shadow.SetActive(true);
        // Time based: every path point is SIM_DT seconds of flight, so we pick the point that
        // matches the time passed since the shot (same speed on fast and slow computers).
        float elapsed = 0f;
        int i = 0;
        while (i < res.path.Count)
        {
            Vector3 p = res.path[i];
            shadow.transform.position = new Vector3(p.x, -p.y, -0.2f);
            shell.transform.position = new Vector3(p.x, -p.y + p.z * 0.5f, -0.3f);
            shell.transform.localScale = Vector3.one * (0.2f + p.z * 0.05f);
            yield return null;                                     // wait one frame
            elapsed += Time.deltaTime;
            i = (int)(elapsed * Config.SHOT_ANIM_SPEED / Config.SIM_DT);
        }
        shell.SetActive(false);
        shadow.SetActive(false);
        message = Rules.apply_shot(arena, tanks, Current, res);
        busy = false;
        EndTurn();
    }

    void Repair()
    {
        if (Rules.do_repair(Current))
        {
            message = $"{Current.tankName} repaired +{Config.REPAIR_HP}";
            EndTurn();
        }
        else
        {
            message = "No repairs left";
            if (Current.isAI) EndTurn();
        }
    }

    // Walk the tank along the A* path, one cell at a time.
    IEnumerator MoveAlong(Tank t, List<Vector2Int> path)
    {
        busy = true;
        ShowReachable();                           // hides highlights while moving
        foreach (Vector2Int c in path)
        {
            t.Place(arena, c);
            yield return new WaitForSeconds(0.15f);
        }
        busy = false;
        EndTurn();
    }

    // ---------- turns and rounds ----------

    void EndTurn()
    {
        if (!Other.Alive) { StartCoroutine(RoundWon(turn)); return; }
        turn = 1 - turn;
        NewWind();
        ShowReachable();
        if (Current.isAI) StartCoroutine(AITurn());
    }

    IEnumerator RoundWon(int winner)
    {
        busy = true;
        score[winner]++;
        message = $"{tanks[winner].tankName} wins the round!";
        yield return new WaitForSeconds(1.5f);
        if (score[winner] >= Config.ROUNDS_TO_WIN)
        {
            gameOver = true;
            busy = false;
            message = $"{tanks[winner].tankName} WINS THE GAME!  (N = new game)";
            ShowReachable();
            yield break;
        }
        NewRound();
    }

    // ---------- AI turn ----------

    IEnumerator AITurn()
    {
        busy = true;
        yield return new WaitForSeconds(0.4f);
        Tank me = Current;
        AIAction act;
        if (mode == "Hard")
        {
            // Hard: minimax looks at every AI move and the player's best answer
            var mm = new Minimax(arena, wind);
            act = mm.best_move(me, Other, out float mmScore, out string moveName);
            aiInfo = $"AI (hard, minimax): {moveName.ToUpper()}   score {mmScore:0.0}";
        }
        else
        {
            // Easy / Normal: decision tree (with the default or the evolved personality)
            act = ai.Decide(arena, me, Other, wind, tanks);
            var f = ai.lastFeatures;
            aiInfo = $"AI ({mode.ToLower()}, decision tree): {ai.lastAction.ToUpper()}   (my_hp={f["my_hp"]}, enemy_hp={f["enemy_hp"]}, dist={f["dist"]}, line_of_fire={f["line_of_fire"]}, can_repair={f["can_repair"]})";
        }
        busy = false;
        if (act.type == "fire")
        {
            me.heading = act.heading; me.angle = act.angle; me.power = act.power;
            me.UpdateBarrel();
            Fire(act.heading, act.angle, act.power);
        }
        else if (act.type == "move") StartCoroutine(MoveAlong(me, act.path));
        else Repair();
    }

    // ---------- HUD ----------

    void OnGUI()
    {
        if (tanks == null) return;
        if (inMenu) { DrawMenu(); return; }
        GUI.skin.label.fontSize = 16;
        Tank p = tanks[0], a = tanks[1];
        GUI.Box(new Rect(5, 5, 960, 156), "");                          // dark background
        GUI.Label(new Rect(15, 10, 600, 24),
            $"{p.tankName}: {p.hp} HP ({p.repairs} repairs)     {a.tankName}: {a.hp} HP ({a.repairs} repairs)     Score {score[0]} - {score[1]}");
        GUI.Label(new Rect(15, 32, 600, 24), $"Turn: {Current.tankName}     {message}");

        DrawBar(15, 60, "Angle", (Current.angle - Config.ANGLE_MIN) / (Config.ANGLE_MAX - Config.ANGLE_MIN),
                $"{Current.angle:0}°", new Color(0.4f, 0.8f, 1f));
        DrawBar(15, 84, "Power", (Current.power - Config.POWER_MIN) / (Config.POWER_MAX - Config.POWER_MIN),
                $"{Current.power:0.0}", new Color(1f, 0.6f, 0.3f));
        float strength = Mathf.Sqrt(wind.x * wind.x + wind.y * wind.y);
        GUI.Label(new Rect(400, 60, 220, 24), $"Wind: {strength:0.0} / {Config.WIND_MAX:0.0}");
        GUI.Label(new Rect(400, 84, 220, 24), "(arrow above the map)");

        GUI.Label(new Rect(15, 105, 1000, 24),
            "Mouse: aim, click green cell = move | Up/Down: angle | Left/Right: power | Space: fire | R: repair | N: new round | Esc: menu");

        // Mode and what the AI chose last time
        GUI.Label(new Rect(650, 10, 300, 24), "Mode: " + mode);
        GUI.Label(new Rect(15, 128, 1000, 24), aiInfo);
    }

    // Main menu: one button per mode, with the AI algorithm it uses.
    void DrawMenu()
    {
        float w = 640, h = 360;
        float x = (Screen.width - w) / 2, y = (Screen.height - h) / 2;
        GUI.Box(new Rect(x, y, w, h), "");
        GUI.skin.label.fontSize = 32;
        GUI.Label(new Rect(x + 210, y + 15, 300, 45), "TRENCH DUEL");
        GUI.skin.label.fontSize = 16;
        GUI.Label(new Rect(x + 150, y + 60, 400, 24), "Turn-based tank artillery duel. Choose a mode:");

        GUI.skin.button.fontSize = 18;
        string[] modes = { "Easy", "Normal", "Hard", "PvP" };
        string[] info = {
            "decision tree, default personality, weak aim",
            "decision tree + personality from the genetic algorithm",
            "minimax search (depth 2) + better aim",
            "two players on one computer" };
        for (int i = 0; i < 4; i++)
        {
            float by = y + 100 + i * 60;
            if (GUI.Button(new Rect(x + 20, by, 150, 45), $"{i + 1}. {modes[i]}")) StartGame(modes[i]);
            GUI.Label(new Rect(x + 185, by + 12, 445, 24), info[i]);
        }
        GUI.Label(new Rect(x + 20, y + h - 30, 600, 24), "All AI modes aim with the neural network (MLP) and move with A*.");
    }

    // A label, an empty bar and a coloured part that shows the value (0..1).
    void DrawBar(float x, float y, string label, float value, string text, Color color)
    {
        GUI.Label(new Rect(x, y, 60, 22), label);
        GUI.Box(new Rect(x + 60, y + 3, 200, 16), "");
        GUI.color = color;
        GUI.DrawTexture(new Rect(x + 60, y + 3, 200 * Mathf.Clamp(value, 0f, 1f), 16), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(x + 270, y, 80, 22), text);
    }
}