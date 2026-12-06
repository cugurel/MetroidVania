using System;
using UnityEngine;

// Oyuncunun parası (akçe). Düşmanlar ölünce akçe düşürür, tüccardan alışveriş yapılır.
// Ölünce tüm para öldüğün yerde bir kesede kalır: geri dönüp keseye dokunursan geri alırsın.
// Kesesini almadan tekrar ölürsen eski kesedeki para kaybolur.
[RequireComponent(typeof(PlayerHealth))]
public class PlayerWallet : MonoBehaviour
{
    public static PlayerWallet Instance { get; private set; }

    public int Money { get; private set; }
    public event Action OnChanged;

    PlayerHealth health;
    PlayerMovement movement;
    LostMoneyCache cache;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
    }

    void Awake()
    {
        Instance = this;
        health = GetComponent<PlayerHealth>();
        movement = GetComponent<PlayerMovement>();
        health.OnDied += HandleDied;
    }

    void Start()
    {
        SaveData save = SaveGame.Current;
        Money = Mathf.Max(0, save.money);
        if (save.hasLostMoney && save.lostMoney > 0)
            cache = LostMoneyCache.Spawn(new Vector3(save.lostX, save.lostY, 0f), save.lostMoney);
        Changed();
    }

    void OnDestroy()
    {
        if (health != null) health.OnDied -= HandleDied;
        if (Instance == this) Instance = null;
    }

    public void Add(int amount)
    {
        if (amount <= 0) return;
        Money += amount;
        Changed();
    }

    // Yeterli para varsa harcar ve kaydeder
    public bool TrySpend(int amount)
    {
        if (Money < amount) return false;
        Money -= amount;
        SaveGame.Current.money = Money;
        SaveGame.Save();
        Changed();
        return true;
    }

    // Ölünce: para son güvenli noktada keseye konur (eski kese varsa kaybolur)
    void HandleDied()
    {
        if (cache != null) Destroy(cache.gameObject);
        cache = null;

        SaveData save = SaveGame.Current;
        if (Money > 0)
        {
            Vector3 p = movement != null ? movement.LastSafePosition : transform.position;
            save.hasLostMoney = true;
            save.lostMoney = Money;
            save.lostX = p.x;
            save.lostY = p.y;
            cache = LostMoneyCache.Spawn(p, Money);
        }
        else
        {
            save.hasLostMoney = false;
            save.lostMoney = 0;
        }
        Money = 0;
        save.money = 0;
        SaveGame.Save();
        Changed();
    }

    // Kese geri alındı
    public void RecoverCache(LostMoneyCache recovered)
    {
        if (recovered == cache) cache = null;
        Money += recovered.amount;
        SaveData save = SaveGame.Current;
        save.hasLostMoney = false;
        save.lostMoney = 0;
        save.money = Money;
        SaveGame.Save();
        Changed();
        health.ShowMessage("Kaybettiğin " + recovered.amount + " akçeyi geri aldın.");
    }

    void Changed()
    {
        if (OnChanged != null) OnChanged();
    }
}
