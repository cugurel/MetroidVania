using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Kodlar derlendiğinde açık sahnedeki oyuncuyu ve seviyeyi yeni özelliklere göre günceller
// ve sahneyi kaydeder. Böylece yeni bileşenler sadece oyun sırasında değil, sahnede kalıcı olur.
//  - Player'a PlayerSpells (uzaktan saldırılar) ekler
//  - Boss odası yoksa ekler
//  - Boss'un arkasındaki Kristal Mağaralar bölgesi yoksa ekler
//  - Ana menü / duraklatma menüsü (GameMenu) yoksa ekler
//  - Ölüm animasyonunu karakterin Animator'üne ekler
//  - Player'a para (PlayerWallet) ve tılsım (PlayerCharms) ekler, tüccarı koyar
// Eksik bir şey yoksa hiçbir şey yapmaz.
[InitializeOnLoad]
public static class SceneAutoUpgrade
{
    static SceneAutoUpgrade()
    {
        EditorApplication.delayCall += Run;
    }

    [MenuItem("Metroidvania/Sahneyi Güncelle ve Kaydet")]
    static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;

        GameObject player = GameObject.Find("Player");
        if (player == null || player.GetComponent<PlayerCombat>() == null) return; // bu oyunun sahnesi değil

        bool changed = false;

        // Animator klasörüne ölüm animasyonu eklendiyse karakterin Animator'üne "Death" durumunu ekle
        Character3DSetup.EnsureDeathState();
        Character3DSetup.EnsureJumpState();

        if (player.GetComponent<PlayerSpells>() == null)
        {
            Undo.AddComponent<PlayerSpells>(player);
            Debug.Log("Sahne güncellendi: Player'a PlayerSpells (uzaktan saldırılar) eklendi.");
            changed = true;
        }

        // Denge ayarı: dolu ruhla 5 ateş topu, güçlü kesik daha çabuk dolar (sahnede eski değerler kaldıysa güncelle)
        PlayerSpells spells = player.GetComponent<PlayerSpells>();
        if (spells != null && (spells.fireballCost == 33 || Mathf.Approximately(spells.chargeTime, 0.8f)))
        {
            Undo.RecordObject(spells, "Denge");
            if (spells.fireballCost == 33) spells.fireballCost = 19;
            if (Mathf.Approximately(spells.chargeTime, 0.8f)) spells.chargeTime = 0.45f;
            EditorUtility.SetDirty(spells);
            Debug.Log("Sahne güncellendi: Ateş topu 19 ruh (dolu ruhla 5 atış), güçlü kesik 0.7 sn'de doluyor.");
            changed = true;
        }

        // Denge ayarı: Fırtına Gözü daha yavaş (sahnede ilk sürümün değerleri kaldıysa güncelle)
        StormEyeBoss storm = Object.FindAnyObjectByType<StormEyeBoss>(FindObjectsInactive.Include);
        if (storm != null && Mathf.Approximately(storm.diveSpeed, 22f))
        {
            Undo.RecordObject(storm, "Denge");
            storm.moveSpeed = 5f;
            storm.diveSpeed = 15f;
            storm.diveWarnTime = 0.85f;
            storm.shockwaveSpeed = 7f;
            storm.ringCount = 8;
            storm.projectileSpeed = 5f;
            storm.hailCount = 5;
            storm.rageSpeedMultiplier = 1.15f;
            EditorUtility.SetDirty(storm);
            Debug.Log("Sahne güncellendi: Fırtına Gözü yavaşlatıldı.");
            changed = true;
        }

        if (player.GetComponent<PlayerWallet>() == null)
        {
            Undo.AddComponent<PlayerWallet>(player);
            Debug.Log("Sahne güncellendi: Player'a para (akçe) eklendi.");
            changed = true;
        }

        if (player.GetComponent<PlayerCharms>() == null)
        {
            Undo.AddComponent<PlayerCharms>(player);
            Debug.Log("Sahne güncellendi: Player'a tılsımlar eklendi.");
            changed = true;
        }

        if (EconomySetup.EnsureMerchant())
        {
            Debug.Log("Sahne güncellendi: Tüccar başlangıçtaki bankın yanına eklendi.");
            changed = true;
        }

        if (Object.FindAnyObjectByType<BossArena>() == null && BossArenaSetup.Apply(false))
        {
            Debug.Log("Sahne güncellendi: Boss odası eklendi.");
            changed = true;
        }

        if (Object.FindAnyObjectByType<RegionZone>() == null && Object.FindAnyObjectByType<BossArena>() != null
            && Region2Setup.Apply(false))
        {
            Debug.Log("Sahne güncellendi: Kristal Mağaralar bölgesi eklendi.");
            changed = true;
        }

        if (Object.FindAnyObjectByType<StormEyeBoss>() == null && Object.FindAnyObjectByType<RegionZone>() != null
            && Region3Setup.Apply(false))
        {
            Debug.Log("Sahne güncellendi: Fırtına Kuleleri bölgesi, Fırtına Gözü boss'u ve gölge perdeleri eklendi.");
            changed = true;
        }

        if (BossModelSetup.Apply())
        {
            Debug.Log("Sahne güncellendi: Kabuk Muhafız artık Warrok 3D modeliyle görünüyor.");
            changed = true;
        }

        if (Object.FindAnyObjectByType<GameMenu>() == null)
        {
            var menu = new GameObject("GameMenu");
            menu.AddComponent<GameMenu>();
            Undo.RegisterCreatedObjectUndo(menu, "GameMenu");
            Debug.Log("Sahne güncellendi: Ana menü ve duraklatma menüsü eklendi.");
            changed = true;
        }

        GameMenu gameMenu = Object.FindAnyObjectByType<GameMenu>();
        if (gameMenu != null && Object.FindAnyObjectByType<WorldMap>() == null)
        {
            Undo.AddComponent<WorldMap>(gameMenu.gameObject);
            Debug.Log("Sahne güncellendi: Harita (M) eklendi.");
            changed = true;
        }

        if (!changed) return;
        var scene = player.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}
