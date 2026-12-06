using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Fırtına Kuleleri (3. bölge) ve geri dönüş sırları.
//  - Kristal Mağaraların en sağdaki büyük salonunun sağ üst köşesinde bir geçit açar (duvara tırmanarak ulaşılır)
//  - Sağa yeni bölgeyi ekler: bank, yüksek kule salonu, Fırtına Gözü boss arenası (ödül: Gölge Atılışı)
//  - Gölge perdeleri: sadece Gölge Atılışı ile geçilir. Arkalarında gizli tılsımlar var:
//      * Fırtına Kulelerinin alt koridorunda: Fırtına Tüyü
//      * Başlangıç bölgesinin sol üstündeki havada asılı kaya bloğunun içinde: Derin Odak
public static class Region3Setup
{
    const string Root = "Assets/Metroidvania";
    const string SpriteDir = Root + "/Sprites";
    const string RegionName = "Region3_FirtinaKuleleri";

    //  #  zemin   .  boşluk   B  bank   ^  diken   F  uçan   S  ateş eden   X  patlayan   K  kalkanlı
    //  G  gölge perdesi (üst üste olanlar tek perde)   T  gizli tılsım (Fırtına Tüyü)   L  rüzgâr feneri (süs)
    //  1, 2  mesaj alanı
    static readonly string[] Map =
    {
        "################################################################",
        "################################################################",
        "################################################################",
        "################################################################",
        "#############..................................................#",
        "#############.....................2............................#",
        "#############..................................................#",
        "##################.......#################.....................#",
        "#############.................#########........................#",
        "#############.......F.........#########........................#",
        "#############.........######..#########........................#",
        "#############.................#########.........#####..........#",
        "#############..L..............#########........................#",
        "#############.######..........#########........................#",
        "#############.................#########........................#",
        "#############.............S...#########........................#",
        "........................###############...####..........####...#",
        "...L..........................#########........................#",
        "..1...B.......................#########........................#",
        "##################............#########........................#",
        "#############.................#########........................#",
        "#############..............L..#########........................#",
        "#############......#####......##################################",
        "#############.................##################################",
        "#############...F.............##################################",
        "#############............#######################################",
        "#############.................##################################",
        "#############..............X..##################################",
        "#############.......#####.....##################################",
        "#############.................##################################",
        "#############.................##############.........###########",
        "#################.........##################.........###########",
        "#############.........................F....G.........###########",
        "#############..............................G..L......###########",
        "#############.....^^^^^^^^..........K......G.....T...###########",
        "################################################################",
        "################################################################",
        "################################################################",
        "################################################################",
        "################################################################"

    };

    static readonly string[] Messages =
    {
        "Rüzgâr uğulduyor... Kuleler yukarı doğru uzanıyor.\nPlatformlardan tırman, en tepede bir şey seni izliyor.",
        "Aşağıda, kapalı bir geçidin önünde mor bir gölge perdesi var. Onu aşmanın bir yolu olmalı...",
    };

    // Kule salonunun içindeki boss arenası (bölge sütun/satırları)
    const int ArenaMinCol = 39, ArenaMaxCol = 62, ArenaCeilingRow = 3, ArenaFloorRow = 22;
    static readonly int[] DoorRows = { 4, 5, 6 };
    const int DoorCol = 38;

    // Kristal Mağaraların sağ duvarında açılacak geçit (satırlar) ve tırmanmak için eklenen çıkıntı
    static readonly int[] EntranceRows = { 16, 17, 18 };
    const int LedgeRow = 21;

    static readonly Color StormColor = new Color(0.6f, 0.85f, 1f);
    static readonly Color GateTint = new Color(0.16f, 0.06f, 0.25f, 0.92f);

