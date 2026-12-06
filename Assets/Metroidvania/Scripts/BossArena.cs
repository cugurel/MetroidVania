using System.Collections;
using UnityEngine;

// Boss odası: oyuncu girince kapı kapanır, boss uyanır ve ekranın üstünde can barı çıkar.
// Oyuncu ölürse boss sıfırlanır ve kapı açılır (bankta uyanıp tekrar deneyebilirsin).
// Boss ölünce kapı açılır ve ödül belirir.
[RequireComponent(typeof(Collider2D))]
public class BossArena : MonoBehaviour
{
    public BossBase boss;
    [Tooltip("Dövüş sırasında girişi kapatan duvar (oyun başında gizlenir)")]
    public GameObject gate;
    [Tooltip("Boss yenilene kadar sonraki bölgeye geçişi kapatan duvar")]
    public GameObject exitGate;
    [Tooltip("Boss ölünce ortaya çıkan ödül (oyun başında gizlenir)")]
    public GameObject reward;
    [TextArea] public string victoryMessage = "KABUK MUHAFIZ yenildi! Kalıntılarının arasında bir şey parlıyor...";

    [HideInInspector] public int levelWidthBeforeArena; // kurulum menüsü tekrar çalışınca haritayı geri kırpmak için

    bool fighting;
    bool defeated;
    PlayerHealth player;
    BossHealthBar bar;

    void Start()
    {
        if (gate != null) gate.SetActive(false);
        if (reward != null) reward.SetActive(false);
        bool beaten = boss != null ? SaveGame.IsBossDefeated(boss.bossId) : SaveGame.Current.bossDefeated;
        if (exitGate != null) exitGate.SetActive(!beaten);
        if (boss != null) boss.OnDefeated += HandleVictory;

        // Kayıtta boss zaten yenilmişse: boss yok, ödül alınmadıysa yerinde duruyor
        if (beaten)
        {
            defeated = true;
            if (boss != null) boss.gameObject.SetActive(false);
            if (reward != null) reward.SetActive(true);
        }
    }

    void OnDestroy()
    {
        if (boss != null) boss.OnDefeated -= HandleVictory;
        if (player != null) player.OnDied -= HandlePlayerDied;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (fighting || defeated || boss == null) return;
        PlayerHealth p = other.GetComponent<PlayerHealth>();
        if (p == null) return;

        fighting = true;
        player = p;
        player.OnDied += HandlePlayerDied;
        SetGate(true);
        bar = BossHealthBar.Create(boss);
        boss.Wake();
    }

    void HandlePlayerDied()
    {
        EndFight();
        StartCoroutine(ResetAfterDeath());
    }

    IEnumerator ResetAfterDeath()
    {
        yield return new WaitForSeconds(player != null ? player.deathTime : 0.8f); // oyuncu banka ışınlanana kadar
        boss.ResetBoss();
        if (gate != null) gate.SetActive(false);
    }

    void HandleVictory()
    {
        defeated = true;
        EndFight();
        SetGate(false);
        SaveGame.RecordBossDefeated(boss.bossId);
        if (exitGate != null) exitGate.SetActive(false);
        GameMenu.ShowTitleCard(boss.displayName, "YENİLDİ");
        if (reward != null) reward.SetActive(true);
        if (player != null) player.ShowMessage(victoryMessage);
    }

    void EndFight()
    {
        fighting = false;
        if (player != null) player.OnDied -= HandlePlayerDied;
        if (bar != null) bar.Hide();
        bar = null;
    }

    void SetGate(bool closed)
    {
        if (gate == null) return;
        gate.SetActive(closed);
        SoundFX.Play(Sfx.BossSlam, 0.6f);
        HitFeedback.Shake(0.2f, 0.25f);
    }
}
