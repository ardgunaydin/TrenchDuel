using System.Collections.Generic;

// SOURCE: maze_generator.ipynb / BFS.ipynb -> generate_random_maze, merge_mazes
public static class MazeGenerator
{
    public static System.Random random = new System.Random();

    // SOURCE: BFS.ipynb -> generate_random_maze (Randomized Prim)
    // true = wall, false = empty. Size: (2*height+1) x (2*width+1), indexed [y, x]
    public static bool[,] generate_random_maze(int width, int height)
    {
        bool[,] maze = new bool[height * 2 + 1, width * 2 + 1];
        for (int y = 0; y < maze.GetLength(0); y++)
            for (int x = 0; x < maze.GetLength(1); x++)
                maze[y, x] = true;

        bool in_bounds(int x, int y) => 0 <= x && x < width && 0 <= y && y < height;

        int[,] directions = { { 0, -1 }, { 0, 1 }, { -1, 0 }, { 1, 0 } };   // N, S, W, E

        int sx = random.Next(0, width), sy = random.Next(0, height);
        maze[sy * 2 + 1, sx * 2 + 1] = false;

        var walls = new List<(int x, int y, int dx, int dy)>();
        for (int i = 0; i < 4; i++)
        {
            int dx = directions[i, 0], dy = directions[i, 1];
            if (in_bounds(sx + dx, sy + dy)) walls.Add((sx, sy, dx, dy));
        }

        while (walls.Count > 0)
        {
            int idx = random.Next(0, walls.Count);       // pick a RANDOM wall
            var (x, y, dx, dy) = walls[idx];
            walls.RemoveAt(idx);
            int nx = x + dx, ny = y + dy;
            if (maze[ny * 2 + 1, nx * 2 + 1])             // cell behind it not visited yet
            {
                maze[y * 2 + 1 + dy, x * 2 + 1 + dx] = false;   // break the wall
                maze[ny * 2 + 1, nx * 2 + 1] = false;           // open the cell
                for (int i = 0; i < 4; i++)
                {
                    int ddx = directions[i, 0], ddy = directions[i, 1];
                    int nnx = nx + ddx, nny = ny + ddy;
                    if (in_bounds(nnx, nny) && maze[nny * 2 + 1, nnx * 2 + 1])
                        walls.Add((nx, ny, ddx, ddy));
                }
            }
        }
        return maze;
    }

    // SOURCE: BFS.ipynb -> merge_mazes
    // A cell stays a wall only if it is a wall in BOTH mazes (logical AND).
    public static bool[,] merge_mazes(bool[,] m1, bool[,] m2)
    {
        int h = m1.GetLength(0), w = m1.GetLength(1);
        bool[,] result = new bool[h, w];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                result[y, x] = m1[y, x] && m2[y, x];
        return result;
    }
}