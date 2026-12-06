using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

// Menü:  Metroidvania > 2 - Hollow Knight Tarzı Taslak
// Assets/Scenes/HKDraft.unity sahnesini kurar: seviye, karakter, düşmanlar,
// dikenler, banklar, yetenekler ve arayüz.
public static class HKDraftSetup
{
    const string Root = "Assets/Metroidvania";
    const string SpriteDir = Root + "/Sprites";
    const string TileDir = Root + "/Tiles";
    const string TemplateScene = "Assets/Scenes/SampleScene.unity";
    const string ScenePath = "Assets/Scenes/HKDraft.unity";

    // Seviye haritası (üst satır = en yüksek). Değiştirip menüden tekrar kurabilirsin.
    //  #  zemin            .  boşluk           P  başlangıç
    //  B  bank             ^  diken            C  yürüyen düşman
    //  F  uçan düşman      D  dash             W  duvar zıplama
    //  J  çift zıplama     H  zıplayan düşman  S  ateş eden düşman
    //  1, 2 ...  mesaj alanı (metinleri aşağıdaki Messages listesinde)
    static readonly string[] Level =
    {
            "####################################################################################################",
            "#...................###########....................................................................#",
            "#...................###########....................................................................#",
            "#...................###########....................................................................#",
            "#...................###########....................................................................#",
            "#...................###########...........F........................................................#",
            "#...................###########....................................................................#",
            "#.............................................................C....................................#",
            "#...........................................................#####..................................#",
            "#.......................................#####......................................................#",
            "#......................................................S...........................................#",
            "#......................................................##..........................................#",
            "#......................................................##..........................................#",
            "#...B..2..H...^^^^.......S.........C............H......##.....^^^^^^........H............B.........#",
            "###################################################################################...##############",
            "#####################################################################..............................#",
            "#####################################################################..............................#",
            "#..............................##...............................#..................................#",
            "#..............................##...............................#............................F.....#",
            "#..............................##...............................#..................................#",
            "#..............................##...............................#..........J...1...................#",
            "#..............................##...............................#....###############################",
            "#..............................##...............................#....###############################",
            "#..............................##...............................#....###############################",
            "#..............................##...............................#....###############################",
            "#..............................##...............................#....###############################",
            "#..............................##...............................#....###############################",
            "#...........................D..##...........................F...#....###############################",
            "#.........................#######...............................#....###############################",
            "#..............................##...............................#....###############################",
            "#..............................##..................F....W.......#....###############################",
            "#.................#####........##.....................####......#....###############################",
            "#...............................................................#....###############################",
            "#....................................................................###############################",
            "#.........#####..................................####................###############################",
            "#....................................................................###############################",
            "#..P..B........C........C.....................B..........C...........###############################",
            "###################################.........########################################################",
            "###################################^^^^^^^^^########################################################",
            "####################################################################################################",
    };

    // Haritadaki 1, 2, 3... rakamlarının göstereceği mesajlar
    static readonly string[] Messages =
    {
        "Tavanda bir açıklık var... Normal zıplama yetmez. Havadayken bir kez daha zıpla!",
        "Bu yolun sonu. Doğudaki bankın ardında, kapalı duvarın arkasında bir şey uyuyor...",
    };

