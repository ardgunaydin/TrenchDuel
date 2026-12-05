using UnityEngine;

// One tank: its cell, health, repairs and current aim.
public class Tank : MonoBehaviour
{
    public string tankName;
    public bool isAI;
    public Vector2Int cell;
    public int hp = Config.MAX_HP;
    public int repairs = Config.MAX_REPAIRS;
    public float heading = 0f;      // degrees, in grid coordinates (0 = right, 90 = down)
    public float angle = 45f;       // elevation angle of the shot
    public float power = 5f;

    Transform barrel;

    public bool Alive => hp > 0;

    // Creates the barrel (a thin dark rectangle) as a child of the tank.
    public void Init(Sprite square)
    {
        var b = new GameObject("Barrel");
        b.transform.parent = transform;
        var sr = b.AddComponent<SpriteRenderer>();
        sr.sprite = square;
        sr.color = new Color(0.1f, 0.1f, 0.1f);
        sr.sortingOrder = 3;
        barrel = b.transform;
        UpdateBarrel();
    }

    // Points the barrel in the heading direction.
    public void UpdateBarrel()
    {
        if (barrel == null) return;
        float rad = heading * Mathf.Deg2Rad;
        // grid y grows downwards, world y grows upwards -> flip the y part
        Vector3 dir = new Vector3(Mathf.Cos(rad), -Mathf.Sin(rad), 0);
        barrel.localPosition = dir * 0.45f;
        barrel.localRotation = Quaternion.Euler(0, 0, -heading);
        barrel.localScale = new Vector3(0.6f, 0.15f, 1f);
    }

    // Put the tank on a grid cell and move its picture there.
    public void Place(Arena arena, Vector2Int c)
    {
        cell = c;
        transform.position = arena.CellToWorld(c.x, c.y) + new Vector3(0, 0, -0.1f);
    }
}