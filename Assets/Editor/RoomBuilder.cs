// System.IO creates folders; UnityEditor and NavMeshPlus provide the editor and
// path finding tools. This script is in the Editor folder, so it is not part of the game.
using System.IO;
using NavMeshPlus.Components;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

// ============================================================================
// RoomBuilder (editor only)
// Menu: Tools > Build Rooms
// Creates three room prefabs in Assets/Prefabs/Rooms from the drawings below.
//
// Every character of a drawing is 2 x 2 tiles:
//   #  wall          T  torch          E  enemy
//   B  bowman        ^  spike trap     space = empty floor
// The wall picture is about 3 tiles long, so walls are placed every 3 tiles
// (like in Level1) and each wall in a drawing becomes whole bricks.
// The outer wall and its four doorways are added automatically (the first and
// last row / column of a drawing are ignored).
//
// To change a room: edit its drawing and run the menu again.
// ============================================================================
public static class RoomBuilder
{
    // Each list of texts is a map of one room, one text per row.
    static readonly string[] EnemyRoom =
    {
        "####################",
        "#T                T#",
        "#                  #",
        "#    ##      ##    #",
        "#    ##  E   ##    #",
        "#     E            #",
        "#                  #",
        "#    ##   E  ##    #",
        "#    ##      ##    #",
        "#                  #",
        "#T                T#",
        "####################",
    };

    static readonly string[] SpikeRoom =
    {
        "####################",
        "#T                T#",
        "#       ^  ^       #",
        "#       ^  ^       #",
        "#       ^  ^       #",
        "#       ^  ^       #",
        "#       ^  ^       #",
        "#       ^  ^       #",
        "#       ^  ^       #",
        "#       ^  ^       #",
        "#T                T#",
        "####################",
    };

    static readonly string[] BowmanRoom =
    {
        "####################",
        "#T                T#",
        "#  B            B  #",
        "#                  #",
        "#    ####  ####    #",
        "#                  #",
        "#                  #",
        "#    ####  ####    #",
        "#                  #",
        "#        B         #",
        "#T                T#",
        "####################",
    };

    // Sizes and depths (z) used when building. "const" values never change.
    const int Width = 42;          // room size in tiles (multiples of Brick)
    const int Height = 24;
    const int Brick = 3;           // one wall picture covers this many tiles
    const int DoorTiles = 6;       // width of each doorway in tiles

    // Same values as Level1.
    static readonly Vector3 CellSize = new Vector3(0.82f, 0.8f, 0f);
    const float FloorScale = 4.5886f;
    const float FloorZ = -0.87f;
    const float TorchZ = -1.92f;
    const float WallZ = -2.23f;
    const float SpikeZ = -1.5f;
    const int WallLayer = 3;       // the layer the enemies' sight check uses

    const string Folder = "Assets/Prefabs/Rooms";

    // The assets that rooms are built from, loaded once.
    static Tile wallTile;
    static Sprite floorSprite;
    static Material litMaterial;
    static GameObject torch, enemy, bowman, spike;

    // [MenuItem] adds this method to Unity's top menu bar.
    [MenuItem("Tools/Build Rooms")]
    static void BuildRooms()
    {
        // Stop if an asset is missing.
        if (!LoadAssets()) return;

        // Ask before overwriting rooms that already exist.
        if (AssetDatabase.IsValidFolder(Folder) &&
            !EditorUtility.DisplayDialog("Build Rooms",
                "Rebuild the room prefabs? Changes you made to them by hand will be lost.",
                "Rebuild", "Cancel"))
            return;

        // Make sure the folder exists and let Unity notice it.
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();

        Build("Room_Enemies", EnemyRoom);
        Build("Room_Spikes", SpikeRoom);
        Build("Room_Bowmen", BowmanRoom);

        AssetDatabase.SaveAssets();
        Debug.Log("RoomBuilder: 3 rooms saved in " + Folder);
    }