    [MenuItem("Metroidvania/2 - Hollow Knight Tarzı Taslak")]
    public static void Setup()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null &&
            !EditorUtility.DisplayDialog("Metroidvania",
                "Assets/Scenes/HKDraft.unity zaten var. Silinip baştan kurulsun mu?", "Evet", "İptal"))
            return;

        // 1) Sprite'lar
        Sprite player = ImportSprite("Player.png", 16f);
        Sprite ground = ImportSprite("Ground.png", 16f);
        Sprite groundTop = ImportSprite("GroundTop.png", 16f);
        Sprite spikes = ImportSprite("Spikes.png", 16f);
        Sprite bench = ImportSprite("Bench.png", 16f);
        Sprite crawler = ImportSprite("Crawler.png", 16f);
        Sprite flyer = ImportSprite("Flyer.png", 16f);
        Sprite pickup = ImportSprite("Pickup.png", 16f);
        Sprite slash = ImportSprite("Slash.png", 16f);
        Sprite mask = ImportSprite("Mask.png", 16f);
        Sprite orb = ImportSprite("SoulOrb.png", 64f);
        Sprite hopper = ImportSprite("Hopper.png", 16f);
        Sprite shooter = ImportSprite("Shooter.png", 16f);
        Sprite projectile = ImportSprite("Projectile.png", 16f);

        if (player == null || ground == null || groundTop == null || spikes == null || bench == null ||
            crawler == null || flyer == null || pickup == null || slash == null || mask == null || orb == null ||
            hopper == null || shooter == null || projectile == null)
        {
            Debug.LogError("Metroidvania: Bazı sprite dosyaları bulunamadı (" + SpriteDir + "). Ctrl+R ile yenileyip tekrar dene.");
            return;
        }

        // 2) Tile'lar ve sürtünmesiz malzeme
        if (!AssetDatabase.IsValidFolder(TileDir)) AssetDatabase.CreateFolder(Root, "Tiles");
        Tile groundTile = CreateTile(ground, "Ground");
        Tile groundTopTile = CreateTile(groundTop, "GroundTop");
        PhysicsMaterial2D noFriction = CreateNoFrictionMaterial();

        // 3) Sahne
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

        int height = Level.Length;
        int width = Level[0].Length;

        // 4) Zemin
        var gridGO = new GameObject("Grid");
        gridGO.AddComponent<Grid>();
        var groundGO = new GameObject("Ground");
        groundGO.transform.SetParent(gridGO.transform, false);
        groundGO.AddComponent<Tilemap>();
        groundGO.AddComponent<TilemapRenderer>();
        groundGO.AddComponent<TilemapCollider2D>().sharedMaterial = noFriction;

        // Zemin karoları oyun başlarken bu haritadan çizilir
        var builder = groundGO.AddComponent<LevelBuilder>();
        builder.groundTile = groundTile;
        builder.groundTopTile = groundTopTile;
        builder.rows = (string[])Level.Clone();

        var enemiesParent = new GameObject("Enemies").transform;
        var hazardsParent = new GameObject("Hazards").transform;
        var objectsParent = new GameObject("Objects").transform;

        Vector3 playerStart = new Vector3(2.5f, 3f, 0f);

        for (int row = 0; row < height; row++)
        {
            int y = height - 1 - row;
            for (int x = 0; x < width; x++)
            {
                char c = Level[row][x];
                switch (c)
                {
                    case 'P':
                        playerStart = new Vector3(x + 0.5f, y + 0.8f, 0f);
                        break;
                    case 'B':
                        CreateBench(bench, new Vector3(x + 1f, y + 0.5f, 0f), objectsParent);
                        break;
                    case '^':
                        CreateSpikes(spikes, new Vector3(x + 0.5f, y + 0.5f, 0f), hazardsParent);
                        break;
                    case 'C':
                        CreateCrawler(crawler, new Vector3(x + 0.5f, y + 0.33f, 0f), enemiesParent);
                        break;
                    case 'F':
                        CreateFlyer(flyer, new Vector3(x + 0.5f, y + 0.5f, 0f), enemiesParent);
                        break;
                    case 'D':
                        CreatePickup(pickup, Ability.Dash, new Color(0.6f, 0.7f, 1f), new Vector3(x + 0.5f, y + 0.5f, 0f), objectsParent);
                        break;
                    case 'W':
                        CreatePickup(pickup, Ability.WallJump, new Color(1f, 0.7f, 0.4f), new Vector3(x + 0.5f, y + 0.5f, 0f), objectsParent);
                        break;
                    case 'J':
                        CreatePickup(pickup, Ability.DoubleJump, new Color(0.6f, 1f, 0.8f), new Vector3(x + 0.5f, y + 0.5f, 0f), objectsParent);
                        break;
                    case 'H':
                        CreateHopper(hopper, new Vector3(x + 0.5f, y + 0.45f, 0f), enemiesParent);
                        break;
                    case 'S':
                        CreateShooter(shooter, projectile, new Vector3(x + 0.5f, y + 0.5f, 0f), enemiesParent);
                        break;
                    default:
                        if (c >= '1' && c <= '9' && c - '1' < Messages.Length)
                            CreateMessageZone(Messages[c - '1'], new Vector3(x + 0.5f, y + 1f, 0f), objectsParent);
                        break;
                }
            }
        }

        // 5) Karakter
        GameObject playerGO = CreatePlayer(player, slash, noFriction, playerStart);

        // 6) Kamera
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.orthographic = true;
            cam.orthographicSize = 6f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.09f, 0.15f, 1f);
            cam.transform.position = new Vector3(playerStart.x, playerStart.y, -10f);

            var follow = cam.gameObject.AddComponent<CameraFollow>();
            follow.target = playerGO.transform;
            follow.minBounds = Vector2.zero;
            follow.maxBounds = new Vector2(width, height);
        }

        // 7) Arayüz
        CreateHUD(playerGO.GetComponent<PlayerHealth>(), mask, orb);

        // 8) Gece atmosferi: arka plan, ışıklar, efektler
        NightAtmosphere.Apply();

        // Characters klasöründe 3D model varsa oyuncuya tak
        Character3DSetup.Apply(playerGO, false);

        // Üst koridorun sonuna boss odası
        BossArenaSetup.Apply(false);

        // Boss'un arkasında Kristal Mağaralar
        Region2Setup.Apply(false);
        Region3Setup.Apply(false);

        // Ana menü ve duraklatma menüsü
        new GameObject("GameMenu").AddComponent<GameMenu>();
        EconomySetup.EnsureMerchant();

        // 9) Kaydet ve Build listesinin başına ekle
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);

        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        scenes.RemoveAll(s => s.path == ScenePath);
        scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();

        AssetDatabase.SaveAssets();
        Selection.activeGameObject = playerGO;
        Debug.Log("Hollow Knight tarzı taslak hazır! Play'e bas. Kontroller sağ üstte yazıyor.");
    }

    // ---------------- Objeler ----------------

    static GameObject CreatePlayer(Sprite sprite, Sprite slashSprite, PhysicsMaterial2D mat, Vector3 position)
    {
        var go = new GameObject("Player");
        go.transform.position = position;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = 5;

        var rb = go.AddComponent<Rigidbody2D>();
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.sleepMode = RigidbodySleepMode2D.NeverSleep;
        rb.sharedMaterial = mat;

        var capsule = go.AddComponent<CapsuleCollider2D>();
        capsule.direction = CapsuleDirection2D.Vertical;
        capsule.size = new Vector2(0.75f, 1.45f);
        capsule.sharedMaterial = mat;

        go.AddComponent<PlayerMovement>();
        go.AddComponent<PlayerHealth>();

        var slashGO = new GameObject("Slash");
        slashGO.transform.SetParent(go.transform, false);
        var slashSr = slashGO.AddComponent<SpriteRenderer>();
        slashSr.sprite = slashSprite;
        slashSr.sortingOrder = 6;
        slashSr.color = new Color(1f, 1f, 1f, 0.85f);
        slashSr.enabled = false;

        var combat = go.AddComponent<PlayerCombat>();
        combat.slash = slashSr;
        go.AddComponent<PlayerSpells>();
        go.AddComponent<PlayerWallet>();
        go.AddComponent<PlayerCharms>();
        return go;
    }

    internal static void CreateBench(Sprite sprite, Vector3 position, Transform parent)
    {
        var go = new GameObject("Bench");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = 1;
        var box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(3f, 2f);
        box.offset = new Vector2(0f, 0.5f);
        go.AddComponent<Bench>();
    }

    internal static void CreateSpikes(Sprite sprite, Vector3 position, Transform parent)
    {
        var go = new GameObject("Spikes");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = 1;
        var box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(0.9f, 0.45f);
        box.offset = new Vector2(0f, -0.25f);
        go.AddComponent<Hazard>();
    }

    internal static GameObject CreateEnemyBase(string name, Sprite sprite, Vector3 position, Transform parent, int health)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = 4;
        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.sleepMode = RigidbodySleepMode2D.NeverSleep;
        go.AddComponent<EnemyHealth>().maxHealth = health;
        return go;
    }

    internal static void CreateCrawler(Sprite sprite, Vector3 position, Transform parent)
    {
        GameObject go = CreateEnemyBase("Crawler", sprite, position, parent, 2);
        var box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(0.9f, 0.55f);
        go.AddComponent<EnemyCrawler>();
    }

    internal static void CreateFlyer(Sprite sprite, Vector3 position, Transform parent)
    {
        GameObject go = CreateEnemyBase("Flyer", sprite, position, parent, 3);
        var circle = go.AddComponent<CircleCollider2D>();
        circle.isTrigger = true;
        circle.radius = 0.4f;
        go.AddComponent<EnemyFlyer>();
    }

    internal static void CreateHopper(Sprite sprite, Vector3 position, Transform parent)
    {
        GameObject go = CreateEnemyBase("Hopper", sprite, position, parent, 3);
        var box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(0.85f, 0.8f);
        go.AddComponent<EnemyHopper>();
    }

    internal static void CreateShooter(Sprite sprite, Sprite projectileSprite, Vector3 position, Transform parent)
    {
        GameObject go = CreateEnemyBase("Shooter", sprite, position, parent, 3);
        var box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(0.85f, 0.9f);
        go.AddComponent<EnemyShooter>().projectileSprite = projectileSprite;
    }

    internal static void CreateMessageZone(string message, Vector3 position, Transform parent)
    {
        var go = new GameObject("MessageZone");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        var box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(4f, 3f);
        go.AddComponent<MessageZone>().message = message;
    }

    internal static void CreatePickup(Sprite sprite, Ability ability, Color color, Vector3 position, Transform parent)
    {
        var go = new GameObject("Pickup_" + ability);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = 3;
        var circle = go.AddComponent<CircleCollider2D>();
        circle.isTrigger = true;
        circle.radius = 0.45f;
        go.AddComponent<AbilityPickup>().ability = ability;
    }

    // ---------------- Arayüz ----------------

    static void CreateHUD(PlayerHealth player, Sprite maskSprite, Sprite orbSprite)
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var canvasGO = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler));
        canvasGO.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Ruh küresi (arka plan + dolan kısım)
        Image orbBg = CreateImage("SoulOrb", canvasGO.transform, orbSprite, new Color(0.12f, 0.12f, 0.18f, 0.9f));
        SetRect(orbBg.rectTransform, new Vector2(0f, 1f), new Vector2(30f, -30f), new Vector2(110f, 110f));

        Image orbFill = CreateImage("SoulFill", orbBg.transform, orbSprite, new Color(0.9f, 0.95f, 1f, 1f));
        orbFill.type = Image.Type.Filled;
        orbFill.fillMethod = Image.FillMethod.Vertical;
        orbFill.fillOrigin = (int)Image.OriginVertical.Bottom;
        orbFill.fillAmount = 0f;
        RectTransform fillRt = orbFill.rectTransform;
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.offsetMin = new Vector2(8f, 8f);
        fillRt.offsetMax = new Vector2(-8f, -8f);

        // Maskelerin dizileceği alan
        var masksGO = new GameObject("Masks", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        masksGO.transform.SetParent(canvasGO.transform, false);
        var masksRt = (RectTransform)masksGO.transform;
        SetRect(masksRt, new Vector2(0f, 1f), new Vector2(155f, -55f), new Vector2(500f, 60f));
        var layout = masksGO.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 6f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        // Mesaj (alt orta)
        Text message = CreateText("Message", canvasGO.transform, font, 36, TextAnchor.LowerCenter);
        SetRect(message.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1500f, 140f));

        // Kontroller (sağ üst)
        Text controls = CreateText("Controls", canvasGO.transform, font, 22, TextAnchor.UpperRight);
        SetRect(controls.rectTransform, new Vector2(1f, 1f), new Vector2(-30f, -25f), new Vector2(700f, 300f));
        controls.color = new Color(1f, 1f, 1f, 0.6f);
        controls.text = "Hareket: A/D   Zıpla: Boşluk\n" +
                        "Saldır: J  (W/S ile yukarı/aşağı)\n" +
                        "Dash: K   İyileş: F (basılı tut)\n" +
                        "Banka otur: W\n" +
                        HUD.SpellControls + "\n" + HUD.PauseControls;

        var hud = canvasGO.AddComponent<HUD>();
        hud.player = player;
        hud.maskSprite = maskSprite;
        hud.maskContainer = masksRt;
        hud.soulFill = orbFill;
        hud.messageText = message;
    }

    static Image CreateImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static Text CreateText(string name, Transform parent, Font font, int size, TextAnchor alignment)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = Color.white;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        text.text = "";
        return text;
    }

    // anchor = pivot: köşeye/kenara yapıştırma
    static void SetRect(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    // ---------------- Varlıklar ----------------

    static Sprite ImportSprite(string fileName, float pixelsPerUnit)
    {
        string path = SpriteDir + "/" + fileName;
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = pixelsPerUnit;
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
