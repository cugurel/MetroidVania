using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Uzaktan ve alan saldırıları. Büyüler ruh (soul) harcar: düşmana kılıçla vurarak ruh toplarsın.
//  L                 : Ruh Ateşi   — ileri uçan, düşmanları delip geçen ateş topu
//  W + L             : Ruh Çığlığı — tependeki alanda patlama
//  S + L (havadayken): Ruh Dalışı  — yere çakıl, inince iki yana şok dalgası (inerken hasar almazsın)
//  J basılı tut, bırak: Güçlü Kesik — dolunca bırak, ileri uçan kılıç dalgası (ruh harcamaz)
[RequireComponent(typeof(PlayerMovement), typeof(PlayerHealth), typeof(PlayerCombat))]
public class PlayerSpells : MonoBehaviour
{
    [Header("Ruh Ateşi (L)")]
    public bool canFireball = true;
    [Tooltip("Dolu ruh 99: 19 maliyetle 5 ateş topu atılır")]
    public int fireballCost = 19;
    public int fireballDamage = 2;
    public float fireballSpeed = 18f;
    public float fireballRange = 18f;

    [Header("Ruh Çığlığı (W + L)")]
    public bool canShriek = true;
    public int shriekCost = 33;
    public int shriekDamage = 2;
    public Vector2 shriekSize = new Vector2(3f, 5f);

    [Header("Ruh Dalışı (havada S + L)")]
    public bool canDive = true;
    public int diveCost = 33;
    public int diveDamage = 3;
    public float diveSpeed = 30f;
    public Vector2 diveBlastSize = new Vector2(6f, 2f);

    [Header("Güçlü Kesik (J basılı tut)")]
    public bool canChargedSlash = true;
    [Tooltip("Normal saldırıdan sonra şarjın başlaması için J'yi basılı tutma süresi")]
    public float chargeStartDelay = 0.25f;
    [Tooltip("Şarjın dolma süresi")]
    public float chargeTime = 0.45f;
    public int beamDamage = 3;
    public float beamSpeed = 16f;
    public float beamRange = 9f;

    [Header("Genel")]
    public float castCooldown = 0.3f;
    public Color spellColor = new Color(0.65f, 0.85f, 1f);

    PlayerMovement movement;
    PlayerHealth health;
    PlayerCombat combat;
    PlayerModel3D model;
    float nextCastTime;
    float nextNoSoulMessageTime;
    float holdTime;
    bool charged;

    Vector2 Chest => (Vector2)transform.position + Vector2.up * 0.2f;

