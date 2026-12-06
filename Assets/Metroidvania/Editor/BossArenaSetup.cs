using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Menü:  Metroidvania > 5 - Boss Odası Ekle
// Açık sahnedeki seviyenin sağına, üst koridorun sonuna boss odası ekler:
// arena, giriş kapısı, Kabuk Muhafız ve ödül. Sahneyi baştan kurmaz.
// Tekrar çalıştırmak güvenlidir: önce eskisini siler.
public static class BossArenaSetup
{
    const string Root = "Assets/Metroidvania";
    const string SpriteDir = Root + "/Sprites";
    const string ArenaName = "BossArena";

    // Haritanın sağına eklenen sütunlar (üst satır = en yüksek). 15. satırdan sonrası tamamen zemin.
    // Üst koridorun zemini 14. satırda; kapı 11-13. satırlarda eski sağ duvarı açar.
    static readonly string[] Arena =
    {
        "############################",
        "############################",
        "############################",
        "############################",
        "...........................#",
        "...........................#",
        "...........................#",
        "...........................#",
        "...........................#",
        "....####...........####....#",
        "...........................#",
        "...........................#",
        "...........................#",
        "...........................#",
        "############################",
    };
    const int FloorRow = 14;
    const int CeilingRow = 3;
    static readonly int[] DoorRows = { 11, 12, 13 };

    const string HintMessage = "Bu yolun sonu. Doğudaki bankın ardında, kapalı duvarın arkasında bir şey uyuyor...";

