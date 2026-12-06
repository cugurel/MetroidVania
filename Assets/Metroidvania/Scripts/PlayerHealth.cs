using System;
using System.Collections;
using UnityEngine;

// Maske canlar, hasar sonrası dokunulmazlık, ruh (soul) ve iyileşme (focus),
// dikenlere düşünce güvenli noktaya dönme, ölünce banka dönme.
[RequireComponent(typeof(PlayerMovement))]
public class PlayerHealth : MonoBehaviour
{
    [Header("Can (maske)")]
    public int maxMasks = 5;
    public float invincibleTime = 1f;
    public Vector2 knockback = new Vector2(8f, 8f);
    public float knockbackLock = 0.2f;

    [Header("Ruh (soul) ve iyileşme")]
    public int maxSoul = 99;
    public int soulPerHit = 11;
    public int focusCost = 33;
    [Tooltip("Oyuna dolu ruhla başla (büyüleri hemen deneyebilmek için)")]
    public bool startWithFullSoul = true;
    [Tooltip("Bir maske iyileştirmek için F'yi basılı tutma süresi")]
    public float focusTime = 0.9f;

    [Header("Ölüm")]
    [Tooltip("Ölünce bankta doğmadan önce geçen süre (ölüm animasyonu bu sürede oynar)")]
    public float deathTime = 2.4f;

    [Header("Vuruş hissi")]
    [Tooltip("Hasar alınca oyunun kısa süre donması")]
    public float hitStopTime = 0.12f;

    public int Masks { get; private set; }
    public int Soul { get; private set; }
    public bool IsFocusing { get; private set; }
    public bool IsInvincible => Time.time < invincibleUntil;

    // Arayüz bu olayları dinler
    public event Action OnChanged;
    public event Action<string> OnMessage;
    public event Action OnDied;
    public event Action OnRespawned;

    PlayerMovement movement;
    SpriteRenderer sr;
    Color baseColor = Color.white;
    Vector3 respawnPoint;
    float invincibleUntil;
    float shieldUntil; // görünmez koruma (dalış sırasında): düşman hasarı almaz, yanıp sönmez
    float focusTimer;
    bool isDead;
    bool hazardRespawning;

