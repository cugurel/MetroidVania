using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Tüm düşmanların ortak parçası: can, vurulunca kızarma ve geri itilme,
// ölme, oyuncuya değince hasar verme.
[RequireComponent(typeof(Rigidbody2D))]
public class EnemyHealth : MonoBehaviour
{
    public int maxHealth = 3;
    public int contactDamage = 1;
    public float knockbackTime = 0.12f;
    [Tooltip("Kapalıysa ölünce obje silinmez, sadece OnDied çağrılır (boss kendi ölüm sahnesini oynatır)")]
    public bool destroyOnDeath = true;
    [Tooltip("Ölünce düşen akçe. -1 = canına göre otomatik (can x 3)")]
    public int moneyDrop = -1;

    public bool IsDead { get; private set; }
    public bool IsStunned => knockbackTimer > 0f;
    public float HealthFraction => Mathf.Clamp01((float)health / maxHealth);

    public event System.Action OnDied;
    // Hasar alınca (3D modeller beyaz parlamak için dinler)
    public event System.Action OnHit;

    int health;
    float knockbackTimer;
    Vector2 knockbackVelocity;
    Rigidbody2D rb;
    SpriteRenderer sr;
    Collider2D col;
    EnemyShielded shield;
    Color baseColor = Color.white;
    ContactFilter2D solidFilter;
    readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();
        shield = GetComponent<EnemyShielded>();
        if (sr != null) baseColor = sr.color;
        solidFilter = new ContactFilter2D { useTriggers = false };
        health = maxHealth;
    }

    void FixedUpdate()
    {
        if (knockbackTimer <= 0f) return;
        knockbackTimer -= Time.fixedDeltaTime;
        Vector2 step = knockbackVelocity * Time.fixedDeltaTime;
        if (CanMove(step)) rb.MovePosition(rb.position + step);
    }

    // Vuruş işlendiyse true, kalkanla savuşturulduysa false döner
    public bool TakeHit(int damage, Vector2 knockback)
    {
        if (IsDead) return false;
        if (shield != null && shield.Blocks(knockback))
        {
            shield.OnBlocked(knockback);
            return false;
        }
        health -= damage;
        StartCoroutine(Flash());
        if (OnHit != null) OnHit();

        if (health <= 0)
        {
            StartCoroutine(DieRoutine());
            return true;
        }

        knockbackVelocity = knockback;
        knockbackTimer = knockbackTime;
        return true;
    }

    // Bu adımı atınca duvara/zemine giriyor muyuz?
    public bool CanMove(Vector2 step)
    {
        float distance = step.magnitude;
        if (distance < 0.0001f || col == null) return true;

        int count = col.Cast(step / distance, solidFilter, hits, distance + 0.02f);
        for (int i = 0; i < count; i++)
        {
            Collider2D c = hits[i].collider;
            if (c != col && c.attachedRigidbody == null) return false;
        }
        return true;
    }

    IEnumerator Flash()
    {
        if (sr == null) yield break;
        sr.color = new Color(1f, 0.35f, 0.35f);
        yield return new WaitForSeconds(0.08f);
        if (!IsDead) sr.color = baseColor;
    }

    // Canı fulle ve tekrar dövüşülebilir yap (boss, oyuncu ölünce sıfırlanır)
    public void Revive()
    {
        StopAllCoroutines();
        IsDead = false;
        health = maxHealth;
        knockbackTimer = 0f;
        if (col != null) col.enabled = true;
        if (sr != null) sr.color = baseColor;
    }

    // Vurulunca kızardıktan sonra dönülecek renk
    public void SetBaseColor(Color color)
    {
        baseColor = color;
        if (sr != null && !IsDead) sr.color = color;
    }

    IEnumerator DieRoutine()
    {
        IsDead = true;
        int money = Mathf.RoundToInt((moneyDrop >= 0 ? moneyDrop : maxHealth * 3) * PlayerCharms.MoneyMultiplier);
        if (money > 0) MoneyCoin.Spawn(transform.position, money);
        if (OnDied != null) OnDied();
        if (!destroyOnDeath) yield break;
        if (col != null) col.enabled = false;

        float t = 0f;
        while (t < 0.3f)
        {
            t += Time.deltaTime;
            if (sr != null) sr.color = new Color(1f, 0.35f, 0.35f, 1f - t / 0.3f);
            transform.localScale = Vector3.one * (1f + t);
            yield return null;
        }
        Destroy(gameObject);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        if (IsDead) return;
        PlayerHealth player = other.GetComponent<PlayerHealth>();
        if (player != null) player.TakeDamage(contactDamage, transform.position);
    }
}
