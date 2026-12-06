using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Oyunun kaydı: son oturulan bank, açılan yetenekler, toplanan eşyalar, yenilen boss.
// Banka oturunca, yetenek alınca ve boss yenilince otomatik kaydedilir.
// Dosya: Application.persistentDataPath/save.json
[System.Serializable]
public class SaveData
{
    public bool hasBench;
    public float benchX;
    public float benchY;

    public bool canDash;
    public bool canWallJump;
    public bool canDoubleJump;
    public bool canShadowDash;
    public int swordDamage = 1;
    public int maxMasks;

    public bool bossDefeated;
    public List<string> collected = new List<string>();

    // Para (akçe) ve ölünce yerde kalan kese
    public int money;
    public bool hasLostMoney;
    public int lostMoney;
    public float lostX;
    public float lostY;

    // Tılsımlar
    public List<string> ownedCharms = new List<string>();
    public List<string> equippedCharms = new List<string>();
    public int charmNotches;

    // Haritada açılmış odalar
    public List<int> mapRooms = new List<int>();

    public Vector3 BenchPosition => new Vector3(benchX, benchY, 0f);
}

public static class SaveGame
{
    static SaveData current;

    static string FilePath => Path.Combine(Application.persistentDataPath, "save.json");

    public static bool Exists => File.Exists(FilePath);

    // Diskteki kayıt (yoksa boş kayıt). Sahne her yüklendiğinde buradan okunur.
    public static SaveData Current
    {
        get
        {
            if (current == null) current = Load();
            return current;
        }
    }

    // Domain reload kapalıyken eski oyunun kaydı bellekte kalmasın
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        current = null;
    }

    static SaveData Load()
    {
        try
        {
            if (Exists)
            {
                SaveData d = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath)) ?? new SaveData();
                // Eski kayıtlarda olmayan listeler
                if (d.collected == null) d.collected = new List<string>();
                if (d.ownedCharms == null) d.ownedCharms = new List<string>();
                if (d.equippedCharms == null) d.equippedCharms = new List<string>();
                if (d.mapRooms == null) d.mapRooms = new List<int>();
                return d;
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Kayıt okunamadı, yeni oyun başlıyor: " + e.Message);
        }
        return new SaveData();
    }

    public static void Save()
    {
        try
        {
            File.WriteAllText(FilePath, JsonUtility.ToJson(Current, true));
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Kayıt yazılamadı: " + e.Message);
        }
    }

    public static void Delete()
    {
        try
        {
            if (Exists) File.Delete(FilePath);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Kayıt silinemedi: " + e.Message);
        }
        current = new SaveData();
    }

    // Oyuncunun şu anki yeteneklerini kayda yazar (diske yazmaz)
    public static void CapturePlayer(GameObject player)
    {
        SaveData d = Current;
        PlayerMovement movement = player.GetComponent<PlayerMovement>();
        if (movement != null)
        {
            d.canDash = movement.canDash;
            d.canWallJump = movement.canWallJump;
            d.canDoubleJump = movement.canDoubleJump;
            d.canShadowDash = movement.canShadowDash;
        }
        PlayerCombat combat = player.GetComponent<PlayerCombat>();
        if (combat != null) d.swordDamage = combat.damage;
        PlayerHealth health = player.GetComponent<PlayerHealth>();
        if (health != null) d.maxMasks = health.maxMasks;
        PlayerWallet wallet = player.GetComponent<PlayerWallet>();
        if (wallet != null) d.money = wallet.Money;
    }

    // Kayıttaki yetenekleri oyuncuya geri verir
    public static void ApplyToPlayer(GameObject player)
    {
        SaveData d = Current;
        PlayerMovement movement = player.GetComponent<PlayerMovement>();
        if (movement != null)
        {
            movement.canDash |= d.canDash;
            movement.canWallJump |= d.canWallJump;
            movement.canDoubleJump |= d.canDoubleJump;
            movement.canShadowDash |= d.canShadowDash;
        }
        PlayerCombat combat = player.GetComponent<PlayerCombat>();
        if (combat != null) combat.damage = Mathf.Max(combat.damage, d.swordDamage);
        PlayerHealth health = player.GetComponent<PlayerHealth>();
        if (health != null) health.maxMasks = Mathf.Max(health.maxMasks, d.maxMasks);
    }

    public static void RecordBench(GameObject player, Vector3 position)
    {
        Current.hasBench = true;
        Current.benchX = position.x;
        Current.benchY = position.y;
        CapturePlayer(player);
        Save();
    }

    public static void RecordPickup(GameObject player, string id)
    {
        if (!Current.collected.Contains(id)) Current.collected.Add(id);
        CapturePlayer(player);
        Save();
    }

    // Oyuncuya bağlı olmayan kalıcı olaylar (kırılan duvar, oyunun bitmesi...)
    public static void RecordFlag(string id)
    {
        if (!Current.collected.Contains(id)) Current.collected.Add(id);
        Save();
    }

    public static bool IsCollected(string id)
    {
        return Current.collected.Contains(id);
    }

    // id boş = ilk boss (Kabuk Muhafız). Diğer boss'lar "Boss_<id>" olarak kaydedilir.
    public static bool IsBossDefeated(string id)
    {
        return string.IsNullOrEmpty(id) || id == "Guardian" ? Current.bossDefeated : IsCollected("Boss_" + id);
    }

    public static void RecordBossDefeated(string id = null)
    {
        if (string.IsNullOrEmpty(id)) Current.bossDefeated = true;
        else if (!Current.collected.Contains("Boss_" + id)) Current.collected.Add("Boss_" + id);
        Save();
    }
}