    void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        sr = GetComponent<SpriteRenderer>();
        if (sr != null && !sr.enabled) sr = null; // 3D model kullanılıyorsa sprite kapalıdır, ona dokunma
        if (sr != null) baseColor = sr.color;
        Masks = maxMasks;
        Soul = startWithFullSoul ? maxSoul : 0;
        respawnPoint = transform.position;
        movement.OnFellOut += HazardHit;
    }

    void Start()
    {
        // Kayıttan devam: yetenekleri geri ver, son oturulan bankta başla
        SaveGame.ApplyToPlayer(gameObject);
        Masks = maxMasks; // kayıttan fazladan maske gelmiş olabilir
        SaveData save = SaveGame.Current;
        if (save.hasBench)
        {
            respawnPoint = save.BenchPosition;
            movement.TeleportTo(respawnPoint);
            if (CameraFollow.Main != null) CameraFollow.Main.SnapToTarget();
        }
        Changed();
    }

    void OnDestroy()
    {
        if (movement != null) movement.OnFellOut -= HazardHit;
        Time.timeScale = 1f;
    }

    void Update()
    {
        HandleFocus();

        // Dokunulmazken yanıp sön
        if (sr != null)
            sr.enabled = !IsInvincible || Mathf.FloorToInt(Time.time * 20f) % 2 == 0;
    }

    // ---------- İyileşme (focus) ----------
    void HandleFocus()
    {
        bool wantsFocus = HKInput.FocusHeld && movement.IsGrounded && !isDead && !hazardRespawning
                          && Soul >= focusCost && Masks < maxMasks;

        if (!wantsFocus)
        {
            if (IsFocusing) StopFocus();
            return;
        }

        if (!IsFocusing)
        {
            IsFocusing = true;
            focusTimer = 0f;
            movement.Frozen = true;
        }

        focusTimer += Time.deltaTime;
        if (sr != null) sr.color = Color.Lerp(baseColor, new Color(0.6f, 0.9f, 1f), focusTimer / focusTime);

        if (focusTimer >= focusTime)
        {
            Soul -= focusCost;
            Masks++;
            focusTimer = 0f;
            SoundFX.Play(Sfx.Heal, 1f, 0f);
            Changed();
        }
    }

    void StopFocus()
    {
        IsFocusing = false;
        focusTimer = 0f;
        movement.Frozen = false;
        if (sr != null) sr.color = baseColor;
    }

    // ---------- Hasar ----------
    public void TakeDamage(int amount, Vector2 sourcePosition)
    {
        if (isDead || hazardRespawning || IsInvincible || Time.time < shieldUntil) return;
        if (movement.IsShadowDashing) return; // gölge atılışında düşmanlar içinden geçilir
        if (IsFocusing) StopFocus();

        Masks = Mathf.Max(0, Masks - amount);
        invincibleUntil = Time.time + invincibleTime;
        Changed();

        if (Masks <= 0)
        {
            StartCoroutine(DieRoutine());
            return;
        }

        float dir = Mathf.Sign(transform.position.x - sourcePosition.x);
        if (Mathf.Approximately(transform.position.x, sourcePosition.x)) dir = -movement.FacingDirection;
        movement.ApplyKnockback(new Vector2(dir * knockback.x, knockback.y), knockbackLock);
        SoundFX.Play(Sfx.Hurt);
        HitFeedback.HitStop(hitStopTime);
        HitFeedback.Shake(0.3f, 0.25f);
    }

    // Dikenlere değince veya haritadan düşünce
    public void HazardHit()
    {
        if (isDead || hazardRespawning) return;
        if (IsFocusing) StopFocus();

        if (!IsInvincible)
        {
            Masks = Mathf.Max(0, Masks - 1);
            invincibleUntil = Time.time + invincibleTime;
            Changed();
            SoundFX.Play(Sfx.Hurt);
        }

        if (Masks <= 0) StartCoroutine(DieRoutine());
        else StartCoroutine(HazardRespawnRoutine());
    }

    IEnumerator HazardRespawnRoutine()
    {
        hazardRespawning = true;
        movement.Frozen = true;
        movement.TeleportTo(movement.LastSafePosition);
        yield return new WaitForSeconds(0.3f);
        movement.Frozen = false;
        hazardRespawning = false;
    }

    IEnumerator DieRoutine()
    {
        isDead = true;
        movement.Frozen = true;
        if (OnDied != null) OnDied();
        SoundFX.Play(Sfx.Death, 1f, 0f);
        if (sr != null) sr.color = new Color(0.4f, 0.4f, 0.4f);
        yield return new WaitForSeconds(deathTime);

        Masks = maxMasks;
        Soul = 0;
        movement.TeleportTo(respawnPoint);
        if (sr != null) sr.color = baseColor;
        movement.Frozen = false;
        isDead = false;
        invincibleUntil = Time.time + 1f;
        Changed();
        if (OnRespawned != null) OnRespawned();
        ShowMessage("Son oturduğun bankta uyandın.");
    }

    // ---------- Diğer scriptlerin çağırdığı fonksiyonlar ----------
    public void AddSoul(int amount)
    {
        Soul = Mathf.Min(maxSoul, Soul + amount);
        Changed();
    }

    // Maske doldurur (Kan Bağı tılsımı)
    public void Heal(int amount)
    {
        if (isDead) return;
        Masks = Mathf.Min(maxMasks, Masks + amount);
        SoundFX.Play(Sfx.Heal, 0.7f, 0f);
        Changed();
    }

    // Maske parçası: en fazla can bir artar ve can dolar
    public void AddMaxMask()
    {
        maxMasks++;
        Masks = maxMasks;
        Changed();
    }

    // Yeterli ruh varsa harcar (büyüler için)
    public bool TrySpendSoul(int amount)
    {
        if (Soul < amount) return false;
        Soul -= amount;
        Changed();
        return true;
    }

    // Bu süre boyunca düşmanlardan hasar alma (dikenler yine acıtır)
    public void SetShield(float seconds)
    {
        shieldUntil = Time.time + seconds;
    }

    public void RestAtBench(Vector3 position)
    {
        respawnPoint = position;
        Masks = maxMasks;
        Changed();
        SoundFX.Play(Sfx.Bench, 1f, 0f);
        SaveGame.RecordBench(gameObject, position);
        ShowMessage("Dinlendin. Canın doldu, artık burada doğacaksın. Oyun kaydedildi.");
    }

    public void ShowMessage(string message)
    {
        if (OnMessage != null) OnMessage(message);
    }

    void Changed()
    {
        if (OnChanged != null) OnChanged();
    }
}