    // Loads everything the rooms need; returns false if something was not found.
    static bool LoadAssets()
    {
        // The long codes are GUIDs: the unique ID of each asset (written in its .meta file).
        wallTile = Load<Tile>("761d489b7dbe93a41ab8b4b6a998989d");
        litMaterial = Load<Material>("a97c105638bdf8b4a8650670310a4cd3");

        // The same floor picture Level1 uses (one slice of a sprite sheet).
        floorSprite = null;
        string sheet = AssetDatabase.GUIDToAssetPath("14470edb4dc01fc45aed2dc3d8e97953");
        // A sprite sheet holds many sprites; pick the one with the right ID.
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(sheet))
        {
            if (o is Sprite s &&
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(s, out string _, out long id) &&
                id == 2818063909598327431L)
                floorSprite = s;
        }

        torch = Prefab("torch_normal (animated)_0 (12)");
        enemy = Prefab("Enemy");
        bowman = Prefab("Enemy_Bowmen");
        spike = Prefab("SpikeTrap");

        bool ok = wallTile && litMaterial && floorSprite && torch && enemy && bowman && spike;
        if (!ok)
            Debug.LogError("RoomBuilder: something is missing. wallTile=" + wallTile +
                           ", material=" + litMaterial + ", floor=" + floorSprite +
                           ", torch=" + torch + ", enemy=" + enemy +
                           ", bowman=" + bowman + ", spike=" + spike);
        return ok;
    }

    // <T> means this works for any asset type.
    static T Load<T>(string guid) where T : Object
    {
        return AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
    }

    // Loads a prefab from Assets/Prefabs by its name.
    static GameObject Prefab(string name)
    {
        return AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/" + name + ".prefab");
    }

    // Builds one room in the scene, saves it as a prefab and removes it again.
    static void Build(string roomName, string[] drawing)
    {
        GameObject root = new GameObject(roomName);
        root.AddComponent<Grid>().cellSize = CellSize;

        AddFloor(root.transform);
        Tilemap walls = AddWallTilemap(root.transform);
        AddOuterWall(walls);
        AddInnerWalls(walls, drawing);

        // Go through every character of the drawing, except the border rows and columns.
        for (int row = 1; row < drawing.Length - 1; row++)
        {
            for (int col = 1; col < drawing[row].Length - 1; col++)
            {
                // Bottom-left tile of this character's 2 x 2 block (room centre = 0,0).
                int x = col * 2 - drawing[row].Length;
                int y = (drawing.Length - 1 - row) * 2 - Height / 2;
                Vector2 centre = new Vector2((x + 1) * CellSize.x, (y + 1) * CellSize.y);

                // "switch" picks what to place depending on the character.
                switch (drawing[row][col])
                {
                    case 'T': Place(torch, root.transform, centre, TorchZ); break;
                    case 'E': Place(enemy, root.transform, centre, enemy.transform.position.z); break;
                    case 'B': Place(bowman, root.transform, centre, bowman.transform.position.z); break;
                    case '^': Place(spike, root.transform, centre, SpikeZ); break;
                }
            }
        }

        AddRoomLight(root.transform);

        // Save as a prefab file; DestroyImmediate removes the temporary object (editor code).
        PrefabUtility.SaveAsPrefabAsset(root, Folder + "/" + roomName + ".prefab");
        Object.DestroyImmediate(root);
    }

    // One tiled floor picture covering the whole room.
    static void AddFloor(Transform parent)
    {
        GameObject go = new GameObject("Floor");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0f, FloorZ);
        go.transform.localScale = new Vector3(FloorScale, FloorScale, 1f);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = floorSprite;
        sr.sharedMaterial = litMaterial;
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.size = new Vector2(Width * CellSize.x, Height * CellSize.y) / FloorScale;
    }

    // A Tilemap for the walls with collision, "not walkable" and shadows.
    static Tilemap AddWallTilemap(Transform parent)
    {
        GameObject go = new GameObject("Walls");
        go.layer = WallLayer;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0f, WallZ);

        Tilemap map = go.AddComponent<Tilemap>();
        go.AddComponent<TilemapRenderer>().sharedMaterial = litMaterial;
        go.AddComponent<TilemapCollider2D>();

        // "Not Walkable" for the NavMesh, like MapWalls in Level1.
        NavMeshModifier modifier = go.AddComponent<NavMeshModifier>();
        modifier.overrideArea = true;
        modifier.area = 1;

        // Walls block the light.
        go.AddComponent<ShadowCaster2D>();
        return map;
    }

    // Walls around the edge, leaving a doorway in the middle of each side.
    static void AddOuterWall(Tilemap walls)
    {
        int left = -Width / 2, right = Width / 2 - Brick;
        int bottom = -Height / 2, top = Height / 2 - Brick;

        // x / y = first tile of a brick; the picture is placed on its middle tile.
        for (int x = left; x <= right; x += Brick)
        {
            // Doorway in the middle of the top and bottom wall.
            if (x >= -DoorTiles / 2 && x < DoorTiles / 2) continue;
            // Angles turn the wall picture to face the right way.
            SetWall(walls, x + 1, top + 1, 0f);
            SetWall(walls, x + 1, bottom + 1, 180f);
        }

        for (int y = bottom + Brick; y < top; y += Brick)
        {
            // Doorway in the middle of the left and right wall.
            if (y >= -DoorTiles / 2 && y < DoorTiles / 2) continue;
            SetWall(walls, left + 1, y + 1, -90f);
            SetWall(walls, right + 1, y + 1, 90f);
        }
    }

    // Turns every run of '#' inside a drawing into whole bricks. Two identical
    // rows on top of each other make one row of bricks between them.
    static void AddInnerWalls(Tilemap walls, string[] drawing)
    {
        for (int row = 1; row < drawing.Length - 1; row++)
        {
            string line = drawing[row];
            for (int col = 1; col < line.Length - 1; col++)
            {
                if (line[col] != '#') continue;

                // Find where this run of '#' ends.
                int start = col;
                while (col + 1 < line.Length - 1 && line[col + 1] == '#') col++;
                int length = col - start + 1;

                bool sameAbove = row > 1 && SameRun(drawing[row - 1], start, length);
                if (sameAbove) continue;        // already built with the row above
                bool sameBelow = row < drawing.Length - 2 && SameRun(drawing[row + 1], start, length);

                int x = start * 2 - line.Length;
                int bricks = Mathf.Max(1, Mathf.RoundToInt(length * 2f / Brick));
                // Mirrored on the right half, so the room stays symmetrical.
                if (x >= 0) x += length * 2 - bricks * Brick;

                int y = (drawing.Length - 1 - row) * 2 - Height / 2;
                if (sameBelow) y -= 2;          // lower of the two rows
                int middle = sameBelow
                    ? (y >= 0 ? y + 1 : y + 2)
                    : (y >= 0 ? y : y + 1);

                for (int i = 0; i < bricks; i++)
                    SetWall(walls, x + i * Brick + 1, middle, 0f);
            }
        }
    }

    // Is there a wall of exactly this position and length in "line"?
    static bool SameRun(string line, int start, int length)
    {
        for (int i = start; i < start + length; i++)
            if (line[i] != '#') return false;
        return line[start - 1] != '#' && line[start + length] != '#';
    }

    // Puts one wall tile in a grid cell and rotates it.
    static void SetWall(Tilemap walls, int x, int y, float angle)
    {
        Vector3Int cell = new Vector3Int(x, y, 0);
        walls.SetTile(cell, wallTile);
        walls.SetTransformMatrix(cell, Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, angle)));
    }

    // InstantiatePrefab keeps the link to the prefab, so later changes to it apply.
    static void Place(GameObject prefab, Transform parent, Vector2 position, float z)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.localPosition = new Vector3(position.x, position.y, z);
    }

    // The big warm light in the middle of a room (values copied from Level1).
    // Adds the room's light.
    static void AddRoomLight(Transform parent)
    {
        GameObject go = new GameObject("RoomLight");
        go.transform.SetParent(parent, false);

        Light2D light = go.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.color = new Color(0.925f, 0.318f, 0.078f, 1f);
        light.intensity = 2.8f;
        light.pointLightInnerRadius = 0f;
        light.pointLightOuterRadius = 14.9f;
        light.shadowsEnabled = true;
        light.shadowIntensity = 0.75f;
    }
}
