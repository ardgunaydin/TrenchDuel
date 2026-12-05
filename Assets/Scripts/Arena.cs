using System.Collections.Generic;
using UnityEngine;

// Turns two merged Prim mazes into the battlefield and draws it.
public class Arena : MonoBehaviour
{
    public Sprite cellSprite;
    public Color emptyColor = new Color(0.34f, 0.38f, 0.28f);
    public Color wallColor = new Color(0.59f, 0.43f, 0.27f);
    public Color concreteColor = new Color(0.43f, 0.43f, 0.45f);

    public int[,] grid;                                   // [y, x] = EMPTY / WALL / CONCRETE
    public Dictionary<Vector2Int, int> wallHp = new Dictionary<Vector2Int, int>();
    public Vector2Int[] spawns;
    SpriteRenderer[,] cells;

    void Start()
    {
        // Center the camera on the grid (row y is drawn downwards).
        // The camera is moved up by 3 cells and zoomed out, so the top ~30% of the screen
        // is empty and the HUD box does not cover the map.
        Camera.main.transform.position = new Vector3((Config.GRID_W - 1) / 2f, -(Config.GRID_H - 1) / 2f + 3f, -10);
        Camera.main.orthographicSize = Config.GRID_H / 2f + 3.5f;
    }

    public void Generate()
    {
        bool[,] maze = MazeGenerator.merge_mazes(
            MazeGenerator.generate_random_maze(Config.MAZE_W, Config.MAZE_H),
            MazeGenerator.generate_random_maze(Config.MAZE_W, Config.MAZE_H));

        grid = new int[Config.GRID_H, Config.GRID_W];
        wallHp.Clear();
        var inner = new List<Vector2Int>();
        for (int y = 0; y < Config.GRID_H; y++)
            for (int x = 0; x < Config.GRID_W; x++)
            {
                grid[y, x] = maze[y, x] ? Config.WALL : Config.EMPTY;
                bool isInner = x > 0 && y > 0 && x < Config.GRID_W - 1 && y < Config.GRID_H - 1;
                if (isInner && grid[y, x] == Config.WALL) inner.Add(new Vector2Int(x, y));
            }

        // Shuffle inner walls, open a few, turn some into concrete, the rest are bricks.
        for (int i = inner.Count - 1; i > 0; i--)
        {
            int j = MazeGenerator.random.Next(0, i + 1);
            (inner[i], inner[j]) = (inner[j], inner[i]);
        }
        int nOpen = (int)(inner.Count * Config.OPEN_RATIO);
        for (int i = 0; i < inner.Count; i++)
        {
            Vector2Int c = inner[i];
            if (i < nOpen) grid[c.y, c.x] = Config.EMPTY;
            else if (MazeGenerator.random.NextDouble() < Config.CONCRETE_RATIO) grid[c.y, c.x] = Config.CONCRETE;
            else wallHp[c] = Config.WALL_HP;
        }

        // Outer border is concrete.
        for (int x = 0; x < Config.GRID_W; x++) { grid[0, x] = Config.CONCRETE; grid[Config.GRID_H - 1, x] = Config.CONCRETE; }
        for (int y = 0; y < Config.GRID_H; y++) { grid[y, 0] = Config.CONCRETE; grid[y, Config.GRID_W - 1] = Config.CONCRETE; }

        spawns = new[] { new Vector2Int(1, 1), new Vector2Int(Config.GRID_W - 2, Config.GRID_H - 2) };
        foreach (var s in spawns) grid[s.y, s.x] = Config.EMPTY;

        Draw();
    }

    public Vector3 CellToWorld(int x, int y) => new Vector3(x, -y, 0);

    public bool InBounds(int x, int y) => 0 <= x && x < Config.GRID_W && 0 <= y && y < Config.GRID_H;

    public bool Blocked(int x, int y) => !InBounds(x, y) || grid[y, x] != Config.EMPTY;

    // Converts the grid to the teacher's maze format for A*: true = cannot walk here.
    public bool[,] AsMaze(HashSet<Vector2Int> occupied)
    {
        bool[,] maze = new bool[Config.GRID_H, Config.GRID_W];
        for (int y = 0; y < Config.GRID_H; y++)
            for (int x = 0; x < Config.GRID_W; x++)
                maze[y, x] = grid[y, x] != Config.EMPTY || occupied.Contains(new Vector2Int(x, y));
        return maze;
    }

    // A shell hit a wall: bricks lose 1 HP and disappear at 0, concrete is not damaged.
    public void HitWall(int x, int y)
    {
        var c = new Vector2Int(x, y);
        if (grid[y, x] != Config.WALL) return;
        wallHp[c] -= 1;
        if (wallHp[c] <= 0)
        {
            grid[y, x] = Config.EMPTY;
            wallHp.Remove(c);
        }
        Draw();
    }

    public void Draw()
    {
        if (cells == null)
        {
            cells = new SpriteRenderer[Config.GRID_H, Config.GRID_W];
            for (int y = 0; y < Config.GRID_H; y++)
                for (int x = 0; x < Config.GRID_W; x++)
                {
                    var go = new GameObject($"Cell {x},{y}");
                    go.transform.parent = transform;
                    go.transform.position = CellToWorld(x, y);
                    go.transform.localScale = Vector3.one * 0.95f;    // small gap = grid lines
                    cells[y, x] = go.AddComponent<SpriteRenderer>();
                    cells[y, x].sprite = cellSprite;
                }
        }
        for (int y = 0; y < Config.GRID_H; y++)
            for (int x = 0; x < Config.GRID_W; x++)
                cells[y, x].color = grid[y, x] == Config.EMPTY ? emptyColor
                                  : grid[y, x] == Config.WALL ? wallColor : concreteColor;
    }
}