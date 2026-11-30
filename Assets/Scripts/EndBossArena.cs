using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// ============================================================================
// EndBossArena
// Builds the extra parts of the ENDLEVEL arena from code:
//   - a NavMesh, so the summoned enemies can walk
// ============================================================================
public static class EndBossArena
{
    // Size of one grid square used to find walls. Smaller = more exact but slower.
    const float Cell = 0.5f;           // NavMesh wall detail

    // Something solid that does not move (a wall, a door)
    // Solid = not a trigger, and either without physics body or with a static one.
    static bool IsSolid(Collider2D c) =>
        !c.isTrigger && (c.attachedRigidbody == null ||
                         c.attachedRigidbody.bodyType == RigidbodyType2D.Static);

    // Is there anything solid inside a small box at this position?
    static bool IsBlocked(Vector2 position, float size)
    {
        foreach (Collider2D c in Physics2D.OverlapBoxAll(position, Vector2.one * size, 0f))
            if (IsSolid(c)) return true;

        return false;
    }

    // A flat floor over the whole map with the walls cut out. z = depth of the enemies.
    public static NavMeshDataInstance BuildNavMesh(float z)
    {
        // Bounds is a box. Grow it until it contains every solid thing = the map size.
        Bounds map = new Bounds();
        bool found = false;

        foreach (Collider2D c in Object.FindObjectsByType<Collider2D>())
        {
            if (!IsSolid(c)) continue;
            if (found) map.Encapsulate(c.bounds);
            else map = c.bounds;
            found = true;
        }

        // No walls at all: nothing to build.
        if (!found) return default;

        // The NavMesh is built "lying down", so turn it into the 2D plane.
        Quaternion flat = Quaternion.Euler(-90f, 0f, 0f);
        // The list of shapes the NavMesh (the walkable area map used for path finding)
        // is built from. The first shape is one big walkable floor.
        List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>
        {
            new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box,
                transform = Matrix4x4.TRS(new Vector3(map.center.x, map.center.y, z), flat, Vector3.one),
                size = new Vector3(map.size.x, 0.1f, map.size.y),
                area = 0
            }
        };

        // Cut out the walls, one strip of blocked cells at a time.
        // Go over the map row by row, y from bottom to top.
        for (float y = map.min.y + Cell / 2f; y < map.max.y; y += Cell)
        {
            float start = 0f;
            int length = 0;

            // In each row go from left to right and count blocked squares next to each other.
            for (float x = map.min.x + Cell / 2f; x < map.max.x + Cell; x += Cell)
            {
                if (x < map.max.x && IsBlocked(new Vector2(x, y), Cell * 0.9f))
                {
                    if (length == 0) start = x;
                    length++;
                }
                // A run of blocked squares just ended: add one "not walkable" box covering it.
                // One long box is much cheaper than many small ones.
                else if (length > 0)
                {
                    Vector3 middle = new Vector3(start + (length - 1) * Cell / 2f, y, z);

                    sources.Add(new NavMeshBuildSource
                    {
                        shape = NavMeshBuildSourceShape.ModifierBox,
                        transform = Matrix4x4.TRS(middle, flat, Vector3.one),
                        size = new Vector3(length * Cell, 2f, Cell),
                        area = 1   // not walkable
                    });
                    length = 0;
                }
            }
        }

        // The area to build, expressed in the rotated coordinates.
        Bounds local = new Bounds(
            Quaternion.Inverse(flat) * new Vector3(map.center.x, map.center.y, z),
            new Vector3(map.size.x, 10f, map.size.y));

        // Build the NavMesh and switch it on. "default" is returned if it failed.
        NavMeshData data = NavMeshBuilder.BuildNavMeshData(
            NavMesh.GetSettingsByIndex(0), sources, local, Vector3.zero, flat);

        return data != null ? NavMesh.AddNavMeshData(data, Vector3.zero, flat) : default;
    }
}
