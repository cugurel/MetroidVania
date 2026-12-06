using UnityEngine;

// Patlayan düşman: havada süzülür, oyuncuyu görünce yavaşça yaklaşır.
// Dibine gelince şişer, yanıp söner ve patlar. Öldürülünce de patlar:
// kılıçla yakından vurmak tehlikeli, uzaktan büyü ya da kılıç dalgasıyla vur.
[RequireComponent(typeof(EnemyHealth))]
public class EnemyExploder : MonoBehaviour
{
    public float aggroRange = 7f;
    public float speed = 2.2f;
    public float acceleration = 5f;
    [Tooltip("Oyuncu bu kadar yakına gelince fitil yanar")]
    public float fuseRange = 1.6f;
    public float fuseTime = 0.8f;
    public float blastRadius = 2.2f;
    public int blastDamage = 1;
    public Color blastColor = new Color(1f, 0.6f, 0.3f);

    Rigidbody2D rb;
    SpriteRenderer sr;
    EnemyHealth health;
    Vector2 home;
    Vector2 velocity;
    Vector3 baseScale;
    bool fusing;
    float fuseTimer;
    bool exploded;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        health = GetComponent<EnemyHealth>();
        health.OnDied += Explode;
        baseScale = transform.localScale;
    }

    void OnDestroy()
    {
        if (health != null) health.OnDied -= Explode;
    }

    void Start()
    {
        home = rb.position;
    }

    void FixedUpdate()
    {
        if (exploded || health.IsDead) return;
        float dt = Time.fixedDeltaTime;
        PlayerMovement player = PlayerMovement.Instance;

        if (fusing)
        {
            fuseTimer += dt;
            if (fuseTimer >= fuseTime) health.TakeHit(health.maxHealth, Vector2.zero); // ölünce Explode çağrılır
            return;
        }
        if (health.IsStunned) return;

        Vector2 target = home + Vector2.up * Mathf.Sin(Time.time * 2f) * 0.3f;
        if (player != null)
        {
            float distance = Vector2.Distance(player.transform.position, rb.position);
            if (distance < fuseRange)
            {
                fusing = true;
                SoundFX.Play(Sfx.ChargeReady, transform.position, 0.8f);
                return;
            }
            if (distance < aggroRange) target = player.transform.position;
        }

        Vector2 desired = Vector2.ClampMagnitude(target - rb.position, 1f) * speed;
        velocity = Vector2.MoveTowards(velocity, desired, acceleration * dt);
        Vector2 step = velocity * dt;
        if (health.CanMove(step)) rb.MovePosition(rb.position + step);
        else velocity = Vector2.zero;
    }

    // Fitil yanarken şişer ve beyaz-kırmızı yanıp söner
    void Update()
    {
        if (!fusing || exploded || sr == null) return;
        float k = Mathf.Clamp01(fuseTimer / fuseTime);
        transform.localScale = baseScale * (1f + 0.35f * k);
        bool blink = Mathf.FloorToInt(fuseTimer * (8f + 16f * k)) % 2 == 0;
        sr.color = blink ? Color.white : new Color(1f, 0.3f, 0.2f);
    }

    void Explode()
    {
        if (exploded) return;
        exploded = true;

        Vector2 center = transform.position;
        SoundFX.Play(Sfx.BossSlam, transform.position, 0.8f);
        HitFeedback.Sparks(center, Vector2.up, 26, blastColor, 11f, 180f, 0.25f);
        HitFeedback.Shake(0.3f, 0.25f);
        SpellFlash.Spawn(center, Vector2.one * blastRadius * 2f, blastColor, 0.25f);

        foreach (Collider2D c in Physics2D.OverlapCircleAll(center, blastRadius))
        {
            PlayerHealth player = c.GetComponent<PlayerHealth>();
            if (player != null) player.TakeDamage(blastDamage, center);
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(transform.position, aggroRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, blastRadius);
    }
}