    void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        health = GetComponent<PlayerHealth>();
        combat = GetComponent<PlayerCombat>();
        model = GetComponent<PlayerModel3D>();
        movement.OnDiveLanded += HandleDiveLanded;
    }

    void OnDestroy()
    {
        if (movement != null) movement.OnDiveLanded -= HandleDiveLanded;
    }

    void Update()
    {
        bool busy = movement.Frozen || movement.IsDashing || movement.IsDiving;
        UpdateCharge(busy);

        if (busy || Time.time < nextCastTime || !HKInput.SpellPressed) return;

        float y = HKInput.MoveY;
        if (y > 0.5f && canShriek) TryCast(shriekCost, Shriek);
        else if (y < -0.5f && !movement.IsGrounded && canDive) TryCast(diveCost, Dive);
        else if (canFireball) TryCast(fireballCost, Fireball);
    }

    void TryCast(int cost, System.Action spell)
    {
        if (!health.TrySpendSoul(cost))
        {
            SoundFX.Play(Sfx.Land, 0.6f); // ruh yetmedi: boğuk tık
            if (Time.time >= nextNoSoulMessageTime)
            {
                nextNoSoulMessageTime = Time.time + 4f;
                health.ShowMessage("Ruh yetmiyor! Düşmanlara kılıçla vurarak ruh topla (sol üstteki küre).");
            }
            return;
        }
        nextCastTime = Time.time + castCooldown;
        CancelCharge();
        if (model != null) model.PlayCast();
        spell();
    }

    // ---------- Büyüler ----------

    void Fireball()
    {
        int f = movement.FacingDirection;
        PlayerProjectile.Spawn(Chest + new Vector2(f * 0.7f, 0f), new Vector2(f, 0f), fireballSpeed, fireballRange,
                               fireballDamage, null, spellColor, new Vector2(0.9f, 0.5f), combat.enemyKnockback);
        SoundFX.Play(Sfx.Fireball);
        HitFeedback.Shake(0.1f, 0.1f);
        HitFeedback.Sparks(Chest + new Vector2(f * 0.7f, 0f), new Vector2(-f, 0f), 6, spellColor, 6f, 40f);
        movement.Recoil(-f * 6f, 0.12f);
    }

    void Shriek()
    {
        Vector2 center = (Vector2)transform.position + Vector2.up * (shriekSize.y * 0.5f + 0.3f);
        HitArea(center, shriekSize, shriekDamage, false);
        SpellFlash.Spawn(center, shriekSize, spellColor, 0.3f);
        HitFeedback.Sparks(center + Vector2.down * shriekSize.y * 0.4f, Vector2.up, 20, spellColor, 14f, 25f, 0.3f);
        SoundFX.Play(Sfx.Shriek);
        HitFeedback.Shake(0.25f, 0.3f);
    }

    void Dive()
    {
        health.SetShield(1.5f);
        movement.StartDive(diveSpeed);
        SoundFX.Play(Sfx.Dash);
        HitFeedback.Sparks(Chest, Vector2.up, 8, spellColor, 6f, 40f);
    }

    void HandleDiveLanded()
    {
        health.SetShield(0.3f); // inişten kısa süre sonra koruma biter

        Vector2 feet = (Vector2)transform.position + Vector2.down * 0.7f;
        Vector2 center = feet + Vector2.up * diveBlastSize.y * 0.5f;
        HitArea(center, diveBlastSize, diveDamage, true);
        SpellFlash.Spawn(center, diveBlastSize, spellColor, 0.25f);
        HitFeedback.Sparks(feet, new Vector2(-1f, 0.3f), 12, spellColor, 12f, 25f, 0.3f);
        HitFeedback.Sparks(feet, new Vector2(1f, 0.3f), 12, spellColor, 12f, 25f, 0.3f);
        SoundFX.Play(Sfx.BossSlam);
        HitFeedback.HitStop(0.06f);
        HitFeedback.Shake(0.4f, 0.3f);
    }

    // Alandaki tüm düşmanlara vur. sideways: geri itme yönü oyuncudan dışa doğru, değilse yukarı.
    void HitArea(Vector2 center, Vector2 size, int damage, bool sideways)
    {
        bool hitAny = false;
        foreach (Collider2D c in Physics2D.OverlapBoxAll(center, size, 0f))
        {
            Vector2 dir = sideways ? new Vector2(Mathf.Sign(c.bounds.center.x - transform.position.x), 0f) : Vector2.up;

            BreakableWall wall = c.GetComponent<BreakableWall>();
            if (wall != null)
            {
                wall.Hit(c.ClosestPoint(center), dir);
                continue;
            }

            EnemyHealth enemy = c.GetComponentInParent<EnemyHealth>();
            if (enemy == null || enemy.IsDead) continue;
            if (!enemy.TakeHit(damage, dir * combat.enemyKnockback)) continue;
            HitFeedback.Sparks(c.ClosestPoint(center), dir, enemy.IsDead ? 14 : 8, Color.white);
            hitAny = true;
        }
        if (hitAny)
        {
            SoundFX.Play(Sfx.Hit);
            HitFeedback.HitStop(0.05f);
        }
    }

    // ---------- Güçlü Kesik ----------

    void UpdateCharge(bool busy)
    {
        if (!canChargedSlash) return;

        if (HKInput.AttackHeld && !busy)
        {
            holdTime += Time.deltaTime;
            if (holdTime < chargeStartDelay) return;

            if (!charged)
            {
                // Enerji etrafından içeri toplanır
                if (Random.value < 30f * Time.deltaTime)
                {
                    Vector2 offset = Random.insideUnitCircle.normalized * 1.3f;
                    HitFeedback.Sparks(Chest + offset, -offset, 1, spellColor, 5f, 5f, 0.15f);
                }
                if (holdTime - chargeStartDelay >= chargeTime)
                {
                    charged = true;
                    SoundFX.Play(Sfx.ChargeReady, 1f, 0f);
                    HitFeedback.Sparks(Chest, Vector2.up, 14, Color.white, 6f, 180f, 0.2f);
                }
            }
            else if (Random.value < 12f * Time.deltaTime)
            {
                // Dolu: üstünden parıltı yükselir
                HitFeedback.Sparks(Chest + Random.insideUnitCircle * 0.5f, Vector2.up, 1, Color.white, 3f, 20f, 0.12f);
            }
            return;
        }

        if (charged && !busy) ReleaseBeam();
        CancelCharge();
    }

    void CancelCharge()
    {
        holdTime = 0f;
        charged = false;
    }

    void ReleaseBeam()
    {
        int f = movement.FacingDirection;
        Sprite sprite = combat.slash != null ? combat.slash.sprite : null;
        PlayerProjectile.Spawn(Chest + new Vector2(f * 1f, 0f), new Vector2(f, 0f), beamSpeed, beamRange,
                               beamDamage, sprite, new Color(0.9f, 0.95f, 1f), new Vector2(1.6f, 1.9f), combat.enemyKnockback);
        if (model != null) model.PlayCast();
        SoundFX.Play(Sfx.Beam);
        HitFeedback.Shake(0.12f, 0.12f);
        movement.Recoil(-f * 4f, 0.08f);
    }
}

