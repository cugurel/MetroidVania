using System.Collections.Generic;
using UnityEngine;

// Tılsımlar: bankta takılıp çıkarılan pasif güçler. Her tılsım çentik harcar; toplam çentik sınırlıdır,
// bu yüzden oyuncu hangilerini birlikte takacağını seçerek kendi oynayış tarzını kurar.
// Tılsımlar tüccardan alınır. Alınanlar ve takılanlar kayda geçer.
public enum Charm
{
    LongBlade,      // Uzun Kılıç
    SoulCatcher,    // Ruh Avcısı
    Lifeblood,      // Kan Bağı
    SwiftStep,      // Rüzgâr Adımı
    SpellMaster,    // Büyü Ustası
    StoneShell,     // Taş Kabuk
    GoldMagnet,     // Altın Çekim
    DeepFocus,      // Derin Odak (sadece dünyada bulunur)
    StormFeather    // Fırtına Tüyü (sadece dünyada bulunur)
}

public class CharmInfo
{
    public Charm charm;
    public string name;
    public string description;
    public int notches;
    public int price;          // -1 = tüccar satmaz, dünyada gizli bir yerde bulunur
    public bool Sold => price >= 0;
}

public class PlayerCharms : MonoBehaviour
{
    public const int StartingNotches = 3;
    public const int MaxNotches = 5;

    [Header("Etkiler")]
    public float longBladeScale = 1.35f;
    public int soulCatcherBonus = 6;
    [Tooltip("Kan Bağı: bu kadar düşman vuruşunda bir maske iyileşir")]
    public int lifebloodHits = 8;
    public float swiftStepScale = 1.2f;
    public int spellMasterBonus = 1;
    public float stoneShellExtraTime = 0.6f;
    public float goldMagnetScale = 1.5f;
    public float deepFocusScale = 0.55f;
    public float stormFeatherScale = 0.5f;

    public static PlayerCharms Instance { get; private set; }

    // Altın Çekim takılıysa düşmanlar daha çok akçe düşürür ve akçeler uzaktan çekilir
    public static float MoneyMultiplier => Instance != null && Instance.IsEquipped(Charm.GoldMagnet) ? Instance.goldMagnetScale : 1f;
    public static float MagnetMultiplier => Instance != null && Instance.IsEquipped(Charm.GoldMagnet) ? 2f : 1f;

    public static readonly CharmInfo[] All =
    {
        new CharmInfo { charm = Charm.SoulCatcher, name = "Ruh Avcısı", notches = 1, price = 80,
            description = "Düşmana her vuruşta daha çok ruh toplarsın. Büyüler daha çabuk dolar." },
        new CharmInfo { charm = Charm.GoldMagnet, name = "Altın Çekim", notches = 1, price = 60,
            description = "Düşmanlar %50 daha fazla akçe düşürür, akçeler sana uzaktan uçar." },
        new CharmInfo { charm = Charm.SwiftStep, name = "Rüzgâr Adımı", notches = 1, price = 120,
            description = "Daha hızlı koşarsın." },
        new CharmInfo { charm = Charm.StoneShell, name = "Taş Kabuk", notches = 1, price = 140,
            description = "Hasar aldıktan sonra daha uzun süre dokunulmaz kalırsın." },
        new CharmInfo { charm = Charm.LongBlade, name = "Uzun Kılıç", notches = 2, price = 220,
            description = "Kılıcının menzili ve vuruş alanı büyür. Düşmanlara daha uzaktan vurursun." },
        new CharmInfo { charm = Charm.Lifeblood, name = "Kan Bağı", notches = 2, price = 300,
            description = "Düşmanlara vurdukça can kazanırsın: her " + 8 + " vuruşta bir maske dolar." },
        new CharmInfo { charm = Charm.SpellMaster, name = "Büyü Ustası", notches = 2, price = 260,
            description = "Tüm büyülerin ve güçlü kesiğin daha fazla hasar verir." },
        new CharmInfo { charm = Charm.DeepFocus, name = "Derin Odak", notches = 1, price = -1,
            description = "F ile iyileşmen neredeyse iki kat hızlanır." },
        new CharmInfo { charm = Charm.StormFeather, name = "Fırtına Tüyü", notches = 1, price = -1,
            description = "Dash ve gölge atılışı yarı sürede yeniden hazır olur." },
    };