    [MenuItem("Metroidvania/7 - Fırtına Kuleleri Ekle")]
    public static void ApplyMenu()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Fırtına Kuleleri", "Oyun çalışırken eklenemez. Önce Play'i durdur, sonra tekrar dene.", "Tamam");
            return;
        }
        if (!Apply(true)) return;
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Fırtına Kuleleri eklendi!");
    }

    public static bool Apply(bool verbose)
    {
        if (Object.FindAnyObjectByType<StormEyeBoss>() != null)
        {
            if (verbose) EditorUtility.DisplayDialog("Fırtına Kuleleri", "Fırtına Kuleleri zaten ekli.", "Tamam");
            return false;
        }

        LevelBuilder builder = Object.FindAnyObjectByType<LevelBuilder>();
        RegionZone crystal = null;
        foreach (RegionZone z in Object.FindObjectsByType<RegionZone>()) crystal = z;
        if (builder == null || builder.rows == null || crystal == null)
        {
            if (verbose) EditorUtility.DisplayDialog("Fırtına Kuleleri", "Önce Kristal Mağaraları ekle (Metroidvania > 6).", "Tamam");
            return false;
        }

        string[] rows = (string[])builder.rows.Clone();
        int height = rows.Length;
        int baseWidth = rows[0].Length;
        if (height != Map.Length)
        {
            Debug.LogError("Fırtına Kuleleri: Seviye yüksekliği beklenenden farklı (" + height + " satır).");
            return false;
        }
        // Kristal Mağaraların sağ salonu: geçidin hemen solu boş olmalı
        foreach (int r in EntranceRows)
        {
            if (rows[r][baseWidth - 2] != '.' || rows[r][baseWidth - 1] != '#')
            {
                Debug.LogError("Fırtına Kuleleri: Kristal Mağaraların sağ duvarı beklenen yerde değil, bölge eklenmedi.");
                return false;
            }
        }

        Sprite ground = LoadSprite("Ground.png");
        Sprite bench = LoadSprite("Bench.png");
        Sprite spikes = LoadSprite("Spikes.png");
        Sprite flyer = LoadSprite("Flyer.png");
        Sprite crawler = LoadSprite("Crawler.png");
        Sprite shooter = LoadSprite("Shooter.png");
        Sprite projectile = LoadSprite("Projectile.png");
        Sprite pickup = LoadSprite("Pickup.png");
        if (ground == null || bench == null || spikes == null || flyer == null || crawler == null ||
            shooter == null || projectile == null || pickup == null)
        {
            Debug.LogError("Fırtına Kuleleri: Sprite dosyaları bulunamadı (" + SpriteDir + ").");
            return false;
        }

        // 1) Haritayı genişlet: geçidi aç, tırmanma çıkıntısını ekle, yeni bölgeyi sağa ekle
        for (int r = 0; r < height; r++)
        {
            char[] line = (rows[r] + ToTiles(Map[r])).ToCharArray();
            if (System.Array.IndexOf(EntranceRows, r) >= 0) line[baseWidth - 1] = '.';
            if (r == LedgeRow)
                for (int c = baseWidth - 5; c <= baseWidth - 2; c++)
                    if (line[c] == '.') line[c] = '#';
            rows[r] = new string(line);
        }
        int width = rows[0].Length;

        var regionGO = new GameObject(RegionName);
        var trigger = regionGO.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.offset = new Vector2((baseWidth + width) * 0.5f, height * 0.5f);
        trigger.size = new Vector2(width - baseWidth, height);
        var zone = regionGO.AddComponent<RegionZone>();
        zone.regionName = "FIRTINA KULELERİ";
        zone.regionSubtitle = "Rüzgârın hiç dinmediği yükseklikler";
        zone.lightColor = new Color(0.55f, 0.75f, 0.95f);
        zone.lightIntensity = 0.6f;
        zone.backgroundColor = new Color(0.02f, 0.04f, 0.08f);
        zone.levelWidthBefore = baseWidth;
        Transform parent = regionGO.transform;

        // 2) Haritadaki nesneler
        var gates = new HashSet<Vector2Int>();
        for (int r = 0; r < height; r++)
        {
            int y = height - 1 - r;
            for (int c = 0; c < Map[r].Length; c++)
            {
                int x = baseWidth + c;
                char ch = Map[r][c];
                switch (ch)
                {
                    case 'B': HKDraftSetup.CreateBench(bench, new Vector3(x + 1f, y + 0.5f, 0f), parent); break;
                    case '^': HKDraftSetup.CreateSpikes(spikes, new Vector3(x + 0.5f, y + 0.5f, 0f), parent); break;
                    case 'F': HKDraftSetup.CreateFlyer(flyer, new Vector3(x + 0.5f, y + 0.5f, 0f), parent); break;
                    case 'S': HKDraftSetup.CreateShooter(shooter, projectile, new Vector3(x + 0.5f, y + 0.5f, 0f), parent); break;
                    case 'K': Region2Setup.CreateShielded(crawler, new Vector3(x + 0.5f, y + 0.33f, 0f), parent); break;
                    case 'X': Region2Setup.CreateExploder(flyer, new Vector3(x + 0.5f, y + 0.5f, 0f), parent); break;
                    case 'L': Region2Setup.CreateCrystal(pickup, new Vector3(x + 0.5f, y + 0.5f, 0f), StormColor, parent); break;
                    case 'T':
                        CreateCharm(pickup, Charm.StormFeather, new Vector3(x + 0.5f, y + 0.5f, 0f), parent);
                        break;
                    case 'G':
                        if (gates.Contains(new Vector2Int(c, r))) break;
                        int count = 0;
                        while (r + count < height && Map[r + count][c] == 'G')
                        {
                            gates.Add(new Vector2Int(c, r + count));
                            count++;
                        }
                        CreateShadowGate(ground, new Vector3(x + 0.5f, y + 1f - count * 0.5f, 0f), count, parent);
                        break;
                    default:
                        if (ch >= '1' && ch <= '9' && ch - '1' < Messages.Length)
                            HKDraftSetup.CreateMessageZone(Messages[ch - '1'], new Vector3(x + 0.5f, y + 1f, 0f), parent);
                        break;
                }
            }
        }

        // 3) Boss arenası
        CreateArena(ground, flyer, projectile, pickup, baseWidth, height, parent);

        // 4) Başlangıç bölgesindeki gizli oda (Derin Odak tılsımı)
        AddStartHiddenRoom(rows, ground, pickup, height);

        Undo.RecordObject(builder, "Fırtına Kuleleri");
        builder.rows = rows;
        EditorUtility.SetDirty(builder);

        // 5) Kamera sınırları
        if (Camera.main != null)
        {
            CameraFollow follow = Camera.main.GetComponent<CameraFollow>();
            if (follow != null)
            {
                Undo.RecordObject(follow, "Fırtına Kuleleri");
                follow.maxBounds = new Vector2(width, follow.maxBounds.y);
                EditorUtility.SetDirty(follow);
            }
        }

        Undo.RegisterCreatedObjectUndo(regionGO, "Fırtına Kuleleri");
        return true;
    }

    static void CreateArena(Sprite ground, Sprite bossSprite, Sprite projectile, Sprite pickup, int baseWidth, int height, Transform parent)
    {
        float minX = baseWidth + ArenaMinCol;
        float maxX = baseWidth + ArenaMaxCol + 1;           // sağ duvarın iç yüzü
        float floorY = height - ArenaFloorRow;              // zeminin üst yüzeyi
        float ceilingY = height - 1 - ArenaCeilingRow;      // tavanın alt yüzeyi

        var arenaGO = new GameObject("BossArena_FirtinaGozu");
        arenaGO.transform.SetParent(parent, false);
        var trigger = arenaGO.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        // Sadece arenanın alt kısmı: kapıdan atlayıp aşağı inince dövüş başlar
        trigger.offset = new Vector2((minX + 1f + maxX) * 0.5f, (floorY + ceilingY - 6f) * 0.5f);
        trigger.size = new Vector2(maxX - minX - 1f, ceilingY - 6f - floorY);
        var arena = arenaGO.AddComponent<BossArena>();
        arena.victoryMessage = "FIRTINA GÖZÜ yenildi! Kalbin mühürlerinden biri daha kırıldı. Yerde mor bir pelerin parlıyor...";

        // Kapı: dövüş başlayınca girişi kapatır
        int doorTop = DoorRows[0], doorBottom = DoorRows[DoorRows.Length - 1];
        int doorCount = doorBottom - doorTop + 1;
        float doorBottomY = height - 1 - doorBottom;
        arena.gate = Region2Setup.CreateWall("Gate", ground, new Vector3(baseWidth + DoorCol + 0.5f, doorBottomY + doorCount * 0.5f, 0f),
                                             doorCount, new Color(0.6f, 0.75f, 0.9f), arenaGO.transform);

        // Boss
        var bossGO = new GameObject("Boss_FirtinaGozu");
        bossGO.transform.SetParent(arenaGO.transform, false);
        const float scale = 3.2f;
        bossGO.transform.position = new Vector3((minX + maxX) * 0.5f, ceilingY - 5f, 0f);
        bossGO.transform.localScale = Vector3.one * scale;
        var sr = bossGO.AddComponent<SpriteRenderer>();
        sr.sprite = bossSprite;
        sr.color = new Color(0.65f, 0.85f, 1f);
        sr.sortingOrder = 4;
        var rb = bossGO.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.sleepMode = RigidbodySleepMode2D.NeverSleep;
        var circle = bossGO.AddComponent<CircleCollider2D>();
        circle.isTrigger = true;
        circle.radius = 0.38f;
        var health = bossGO.AddComponent<EnemyHealth>();
        health.maxHealth = 34;
        health.contactDamage = 1;
        health.knockbackTime = 0f;
        health.destroyOnDeath = false;
        var storm = bossGO.AddComponent<StormEyeBoss>();
        storm.displayName = "FIRTINA GÖZÜ";
        storm.bossId = "StormEye";
        storm.projectileSprite = projectile;
        storm.arenaMinX = minX;
        storm.arenaMaxX = maxX;
        storm.arenaFloorY = floorY;
        storm.arenaCeilingY = ceilingY;
        Region2Setup.AddLight(bossGO.transform, StormColor, 7f, 0.9f);
        arena.boss = storm;

        // Ödül: Gölge Atılışı (boss ölünce belirir)
        var rewardGO = CreatePickup(pickup, Ability.ShadowDash, new Color(0.6f, 0.35f, 1f),
                                    new Vector3((minX + maxX) * 0.5f, floorY + 1.2f, 0f), arenaGO.transform);
        rewardGO.name = "Pickup_ShadowDash";
        arena.reward = rewardGO;
    }

    // Başlangıç bölgesinin sol üstündeki havada asılı kaya bloğunun (satır 1-6, sütun 20-30) içine gizli oda oyar.
    // Solundan gölge perdesiyle girilir; ulaşmak için bir basamak ve bir çıkıntı eklenir.
    static void AddStartHiddenRoom(string[] rows, Sprite ground, Sprite pickup, int height)
    {
        // Beklenen yerleşim değilse dokunma
        for (int r = 1; r <= 6; r++)
            for (int c = 20; c <= 30; c++)
                if (rows[r][c] != '#') { Debug.LogWarning("Fırtına Kuleleri: Başlangıçtaki gizli oda eklenemedi (harita farklı)."); return; }
        for (int c = 16; c <= 19; c++) if (rows[6][c] != '.') return;
        for (int c = 10; c <= 13; c++) if (rows[11][c] != '.') return;

        SetTiles(rows, 3, 5, 21, 29, '.');   // oda
        SetTiles(rows, 3, 5, 20, 20, 'G');   // perde (karo değil, haritada mor görünür)
        SetTiles(rows, 6, 6, 16, 19, '#');   // perdenin önündeki çıkıntı
        SetTiles(rows, 11, 11, 10, 13, '#'); // yerden çıkıntıya basamak

        var parentGO = new GameObject("GizliOda_DerinOdak");
        Undo.RegisterCreatedObjectUndo(parentGO, "Gizli Oda");
        GameObject objects = GameObject.Find("Objects");
        if (objects != null) parentGO.transform.SetParent(objects.transform, true);

        // Perde: sütun 20, satır 3-5
        float gateBottomY = height - 1 - 5;
        CreateShadowGate(ground, new Vector3(20.5f, gateBottomY + 1.5f, 0f), 3, parentGO.transform);
        CreateCharm(pickup, Charm.DeepFocus, new Vector3(26.5f, gateBottomY + 0.6f, 0f), parentGO.transform);
        Region2Setup.CreateCrystal(pickup, new Vector3(28.5f, gateBottomY + 2.2f, 0f), new Color(0.7f, 0.5f, 1f), parentGO.transform);
    }

    static void SetTiles(string[] rows, int r0, int r1, int c0, int c1, char ch)
    {
        for (int r = r0; r <= r1; r++)
        {
            char[] line = rows[r].ToCharArray();
            for (int c = c0; c <= c1; c++) line[c] = ch;
            rows[r] = new string(line);
        }
    }

    // Gölge perdesi: katı duvar, sadece Gölge Atılışı ile geçilir
    static void CreateShadowGate(Sprite sprite, Vector3 center, int blocks, Transform parent)
    {
        GameObject go = Region2Setup.CreateWall("ShadowGate", sprite, center, blocks, GateTint, parent);
        foreach (SpriteRenderer sr in go.GetComponentsInChildren<SpriteRenderer>()) sr.sortingOrder = 3;
        go.AddComponent<ShadowGate>();
    }

    static void CreateCharm(Sprite sprite, Charm charm, Vector3 position, Transform parent)
    {
        GameObject go = CreatePickup(sprite, Ability.Charm, new Color(1f, 0.85f, 0.4f), position, parent);
        go.name = "Charm_" + charm;
        go.GetComponent<AbilityPickup>().charm = charm;
    }

    static GameObject CreatePickup(Sprite sprite, Ability ability, Color color, Vector3 position, Transform parent)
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
        Region2Setup.AddLight(go.transform, color, 3f, 1f);
        return go;
    }

    // Haritada sadece # zemin karosu olur; G (gölge perdesi) haritada gösterilsin diye kalır, karo olmaz
    static string ToTiles(string line)
    {
        char[] chars = line.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
            if (chars[i] != '#' && chars[i] != '^' && chars[i] != 'G') chars[i] = '.';
        return new string(chars);
    }

    static Sprite LoadSprite(string fileName)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(SpriteDir + "/" + fileName);
    }
}
