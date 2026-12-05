// All game constants in one place.
public static class Config
{
    // Arena
    public const int MAZE_W = 10, MAZE_H = 7;          // maze size in cells
    public const int GRID_W = MAZE_W * 2 + 1;          // 21 (walls between cells)
    public const int GRID_H = MAZE_H * 2 + 1;          // 15
    public const float OPEN_RATIO = 0.05f;             // extra walls opened
    public const float CONCRETE_RATIO = 0.25f;         // walls that become unbreakable
    public const int EMPTY = 0, WALL = 1, CONCRETE = 2;
    public const int WALL_HP = 2;                      // brick wall breaks after 2 hits
    public const float WALL_HEIGHT = 1.0f;             // a shell lower than this hits the wall

    // Tanks and rules
    public const int MAX_HP = 100;
    public const int MAX_REPAIRS = 2;
    public const int REPAIR_HP = 15;
    public const int MOVE_RANGE = 4;                   // a tank moves at most 4 cells per turn
    public const int DIRECT_DMG = 35, SPLASH_DMG = 15;
    public const int ROUNDS_TO_WIN = 3;

    // Ballistics
    public const float ANGLE_MIN = 15f, ANGLE_MAX = 75f;   // elevation, degrees
    public const float POWER_MIN = 1f, POWER_MAX = 10f;
    public const float POWER_SCALE = 0.7f;             // power -> speed (cells/s). Max range ~14 cells
    public const float GRAVITY = 9.8f * 0.35f;         // cells/s^2, scaled for game feel
    public const float WIND_MAX = 1.2f;                // cells/s^2
    public const float SIM_DT = 0.01f;                 // simulation time step (s)
    public const float SHOT_ANIM_SPEED = 1.5f;         // 1 = real flight time, 2 = twice as fast
}