    public static CharmInfo Info(Charm charm)
    {
        foreach (CharmInfo info in All) if (info.charm == charm) return info;
        return null;
    }

    public int Notches => Mathf.Clamp(SaveGame.Current.charmNotches > 0 ? SaveGame.Current.charmNotches : StartingNotches,
                                      StartingNotches, MaxNotches);
    public int UsedNotches
    {
        get
        {
            int used = 0;
            foreach (string id in SaveGame.Current.equippedCharms)
                if (System.Enum.TryParse(id, out Charm c)) used += Info(c).notches;
            return used;
        }
    }

    PlayerCombat combat;
    PlayerHealth health;
    PlayerMovement movement;
    PlayerSpells spells;
    bool captured;
    int lifebloodCounter;

    // Tılsımsız (temel) değerler
    Vector2 baseSideSize, baseVerticalSize;
    float baseSideReach, baseVerticalReach;
    int baseSoulPerHit;
    float baseInvincibleTime;
    float baseMoveSpeed;
    float baseFocusTime;
    float baseDashCooldown, baseShadowCooldown;
    int baseFireball, baseShriek, baseDive, baseBeam;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
    }

    void Awake()
    {
        Instance = this;
        combat = GetComponent<PlayerCombat>();
        health = GetComponent<PlayerHealth>();
        movement = GetComponent<PlayerMovement>();
        if (combat != null) combat.OnEnemyHit += HandleEnemyHit;
    }

    void Start()
    {
        spells = GetComponent<PlayerSpells>();
        CaptureBase();
        ApplyEffects();
    }

    void OnDestroy()
    {
        if (combat != null) combat.OnEnemyHit -= HandleEnemyHit;
        if (Instance == this) Instance = null;
    }

    void CaptureBase()
    {
        if (captured) return;
        captured = true;
        if (combat != null)
        {
            baseSideSize = combat.sideSize;
            baseVerticalSize = combat.verticalSize;
            baseSideReach = combat.sideReach;
            baseVerticalReach = combat.verticalReach;
        }
        if (health != null)
        {
            baseSoulPerHit = health.soulPerHit;
            baseInvincibleTime = health.invincibleTime;
            baseFocusTime = health.focusTime;
        }
        if (movement != null)
        {
            baseMoveSpeed = movement.moveSpeed;
            baseDashCooldown = movement.dashCooldown;
            baseShadowCooldown = movement.shadowDashCooldown;
        }
        if (spells != null)
        {
            baseFireball = spells.fireballDamage;
            baseShriek = spells.shriekDamage;
            baseDive = spells.diveDamage;
            baseBeam = spells.beamDamage;
        }
    }

    public bool Owns(Charm charm) => SaveGame.Current.ownedCharms.Contains(charm.ToString());
    public bool IsEquipped(Charm charm) => SaveGame.Current.equippedCharms.Contains(charm.ToString());

    public void Give(Charm charm)
    {
        if (Owns(charm)) return;
        SaveGame.Current.ownedCharms.Add(charm.ToString());
        SaveGame.Save();
    }

    public void AddNotch()
    {
        SaveGame.Current.charmNotches = Mathf.Min(MaxNotches, Notches + 1);
        SaveGame.Save();
    }

    // Takılıysa çıkarır, değilse (çentik yetiyorsa) takar. Başarılıysa true.
    public bool Toggle(Charm charm)
    {
        List<string> equipped = SaveGame.Current.equippedCharms;
        string id = charm.ToString();
        if (equipped.Contains(id))
        {
            equipped.Remove(id);
        }
        else
        {
            if (!Owns(charm) || UsedNotches + Info(charm).notches > Notches) return false;
            equipped.Add(id);
        }
        SaveGame.Save();
        ApplyEffects();
        return true;
    }

    // Takılı tılsımlara göre oyuncunun değerlerini ayarlar
    public void ApplyEffects()
    {
        CaptureBase();
        float blade = IsEquipped(Charm.LongBlade) ? longBladeScale : 1f;
        if (combat != null)
        {
            combat.sideSize = new Vector2(baseSideSize.x * blade, baseSideSize.y * Mathf.Lerp(1f, blade, 0.5f));
            combat.verticalSize = new Vector2(baseVerticalSize.x * Mathf.Lerp(1f, blade, 0.5f), baseVerticalSize.y * blade);
            combat.sideReach = baseSideReach * Mathf.Lerp(1f, blade, 0.7f);
            combat.verticalReach = baseVerticalReach * Mathf.Lerp(1f, blade, 0.7f);
        }
        if (health != null)
        {
            health.soulPerHit = baseSoulPerHit + (IsEquipped(Charm.SoulCatcher) ? soulCatcherBonus : 0);
            health.invincibleTime = baseInvincibleTime + (IsEquipped(Charm.StoneShell) ? stoneShellExtraTime : 0f);
            health.focusTime = baseFocusTime * (IsEquipped(Charm.DeepFocus) ? deepFocusScale : 1f);
        }
        if (movement != null)
        {
            movement.moveSpeed = baseMoveSpeed * (IsEquipped(Charm.SwiftStep) ? swiftStepScale : 1f);
            float feather = IsEquipped(Charm.StormFeather) ? stormFeatherScale : 1f;
            movement.dashCooldown = baseDashCooldown * feather;
            movement.shadowDashCooldown = baseShadowCooldown * feather;
        }
        if (spells != null)
        {
            int bonus = IsEquipped(Charm.SpellMaster) ? spellMasterBonus : 0;
            spells.fireballDamage = baseFireball + bonus;
            spells.shriekDamage = baseShriek + bonus;
            spells.diveDamage = baseDive + bonus;
            spells.beamDamage = baseBeam + bonus;
        }
    }

    // Kan Bağı: belli sayıda vuruşta bir maske iyileştir
    void HandleEnemyHit()
    {
        if (!IsEquipped(Charm.Lifeblood) || health == null) return;
        lifebloodCounter++;
        if (lifebloodCounter < lifebloodHits) return;
        lifebloodCounter = 0;
        if (health.Masks >= health.maxMasks) return;
        health.Heal(1);
        HitFeedback.Sparks(transform.position, Vector2.up, 10, new Color(1f, 0.4f, 0.45f), 5f, 90f, 0.3f);
    }

    // Bankta açılan tılsım menüsü
    public void OpenCharmMenu()
    {
        GameMenu.ShowChoices("TILSIMLAR",
            () => "Çentik: " + UsedNotches + " / " + Notches,
            BuildCharmChoices,
            "↑ ↓ seç     Enter tak / çıkar     Esc kalk");
    }

    List<MenuChoice> BuildCharmChoices()
    {
        var list = new List<MenuChoice>();
        foreach (CharmInfo info in All)
        {
            if (!Owns(info.charm)) continue;
            CharmInfo c = info;
            bool on = IsEquipped(c.charm);
            bool fits = on || UsedNotches + c.notches <= Notches;
            list.Add(new MenuChoice
            {
                label = (on ? "[TAKILI]  " : "") + c.name + "   (" + c.notches + " çentik)",
                detail = c.description + (fits ? "" : "\nYeterli çentik yok: önce başka bir tılsımı çıkar."),
                dim = !fits,
                submit = () =>
                {
                    if (Toggle(c.charm)) SoundFX.Play(Sfx.Equip, 1f, 0f);
                    else SoundFX.Play(Sfx.Clink, 0.6f, 0f);
                }
            });
        }
        return list;
    }

    public bool HasAnyCharm => SaveGame.Current.ownedCharms.Count > 0;
}
