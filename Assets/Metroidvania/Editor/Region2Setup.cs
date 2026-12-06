using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Menü:  Metroidvania > 6 - Kristal Mağaralar Ekle
// Boss odasının sağ duvarına bir çıkış açar (boss yenilene kadar kapalı) ve arkasına
// yeni bölgeyi ekler: iniş bacası, iki mağara, gizli oda, yeni düşmanlar ve oyunun sonu.
// Önce boss odası eklenmiş olmalı. Tekrar çalıştırmak güvenlidir: önce eskisini siler.
public static class Region2Setup
{
    const string Root = "Assets/Metroidvania";
    const string SpriteDir = Root + "/Sprites";
    const string RegionName = "Region2_KristalMagaralar";

    // Haritanın sağına eklenen sütunlar (üst satır = en yüksek). Satır sayısı seviyeyle aynı olmalı.
    //  #  zemin            .  boşluk           B  bank             ^  diken
    //  F  uçan düşman      S  ateş eden        K  kalkanlı         X  patlayan
    //  Q  kırılabilir duvar (üst üste olanlar tek duvar olur)      M  maske parçası
    //  L  parlayan kristal (süs)               E  son: kristal kalp
    //  1  mesaj alanı
    static readonly string[] Map =
    {
        "############################################################",
        "############################################################",
        "############################################################",
        "############################################################",
        "############################################################",
        "############################################################",
        "############################################################",
        "############################################################",
        "############################################################",
        "############################################################",
        ".................###########################################",
        ".................###########################################",
        ".....1...........###########################################",
        ".................###########################################",
        "############.....###########################################",
        "############.....###########################################",
        "############.....###########################...............#",
        "############.....###########################.............L.#",
        "############.....###########################...............#",
        "############.....###########################...............#",
        "############.....###########################..........X....#",
        "############.....###########################....S..........#",
        "###########..............................###..####.........#",
        "###########...........F...............L..###...............#",
        "###########..................####........###...............#",
        "###########..............................###...............#",
        "###########.........####.................###........####...#",
        "###...L...#................................................#",
        "###.......Q........................................X.......#",
        "###.......Q................................................#",
        "###..M....Q...B..L.................K..........####.........#",
        "########################....################...............#",
        "########################^^^^################...............#",
        "############################################.L.............#",
        "############################################......K.....E..#",
        "############################################################",
        "############################################################",
        "############################################################",
        "############################################################",
        "############################################################",
    };

    // Boss odasının sağ duvarında açılan çıkış (satırlar)
    static readonly int[] ExitRows = { 11, 12, 13 };

    static readonly string[] Messages =
    {
        "Duvarlardaki çatlaklara dikkat et: bazıları kırılabilir.\nŞişkin yaratıklara yakından vurma, patlarlar!",
    };

    static readonly Color[] CrystalColors = { new Color(0.4f, 0.9f, 1f), new Color(0.8f, 0.5f, 1f) };