    [MenuItem("Metroidvania/5 - Boss Odası Ekle")]
    public static void ApplyMenu()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Boss Odası", "Oyun çalışırken eklenemez. Önce Play'i durdur, sonra tekrar dene.", "Tamam");
            return;
        }

        if (!Apply(true)) return;

        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Boss odası eklendi! Üst koridorun sağ ucundaki bankın yanından odaya gir.");
    }

    public static bool Apply(bool verbose)
    {
        LevelBuilder builder = Object.FindAnyObjectByType<LevelBuilder>();
        if (builder == null || builder.rows == null)
        {
            if (verbose) EditorUtility.DisplayDialog("Boss Odası", "Açık sahnede seviye (LevelBuilder) bulunamadı. Önce HKDraft sahnesini açın.", "Tamam");
            return false;
        }

        Sprite boss = LoadSprite("Hopper.png");
        Sprite slash = LoadSprite("Slash.png");
        Sprite ground = LoadSprite("Ground.png");
        Sprite pickup = LoadSprite("Pickup.png");
        if (boss == null || slash == null || ground == null || pickup == null)
        {
            Debug.LogError("Boss Odası: Sprite dosyaları bulunamadı (" + SpriteDir + "). Önce 2. menüyü (taslak) çalıştır.");
            return false;
        }

        // Eski arenayı sil ve haritayı eski genişliğine kırp
        string[] rows = (string[])builder.rows.Clone();
        // Arkadaki bölge arenaya bağlı: arena yeniden kurulunca o da silinir (Region2Setup tekrar ekler)
        RegionZone region = Object.FindAnyObjectByType<RegionZone>();
        if (region != null)
        {
            for (int r = 0; r < rows.Length; r++)
                if (rows[r].Length > region.levelWidthBefore) rows[r] = rows[r].Substring(0, region.levelWidthBefore);
            Object.DestroyImmediate(region.gameObject);
        }
        GameObject old = GameObject.Find(ArenaName);
        if (old != null)
        {
            int oldWidth = old.GetComponent<BossArena>().levelWidthBeforeArena;
            for (int r = 0; r < rows.Length; r++)
                if (oldWidth > 0 && rows[r].Length > oldWidth) rows[r] = rows[r].Substring(0, oldWidth);
            Object.DestroyImmediate(old);
        }

        int height = rows.Length;
        int baseWidth = rows[0].Length;
        if (height <= FloorRow || rows[FloorRow][baseWidth - 1] != '#')
        {
            Debug.LogError("Boss Odası: Seviye haritası beklenenden farklı (üst koridorun zemini " + FloorRow + ". satırda olmalı).");
            return false;
        }

        // 1) Haritayı sağa genişlet ve kapıyı aç
        for (int r = 0; r < height; r++)
        {
            string extra = r < Arena.Length ? Arena[r] : new string('#', Arena[0].Length);
            char[] line = (rows[r] + extra).ToCharArray();
            if (System.Array.IndexOf(DoorRows, r) >= 0) line[baseWidth - 1] = '.';
            rows[r] = new string(line);
        }
        Undo.RecordObject(builder, "Boss Odası");
        builder.rows = rows;
        EditorUtility.SetDirty(builder);

        int width = rows[0].Length;
        float floorY = height - FloorRow;           // zeminin üst yüzeyi
        float ceilingY = height - 1 - CeilingRow;   // tavanın alt yüzeyi
        float minX = baseWidth;
        float maxX = width - 1;                     // sağ duvarın iç yüzü

        // 2) Arena (tetikleyici alan)
        var arenaGO = new GameObject(ArenaName);
        var trigger = arenaGO.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.offset = new Vector2((minX + 2f + maxX) * 0.5f, (floorY + ceilingY) * 0.5f);
        trigger.size = new Vector2(maxX - minX - 2f, ceilingY - floorY);
        var arena = arenaGO.AddComponent<BossArena>();
        arena.levelWidthBeforeArena = baseWidth;

        // 3) Kapı: dövüş başlayınca açılan duvarı kapatır
        var gate = new GameObject("Gate");
        gate.transform.SetParent(arenaGO.transform, false);
        int doorTop = DoorRows[0], doorBottom = DoorRows[DoorRows.Length - 1];
        float doorHeight = doorBottom - doorTop + 1;
        gate.transform.position = new Vector3(baseWidth - 0.5f, floorY + doorHeight * 0.5f, 0f);
        gate.AddComponent<BoxCollider2D>().size = new Vector2(1f, doorHeight);
        for (int i = 0; i < doorHeight; i++)
        {
            var block = new GameObject("Block" + i);
            block.transform.SetParent(gate.transform, false);
            block.transform.localPosition = new Vector3(0f, i - (doorHeight - 1f) * 0.5f, 0f);
            var bsr = block.AddComponent<SpriteRenderer>();
            bsr.sprite = ground;
            bsr.color = new Color(0.75f, 0.7f, 0.8f);
            bsr.sortingOrder = 2;
        }
        arena.gate = gate;

        // 4) Boss
        var bossGO = new GameObject("Boss_KabukMuhafiz");
        bossGO.transform.SetParent(arenaGO.transform, false);
        const float scale = 3.5f;
        Vector2 boxSize = new Vector2(0.85f, 0.8f);
        bossGO.transform.position = new Vector3(maxX - 3.5f, floorY + boxSize.y * scale * 0.5f, 0f);
        bossGO.transform.localScale = Vector3.one * scale;
        var sr = bossGO.AddComponent<SpriteRenderer>();
        sr.sprite = boss;
        sr.color = new Color(0.6f, 0.65f, 0.8f);
        sr.sortingOrder = 4;
        var rb = bossGO.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.sleepMode = RigidbodySleepMode2D.NeverSleep;
        var box = bossGO.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = boxSize;
        var health = bossGO.AddComponent<EnemyHealth>();
        health.maxHealth = 28;
        health.contactDamage = 1;
        health.knockbackTime = 0f;
        health.destroyOnDeath = false;
        var guardian = bossGO.AddComponent<GuardianBoss>();
        guardian.slashSprite = slash;
        guardian.arenaMinX = minX;
        guardian.arenaMaxX = maxX;
        guardian.arenaCeilingY = ceilingY;
        AddLight(bossGO.transform, new Color(1f, 0.35f, 0.3f), 6f, 0.8f);
        arena.boss = guardian;

        // 5) Ödül: kılıç güçlendirmesi (boss ölünce belirir)
        var rewardGO = new GameObject("Pickup_SwordUpgrade");
        rewardGO.transform.SetParent(arenaGO.transform, false);
        rewardGO.transform.position = new Vector3((minX + maxX) * 0.5f, floorY + 1.5f, 0f);
        var rsr = rewardGO.AddComponent<SpriteRenderer>();
        rsr.sprite = pickup;
        rsr.color = new Color(1f, 0.45f, 0.4f);
        rsr.sortingOrder = 3;
        var circle = rewardGO.AddComponent<CircleCollider2D>();
        circle.isTrigger = true;
        circle.radius = 0.45f;
        rewardGO.AddComponent<AbilityPickup>().ability = Ability.SwordUpgrade;
        AddLight(rewardGO.transform, new Color(1f, 0.5f, 0.4f), 3f, 1f);
        arena.reward = rewardGO;

        // 6) Kamera sınırlarını yeni genişliğe göre ayarla
        if (Camera.main != null)
        {
            CameraFollow follow = Camera.main.GetComponent<CameraFollow>();
            if (follow != null)
            {
                Undo.RecordObject(follow, "Boss Odası");
                follow.maxBounds = new Vector2(width, follow.maxBounds.y);
                EditorUtility.SetDirty(follow);
            }
        }

        // 7) Eski "sıradaki adım: boss odası" mesajını ipucuna çevir
        foreach (MessageZone zone in Object.FindObjectsByType<MessageZone>())
        {
            if (zone.message != null && zone.message.Contains("boss odası"))
            {
                Undo.RecordObject(zone, "Boss Odası");
                zone.message = HintMessage;
                EditorUtility.SetDirty(zone);
            }
        }

        Undo.RegisterCreatedObjectUndo(arenaGO, "Boss Odası");
        return true;
    }

    static void AddLight(Transform parent, Color color, float radius, float intensity)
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
