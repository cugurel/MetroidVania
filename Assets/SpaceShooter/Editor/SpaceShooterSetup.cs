using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Menüden tek tıkla oyun sahnesini kurar:  Uzay Atıcı > Sahneyi Kur
// Sprite ayarlarını yapar, Bullet ve Enemy prefablarını oluşturur,
// Assets/Scenes/Game.unity sahnesini hazırlar ve Build listesine ekler.
public static class SpaceShooterSetup
{
    const string Root = "Assets/SpaceShooter";
    const string SpriteDir = Root + "/Sprites";
    const string PrefabDir = Root + "/Prefabs";
    const string TemplateScene = "Assets/Scenes/SampleScene.unity";
    const string ScenePath = "Assets/Scenes/Game.unity";

    [MenuItem("Uzay Atıcı/Sahneyi Kur")]
    public static void Setup()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
            !EditorUtility.DisplayDialog("Uzay Atıcı",
                "Assets/Scenes/Game.unity zaten var. Silinip baştan kurulsun mu?", "Evet", "İptal"))
            return;

        // 1) Sprite ayarları
        Sprite playerSprite = ImportSprite("Player.png");
        Sprite enemySprite = ImportSprite("Enemy.png");
        Sprite bulletSprite = ImportSprite("Bullet.png");
        if (playerSprite == null || enemySprite == null || bulletSprite == null)
        {
            Debug.LogError("Uzay Atıcı: Sprite dosyaları bulunamadı (" + SpriteDir + ").");
            return;
        }

        // 2) Sahne: hazır 2D şablon sahnesini kopyala (kamera + 2D ışık içinde var)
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

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.03f, 0.08f, 1f);
        }

        // 3) Prefablar
        if (!AssetDatabase.IsValidFolder(PrefabDir)) AssetDatabase.CreateFolder(Root, "Prefabs");
        GameObject bulletPrefab = CreateBulletPrefab(bulletSprite);
        GameObject enemyPrefab = CreateEnemyPrefab(enemySprite);

        // 4) Oyuncu
        var player = new GameObject("Player");
        player.transform.position = new Vector3(0f, -3.5f, 0f);
        var psr = player.AddComponent<SpriteRenderer>();
        psr.sprite = playerSprite;
        psr.sortingOrder = 2;
        var prb = player.AddComponent<Rigidbody2D>();
        prb.bodyType = RigidbodyType2D.Kinematic;
        var pcol = player.AddComponent<CircleCollider2D>();
        pcol.isTrigger = true;
        pcol.radius = 0.35f;

        var firePoint = new GameObject("FirePoint");
        firePoint.transform.SetParent(player.transform, false);
        firePoint.transform.localPosition = new Vector3(0f, 0.6f, 0f);

        var pc = player.AddComponent<PlayerController>();
        pc.bulletPrefab = bulletPrefab;
        pc.firePoint = firePoint.transform;

        // 5) Düşman üretici
        var spawner = new GameObject("EnemySpawner");
        spawner.AddComponent<EnemySpawner>().enemyPrefab = enemyPrefab;

        // 6) Arayüz
        var canvasGO = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGO.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        Text scoreText = CreateText(canvasGO.transform, "ScoreText", "Skor: 0",
            new Vector2(0f, 1f), new Vector2(30f, -20f), TextAnchor.UpperLeft, 48);
        Text healthText = CreateText(canvasGO.transform, "HealthText", "Can: 3",
            new Vector2(1f, 1f), new Vector2(-30f, -20f), TextAnchor.UpperRight, 48);
        Text gameOverText = CreateText(canvasGO.transform, "GameOverText", "OYUN BİTTİ",
            new Vector2(0.5f, 0.5f), Vector2.zero, TextAnchor.MiddleCenter, 72);
        gameOverText.rectTransform.sizeDelta = new Vector2(1200f, 500f);
        gameOverText.gameObject.SetActive(false);

        // 7) Oyun yöneticisi
        var gm = new GameObject("GameManager").AddComponent<GameManager>();
        gm.scoreText = scoreText;
        gm.healthText = healthText;
        gm.gameOverText = gameOverText;

        // 8) Kaydet ve Build listesine ilk sahne olarak ekle
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);

        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        scenes.RemoveAll(s => s.path == ScenePath);
        scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();

        AssetDatabase.SaveAssets();
        Selection.activeGameObject = player;
        Debug.Log("Uzay Atıcı: Sahne hazır! Play'e bas. Hareket: WASD / oklar, Ateş: Boşluk, Yeniden başlat: R");
    }

    static Sprite ImportSprite(string fileName)
    {
        string path = SpriteDir + "/" + fileName;
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 32f;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static GameObject CreateBulletPrefab(Sprite sprite)
    {
        var go = new GameObject("Bullet");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = 1;
        var rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        var col = go.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(0.2f, 0.45f);
        go.AddComponent<Bullet>();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabDir + "/Bullet.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    static GameObject CreateEnemyPrefab(Sprite sprite)
    {
        var go = new GameObject("Enemy");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = 1;
        var rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        var col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.42f;
        go.AddComponent<Enemy>();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabDir + "/Enemy.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    static Text CreateText(Transform parent, string name, string content,
        Vector2 anchor, Vector2 anchoredPos, TextAnchor alignment, int fontSize)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = new Vector2(600f, 100f);

        var text = go.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = content;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }
}
