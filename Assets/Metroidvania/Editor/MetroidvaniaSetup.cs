using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// Menü:  Metroidvania > 1 - Test Seviyesini Kur
// Sprite ve tile ayarlarını yapar, Assets/Scenes/Metroidvania.unity sahnesini kurar:
// Tilemap'le çizilmiş test odası, karakter ve takip eden kamera.
public static class MetroidvaniaSetup
{
    const string Root = "Assets/Metroidvania";
    const string SpriteDir = Root + "/Sprites";
    const string TileDir = Root + "/Tiles";
    const string TemplateScene = "Assets/Scenes/SampleScene.unity";
    const string ScenePath = "Assets/Scenes/Metroidvania.unity";

    // Test odası.  # = zemin,  . = boşluk,  P = başlangıç noktası
    // (Değiştirip menüden tekrar kurarak kendi odanı çizebilirsin.)
    static readonly string[] Level =
    {
        "################################################",
        "#..............................................#",
        "#.....................................######...#",
        "#..............................................#",
        "#..............................................#",
        "#...........................######.............#",
        "#..............................................#",
        "#..............................................#",
        "#..................######......................#",
        "#..............................................#",
        "#..............................................#",
        "#..........#####...................#...........#",
        "#..................................#...........#",
        "#.P................................#...........#",
        "########################....####################",
        "########################....####################",
    };

    [MenuItem("Metroidvania/1 - Test Seviyesini Kur")]
    public static void Setup()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
            !EditorUtility.DisplayDialog("Metroidvania",
                "Assets/Scenes/Metroidvania.unity zaten var. Silinip baştan kurulsun mu?", "Evet", "İptal"))
            return;

        // 1) Sprite'lar
        Sprite playerSprite = ImportSprite("Player.png");
        Sprite groundSprite = ImportSprite("Ground.png");
        Sprite groundTopSprite = ImportSprite("GroundTop.png");
        if (playerSprite == null || groundSprite == null || groundTopSprite == null)
        {
            Debug.LogError("Metroidvania: Sprite dosyaları bulunamadı (" + SpriteDir + ").");
            return;
        }

        // 2) Tile'lar ve sürtünmesiz fizik malzemesi (duvara yapışmayı önler)
        if (!AssetDatabase.IsValidFolder(TileDir)) AssetDatabase.CreateFolder(Root, "Tiles");
        Tile groundTile = CreateTile(groundSprite, "Ground");
        Tile groundTopTile = CreateTile(groundTopSprite, "GroundTop");
        PhysicsMaterial2D noFriction = CreateNoFrictionMaterial();

        // 3) Sahne: 2D şablon sahnesini kopyala (kamera + 2D ışık hazır gelir)
        AssetDatabase.DeleteAsset(ScenePath);
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TemplateScene) != null &&
            AssetDatabase.CopyAsset(TemplateScene, ScenePath))
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        else
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), ScenePath);
        }

        // 4) Grid + Tilemap ile odayı çiz
        int height = Level.Length;
        int width = Level[0].Length;
        Vector3 playerStart = new Vector3(2.5f, 2f, 0f);

        var gridGO = new GameObject("Grid");
        gridGO.AddComponent<Grid>();

        var groundGO = new GameObject("Ground");
        groundGO.transform.SetParent(gridGO.transform, false);
        groundGO.AddComponent<Tilemap>();
        groundGO.AddComponent<TilemapRenderer>();
        var tilemapCollider = groundGO.AddComponent<TilemapCollider2D>();
        tilemapCollider.sharedMaterial = noFriction;

        // Zemin karoları oyun başlarken bu haritadan çizilir
        var builder = groundGO.AddComponent<LevelBuilder>();
        builder.groundTile = groundTile;
        builder.groundTopTile = groundTopTile;
        builder.rows = (string[])Level.Clone();

        for (int row = 0; row < height; row++)
        {
            int y = height - 1 - row; // üstteki satır en yüksek y
            for (int x = 0; x < width; x++)
            {
                if (Level[row][x] == 'P')
                    playerStart = new Vector3(x + 0.5f, y + 0.8f, 0f);
            }
        }

        // 5) Karakter
        var player = new GameObject("Player");
        player.transform.position = playerStart;
        var sr = player.AddComponent<SpriteRenderer>();
        sr.sprite = playerSprite;
        sr.sortingOrder = 5;

        var rb = player.AddComponent<Rigidbody2D>();
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.sharedMaterial = noFriction;

        var capsule = player.AddComponent<CapsuleCollider2D>();
        capsule.direction = CapsuleDirection2D.Vertical;
        capsule.size = new Vector2(0.75f, 1.45f);
        capsule.sharedMaterial = noFriction;

        player.AddComponent<PlayerMovement>();

        // 6) Kamera
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.14f, 0.22f, 1f);
            cam.transform.position = new Vector3(playerStart.x, playerStart.y, -10f);

            var follow = cam.gameObject.AddComponent<CameraFollow>();
            follow.target = player.transform;
            follow.minBounds = Vector2.zero;
            follow.maxBounds = new Vector2(width, height);
        }

        // 7) Kaydet ve Build listesinin başına ekle
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);

        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        scenes.RemoveAll(s => s.path == ScenePath);
        scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();

        AssetDatabase.SaveAssets();
        Selection.activeGameObject = player;
        Debug.Log("Metroidvania: Test seviyesi hazır! Play'e bas. Hareket: A/D veya oklar, Zıplama: Boşluk (gamepad de çalışır).");
    }

    static Sprite ImportSprite(string fileName)
    {
        string path = SpriteDir + "/" + fileName;
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 16f; // 16 piksel = 1 birim = 1 tile
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Tile CreateTile(Sprite sprite, string name)
    {
        string path = TileDir + "/" + name + ".asset";
        Tile tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
        if (tile == null)
        {
            tile = ScriptableObject.CreateInstance<Tile>();
            AssetDatabase.CreateAsset(tile, path);
        }
        tile.sprite = sprite;
        tile.colliderType = Tile.ColliderType.Grid;
        EditorUtility.SetDirty(tile);
        return tile;
    }

    static PhysicsMaterial2D CreateNoFrictionMaterial()
    {
        string path = Root + "/NoFriction.physicsMaterial2D";
        var mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(path);
        if (mat == null)
        {
            mat = new PhysicsMaterial2D("NoFriction");
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.friction = 0f;
        mat.bounciness = 0f;
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
