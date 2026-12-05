using UnityEngine;

// One layer of the trained network, as saved by train_aim.py.
[System.Serializable]
public class AimLayer
{
    public int rows, cols;      // rows = inputs, cols = neurons
    public float[] W;           // weights, row by row: W[i * cols + j] = input i -> neuron j
    public float[] b;           // one bias per neuron
}

// The whole file aim_mlp.json.
[System.Serializable]
public class AimModelData
{
    public float[] input_scale;
    public AimLayer[] layers;
}

// Aiming with a neural network (function approximation).
// SOURCE: function_approximation_PY.ipynb - MLPRegressor (relu, adam) trained in Python (train_aim.py),
// here we only do the forward pass with the saved weights (same as model.predict).
public static class AimModel
{
    static AimModelData data;
    static bool tried;

    // Loads Assets/Resources/aim_mlp.json once. Returns false if the file is missing.
    public static bool Load()
    {
        if (tried) return data != null;
        tried = true;
        TextAsset file = Resources.Load<TextAsset>("aim_mlp");
        if (file == null) { Debug.LogWarning("aim_mlp.json not found in Assets/Resources - using brute force aim"); return false; }
        data = JsonUtility.FromJson<AimModelData>(file.text);
        Debug.Log("Aim MLP loaded: " + data.layers.Length + " layers");
        return true;
    }

    static float relu(float v) => v > 0 ? v : 0;

    // Forward pass = model.predict for one sample.
    // Hidden layers: a = relu(x * W + b). Output layer: identity (no relu), like MLPRegressor.
    public static float[] predict(float[] x)
    {
        float[] a = new float[x.Length];
        for (int i = 0; i < x.Length; i++) a[i] = x[i] / data.input_scale[i];   // same scaling as in Python

        for (int l = 0; l < data.layers.Length; l++)
        {
            AimLayer L = data.layers[l];
            float[] next = new float[L.cols];
            for (int j = 0; j < L.cols; j++)
            {
                float sum = L.b[j];
                for (int i = 0; i < L.rows; i++) sum += a[i] * L.W[i * L.cols + j];
                bool isOutput = l == data.layers.Length - 1;
                next[j] = isOutput ? sum : relu(sum);
            }
            a = next;
        }
        return a;
    }

    // Rotates a vector by deg degrees (the same rotate as in train_aim.py).
    static Vector2 rotate(Vector2 v, float deg)
    {
        float r = deg * Mathf.Deg2Rad;
        return new Vector2(v.x * Mathf.Cos(r) - v.y * Mathf.Sin(r), v.x * Mathf.Sin(r) + v.y * Mathf.Cos(r));
    }

    // For one elevation angle: ask the network for power and heading.
    public static void predict_aim(Vector2Int from, Vector2Int to, Vector2 wind, float angle,
                                   out float heading, out float power)
    {
        float dx = to.x - from.x, dy = to.y - from.y;
        float target_dir = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
        float dist = Mathf.Sqrt(dx * dx + dy * dy);
        Vector2 w = rotate(wind, -target_dir);                 // wind relative to the target direction
        float[] y = predict(new float[] { dist, w.x, w.y, angle });
        power = Mathf.Clamp(y[0], Config.POWER_MIN, Config.POWER_MAX);
        heading = target_dir + y[1];
    }

    // Tries 13 angles (15, 20, ... 75). For each one the network gives power and heading,
    // then ONE real simulation on the map checks walls. Keeps the shot that lands closest to the enemy.
    // miss = 0 direct hit, 1 = next to the enemy (splash), bigger = cannot hit.
    public static AIAction best_aim(Arena arena, Tank me, Tank enemy, Vector2 wind, Tank[] tanks, out int miss)
    {
        return best_aim_cells(arena, me.cell, enemy.cell, wind, tanks, me, out miss);
    }

    // The same search, but with cells instead of tanks. Minimax uses it for imagined positions
    // (tanks = null: only walls are checked, the target cell counts as a direct hit).
    public static AIAction best_aim_cells(Arena arena, Vector2Int from, Vector2Int to, Vector2 wind,
                                          Tank[] tanks, Tank shooter, out int miss)
    {
        var best = new AIAction { type = "fire", angle = 45, power = 5 };
        miss = int.MaxValue;
        for (float a = Config.ANGLE_MIN; a <= Config.ANGLE_MAX; a += 5f)
        {
            predict_aim(from, to, wind, a, out float heading, out float power);
            ShotResult r = Ballistics.simulate(arena, from, heading, a, power, wind, tanks, shooter, false);
            int m = (r.hitTank != null && r.hitTank.cell == to) ? 0
                  : r.hasCell ? Mathf.Max(Mathf.Abs(r.cell.x - to.x), Mathf.Abs(r.cell.y - to.y))
                  : int.MaxValue;
            if (m < miss) { miss = m; best.heading = heading; best.angle = a; best.power = power; }
            if (miss == 0) break;                              // direct hit found, stop searching
        }
        return best;
    }
}