// Oyuncunun fırlattığı mermi (ruh ateşi, kılıç dalgası): düz gider, düşmanları delip geçer
// (her birine bir kez vurur), duvara çarpınca veya menzili bitince söner.
public class PlayerProjectile : MonoBehaviour
{
    Vector2 velocity;
    float distanceLeft;
    float knockback;
    int damage;
    float age;
    Color color;
    Vector3 baseScale;
    SpriteRenderer sr;
    Collider2D box;
    ContactFilter2D solidFilter;
    readonly RaycastHit2D[] hits = new RaycastHit2D[4];
    readonly List<Collider2D> overlaps = new List<Collider2D>();
    readonly HashSet<EnemyHealth> alreadyHit = new HashSet<EnemyHealth>();

    // sprite boşsa düz bir parıltı kullanılır. scale: objenin ölçeği (beyaz kare için doğrudan boyut).
    public static PlayerProjectile Spawn(Vector2 position, Vector2 direction, float speed, float range, int damage,
                                         Sprite sprite, Color color, Vector2 scale, float knockback)
    {
        var go = new GameObject("PlayerProjectile");
        go.transform.position = new Vector3(position.x, position.y, 0f);
        go.transform.rotation = Quaternion.Euler(0f, 0f, direction.x < 0f ? 180f : 0f);

        var p = go.AddComponent<PlayerProjectile>();
        p.velocity = direction.normalized * speed;
        p.distanceLeft = range;
        p.damage = damage;
        p.knockback = knockback;
        p.color = color;
        p.baseScale = new Vector3(scale.x, scale.y, 1f);
        p.solidFilter = new ContactFilter2D { useTriggers = false };

        p.sr = go.AddComponent<SpriteRenderer>();
        p.sr.sprite = sprite != null ? sprite : HitFeedback.WhiteSprite;
        p.sr.color = color;
        p.sr.sortingOrder = 7;
        if (HitFeedback.SparkMaterial != null) p.sr.sharedMaterial = HitFeedback.SparkMaterial;

        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        var collider = go.AddComponent<BoxCollider2D>(); // sprite boyutunu otomatik alır
        collider.isTrigger = true;
        p.box = collider;

        // Gece sahnesinde etrafını aydınlatsın (ölçekten bağımsız)
        var glow = new GameObject("Glow");
        glow.transform.SetParent(go.transform, false);
        glow.transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f);
        var light = glow.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.color = color;
        light.intensity = 1f;
        light.pointLightOuterRadius = 3.5f;