    [MenuItem("Metroidvania/6 - Kristal Mağaralar Ekle")]
    public static void ApplyMenu()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Kristal Mağaralar", "Oyun çalışırken eklenemez. Önce Play'i durdur, sonra tekrar dene.", "Tamam");
            return;
        }
        if (!Apply(true)) return;

        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Kristal Mağaralar eklendi! Boss'u yenince odanın sağ duvarı açılır.");
    }

    public static bool Apply(bool verbose)
    {
        LevelBuilder builder = Object.FindAnyObjectByType<LevelBuilder>();
        BossArena arena = Object.FindAnyObjectByType<BossArena>();
        if (builder == null || builder.rows == null || arena == null)
        {
            if (verbose) EditorUtility.DisplayDialog("Kristal Mağaralar", "Önce boss odasını ekle (Metroidvania > 5 - Boss Odası Ekle).", "Tamam");
            return false;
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
            Debug.LogError("Kristal Mağaralar: Sprite dosyaları bulunamadı (" + SpriteDir + ").");
            return false;
        }

        // Eski bölgeyi sil ve haritayı eski genişliğine kırp
        string[] rows = (string[])builder.rows.Clone();
        RegionZone old = Object.FindAnyObjectByType<RegionZone>();
        if (old != null)
        {
            for (int r = 0; r < rows.Length; r++)
                if (rows[r].Length > old.levelWidthBefore) rows[r] = rows[r].Substring(0, old.levelWidthBefore);
            Object.DestroyImmediate(old.gameObject);
        }

        int height = rows.Length;
        int baseWidth = rows[0].Length;
        if (height != Map.Length)
        {
            Debug.LogError("Kristal Mağaralar: Seviye " + height + " satır, bölge haritası " + Map.Length + " satır. Aynı olmalı.");
            return false;
        }

        // 1) Haritayı genişlet, boss odasının sağ duvarında çıkışı aç
        for (int r = 0; r < height; r++)
        {
            char[] line = (rows[r] + ToTiles(Map[r])).ToCharArray();
            if (System.Array.IndexOf(ExitRows, r) >= 0) line[baseWidth - 1] = '.';
            rows[r] = new string(line);
        }
        Undo.RecordObject(builder, "Kristal Mağaralar");
        builder.rows = rows;
        EditorUtility.SetDirty(builder);
        int width = rows[0].Length;

        // 2) Bölge alanı (tetikleyici): girince başlık, ışık ve gökyüzü değişir
        var regionGO = new GameObject(RegionName);
        var trigger = regionGO.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.offset = new Vector2((baseWidth + width) * 0.5f, height * 0.5f);
        trigger.size = new Vector2(width - baseWidth, height);
        var zone = regionGO.AddComponent<RegionZone>();
        zone.levelWidthBefore = baseWidth;
        Transform parent = regionGO.transform;

        // 3) Boss yenilene kadar çıkışı kapatan duvar
        int top = ExitRows[0], bottom = ExitRows[ExitRows.Length - 1];
        float exitHeight = bottom - top + 1;
        float exitBottomY = height - 1 - bottom;
        GameObject exitGate = CreateWall("ExitGate", ground, new Vector3(baseWidth - 0.5f, exitBottomY + exitHeight * 0.5f, 0f),
                                         (int)exitHeight, new Color(0.75f, 0.7f, 0.8f), parent);
        Undo.RecordObject(arena, "Kristal Mağaralar");
        arena.exitGate = exitGate;
        EditorUtility.SetDirty(arena);

        // 4) Haritadaki nesneler
        var walls = new HashSet<Vector2Int>();
        for (int r = 0; r < height; r++)
        {
            int y = height - 1 - r;
            for (int c = 0; c < Map[r].Length; c++)
            {
                int x = baseWidth + c;
                char ch = Map[r][c];
                switch (ch)
                {
                    case 'B':
                        HKDraftSetup.CreateBench(bench, new Vector3(x + 1f, y + 0.5f, 0f), parent);
                        AddLight(parent.GetChild(parent.childCount - 1), new Color(1f, 0.85f, 0.6f), 4f, 0.8f);
                        break;
                    case '^':
                        HKDraftSetup.CreateSpikes(spikes, new Vector3(x + 0.5f, y + 0.5f, 0f), parent);
                        break;
                    case 'F':
                        HKDraftSetup.CreateFlyer(flyer, new Vector3(x + 0.5f, y + 0.5f, 0f), parent);
                        break;
                    case 'S':
                        HKDraftSetup.CreateShooter(shooter, projectile, new Vector3(x + 0.5f, y + 0.5f, 0f), parent);
                        break;
                    case 'K':
                        CreateShielded(crawler, new Vector3(x + 0.5f, y + 0.33f, 0f), parent);
                        break;
                    case 'X':
                        CreateExploder(flyer, new Vector3(x + 0.5f, y + 0.5f, 0f), parent);
                        break;
                    case 'M':
                        HKDraftSetup.CreatePickup(pickup, Ability.MaskShard, new Color(1f, 1f, 1f), new Vector3(x + 0.5f, y + 0.5f, 0f), parent);
                        AddLight(parent.GetChild(parent.childCount - 1), Color.white, 3f, 1f);
                        break;
                    case 'L':
                        CreateCrystal(pickup, new Vector3(x + 0.5f, y + 0.5f, 0f), CrystalColors[(x + y) % CrystalColors.Length], parent);
                        break;
                    case 'E':
                        CreateEnding(pickup, new Vector3(x + 0.5f, y + 1f, 0f), parent);
                        break;
                    case 'Q':
                        // Üst üste Q'lar tek duvar: en üsttekinden başlayıp aşağı say
                        if (r > 0 && Map[r - 1][c] == 'Q') break;
                        int count = 0;
                        while (r + count < height && Map[r + count][c] == 'Q') count++;
                        float centerY = y + 1f - count * 0.5f;
                        GameObject wall = CreateWall("BreakableWall", ground, new Vector3(x + 0.5f, centerY, 0f), count,
                                                     new Color(0.85f, 0.78f, 0.75f), parent);
                        wall.AddComponent<BreakableWall>().saveId = "Wall_" + x + "_" + y;
                        break;
                    default:
                        if (ch >= '1' && ch <= '9' && ch - '1' < Messages.Length)
                            HKDraftSetup.CreateMessageZone(Messages[ch - '1'], new Vector3(x + 0.5f, y + 1f, 0f), parent);
                        break;
                }
            }
        }

        // 5) Kamera sınırları
        if (Camera.main != null)
        {
            CameraFollow follow = Camera.main.GetComponent<CameraFollow>();
            if (follow != null)
            {
                Undo.RecordObject(follow, "Kristal Mağaralar");
                follow.maxBounds = new Vector2(width, follow.maxBounds.y);
                EditorUtility.SetDirty(follow);
            }
        }

        Undo.RegisterCreatedObjectUndo(regionGO, "Kristal Mağaralar");
        return true;
    }

    // Haritada sadece # zemin karosu olur; harfler nesnedir (Q duvarı da karo değil, kırılabilen nesne)
    static string ToTiles(string line)
    {
        char[] chars = line.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
            if (chars[i] != '#') chars[i] = '.';
        return new string(chars);
    }

    // Üst üste karolardan oluşan katı duvar (kapı ve kırılabilir duvar için)
    internal static GameObject CreateWall(string name, Sprite sprite, Vector3 center, int blocks, Color color, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.AddComponent<BoxCollider2D>().size = new Vector2(1f, blocks);
        for (int i = 0; i < blocks; i++)
        {
            var block = new GameObject("Block" + i);
            block.transform.SetParent(go.transform, false);
            block.transform.localPosition = new Vector3(0f, i - (blocks - 1) * 0.5f, 0f);
            var sr = block.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = 2;
        }
        return go;
    }

    internal static void CreateShielded(Sprite sprite, Vector3 position, Transform parent)
    {
        GameObject go = HKDraftSetup.CreateEnemyBase("Shielded", sprite, position, parent, 4);
        go.GetComponent<SpriteRenderer>().color = new Color(0.65f, 0.75f, 0.95f);
        var box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(0.9f, 0.55f);
        go.AddComponent<EnemyShielded>();
    }

    internal static void CreateExploder(Sprite sprite, Vector3 position, Transform parent)
    {
        GameObject go = HKDraftSetup.CreateEnemyBase("Exploder", sprite, position, parent, 2);
        go.transform.localScale = Vector3.one * 1.25f;
        go.GetComponent<SpriteRenderer>().color = new Color(1f, 0.6f, 0.35f);
        var circle = go.AddComponent<CircleCollider2D>();
        circle.isTrigger = true;
        circle.radius = 0.4f;
        go.AddComponent<EnemyExploder>();
        AddLight(go.transform, new Color(1f, 0.5f, 0.25f), 2.5f, 0.6f);
    }

    // Süs: duvarda parlayan kristal
    internal static void CreateCrystal(Sprite sprite, Vector3 position, Color color, Transform parent)
    {
        var go = new GameObject("Crystal");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
        go.transform.localScale = Vector3.one * 0.6f;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = 1;
        AddLight(go.transform, color, 5f, 0.9f);
    }

    static void CreateEnding(Sprite sprite, Vector3 position, Transform parent)
    {
        var go = new GameObject("KristalKalp_Son");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = Vector3.one * 1.8f;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(1f, 0.7f, 0.9f);
        sr.sortingOrder = 3;
        var circle = go.AddComponent<CircleCollider2D>();
        circle.isTrigger = true;
        circle.radius = 0.5f;
        go.AddComponent<EndingShrine>();
        AddLight(go.transform, new Color(1f, 0.6f, 0.85f), 7f, 1.2f);
    }

    internal static void AddLight(Transform parent, Color color, float radius, float intensity)
    {
        var go = new GameObject("Glow");
        go.transform.SetParent(parent, false);
        // Ebeveynin ölçeğini geri al: yarıçap dünya biriminde kalsın
        Vector3 s = parent.lossyScale;
        go.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
        var light = go.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.pointLightOuterRadius = radius;
        light.pointLightInnerRadius = 0f;
    }

    static Sprite LoadSprite(string fileName)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(SpriteDir + "/" + fileName);
    }
}