        go.transform.localScale = p.baseScale;
        return p;
    }

    void Update()
    {
        age += Time.deltaTime;
        float step = velocity.magnitude * Time.deltaTime;
        Vector2 dir = velocity.normalized;

        // Duvar / kapı (rigidbody'si olmayan katı collider)
        int count = Physics2D.Raycast(transform.position, dir, solidFilter, hits, box.bounds.extents.x + step);
        for (int i = 0; i < count; i++)
        {
            if (hits[i].collider.attachedRigidbody == null)
            {
                BreakableWall wall = hits[i].collider.GetComponent<BreakableWall>();
                if (wall != null) wall.Hit(hits[i].point, dir);
                HitFeedback.Sparks(hits[i].point, -dir, 8, color, 7f, 60f);
                Destroy(gameObject);
                return;
            }
        }

        transform.position += (Vector3)(dir * step);
        distanceLeft -= step;
        if (distanceLeft <= 0f)
        {
            HitFeedback.Sparks(transform.position, dir, 5, color, 4f, 60f, 0.15f);
            Destroy(gameObject);
            return;
        }

        HitEnemies(dir);

        // Titreşerek ilerler, arkasında iz bırakır, menzilin son 1.5 biriminde söner
        float fade = Mathf.Clamp01(distanceLeft / 1.5f);
        float pulse = 1f + 0.1f * Mathf.Sin(age * 45f);
        transform.localScale = new Vector3(baseScale.x * pulse, baseScale.y * pulse * (0.4f + 0.6f * fade), 1f);
        sr.color = new Color(color.r, color.g, color.b, color.a * fade);
        if (Random.value < 40f * Time.deltaTime)
            HitFeedback.Sparks((Vector2)transform.position - dir * box.bounds.extents.x, -dir, 1, color, 3f, 25f, 0.15f);
    }

    // Kinematic–kinematic tetikleyiciler birbirini görmediği için düşmanları her kare elle ara
    void HitEnemies(Vector2 dir)
    {
        Bounds b = box.bounds;
        overlaps.Clear();
        Physics2D.OverlapBox(b.center, b.size, 0f, new ContactFilter2D { useTriggers = true }, overlaps);
        bool hitAny = false;
        foreach (Collider2D c in overlaps)
        {
            EnemyHealth enemy = c.GetComponentInParent<EnemyHealth>();
            if (enemy == null || enemy.IsDead || alreadyHit.Contains(enemy)) continue;
            alreadyHit.Add(enemy);
            if (!enemy.TakeHit(damage, dir * knockback))
            {
                // Kalkana çarptı: mermi söner
                Destroy(gameObject);
                return;
            }
            HitFeedback.Sparks(c.ClosestPoint(b.center), dir, enemy.IsDead ? 14 : 8, Color.white);
            hitAny = true;
        }
        if (hitAny)
        {
            SoundFX.Play(Sfx.Hit);
            HitFeedback.HitStop(0.04f);
            HitFeedback.Shake(0.1f, 0.1f);
        }
    }
}

// Büyü alanını gösteren kısa parlama: büyüyüp söner
public class SpellFlash : MonoBehaviour
{
    float life;
    float age;
    Vector2 size;
    Color color;
    SpriteRenderer sr;

    public static void Spawn(Vector2 center, Vector2 size, Color color, float life)
    {
        var go = new GameObject("SpellFlash");
        go.transform.position = new Vector3(center.x, center.y, 0f);
        var f = go.AddComponent<SpellFlash>();
        f.size = size;
        f.color = color;
        f.life = life;
        f.sr = go.AddComponent<SpriteRenderer>();
        f.sr.sprite = HitFeedback.WhiteSprite;
        f.sr.sortingOrder = 6;
        if (HitFeedback.SparkMaterial != null) f.sr.sharedMaterial = HitFeedback.SparkMaterial;
        f.Apply();
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= life)
        {
            Destroy(gameObject);
            return;
        }
        Apply();
    }

    void Apply()
    {
        float k = age / life;
        transform.localScale = new Vector3(size.x * (0.85f + 0.15f * k), size.y * (0.7f + 0.3f * k), 1f);
        sr.color = new Color(color.r, color.g, color.b, 0.55f * (1f - k));
    }
}
