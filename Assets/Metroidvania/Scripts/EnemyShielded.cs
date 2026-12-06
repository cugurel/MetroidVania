using System.Collections.Generic;
using UnityEngine;

// Kalkanlı düşman: oyuncuyu görünce ona doğru yavaşça yürür, kalkanı hep önünde.
// Önden gelen yatay vuruşları (kılıç, ateş topu, kılıç dalgası) savuşturur.
// Üstünden atlayıp arkasından vur ya da yukarıdan vur (aşağı vuruş, Ruh Çığlığı).
// Arkasını dönmesi biraz zaman alır: o anı kolla.
[RequireComponent(typeof(EnemyHealth))]
public class EnemyShielded : MonoBehaviour
{
    public float speed = 1.6f;
    public float aggroRange = 9f;
    [Tooltip("Oyuncu arkasına geçince dönmeden önce bekleme süresi")]
    public float turnDelay = 0.6f;
    public Color shieldColor = new Color(1f, 0.85f, 0.5f);

    Rigidbody2D rb;
    Collider2D col;
    SpriteRenderer sr;
    EnemyHealth health;
    ContactFilter2D solidFilter;
    readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();

    SpriteRenderer shield;
    int facing = -1;
    float turnTimer;
    float shieldFlash;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        sr = GetComponent<SpriteRenderer>();
        health = GetComponent<EnemyHealth>();
        solidFilter = new ContactFilter2D { useTriggers = false };
        CreateShield();
    }

    void Start()
    {
        if (HitFeedback.SparkMaterial != null) shield.sharedMaterial = HitFeedback.SparkMaterial;
    }

    // Önündeki parlak dikey kalkan (ölçekten bağımsız boyut)
    void CreateShield()
    {
        var go = new GameObject("Shield");
        go.transform.SetParent(transform, false);
        Vector3 s = transform.lossyScale;
        go.transform.localScale = new Vector3(0.15f / s.x, 0.8f / s.y, 1f);
        shield = go.AddComponent<SpriteRenderer>();
        shield.sprite = HitFeedback.WhiteSprite;
        shield.color = shieldColor;
        shield.sortingOrder = (sr != null ? sr.sortingOrder : 4) + 1;
    }

    // Vuruş önden ve yatay geliyorsa savuşturur
    public bool Blocks(Vector2 hitDirection)
    {
        if (health.IsDead) return false;
        return Mathf.Abs(hitDirection.x) > Mathf.Abs(hitDirection.y) && hitDirection.x * facing < 0f;
    }

    public void OnBlocked(Vector2 hitDirection)
    {
        SoundFX.Play(Sfx.Clink, transform.position);
        HitFeedback.Sparks(shield.transform.position, -hitDirection, 8, shieldColor, 8f, 50f);
        shieldFlash = 0.12f;
    }

    void FixedUpdate()
    {
        if (health.IsDead || health.IsStunned) return;
        float dt = Time.fixedDeltaTime;

        // Oyuncu yakında ve aynı yükseklikteyse ona dön ve yürü, değilse devriye gez
        bool chasing = false;
        int wanted = facing;
        float dx = 0f;
        PlayerMovement player = PlayerMovement.Instance;
        if (player != null)
        {
            Vector2 d = (Vector2)player.transform.position - rb.position;
            if (Mathf.Abs(d.x) < aggroRange && Mathf.Abs(d.y) < 3f)
            {
                chasing = true;
                dx = d.x;
                if (Mathf.Abs(dx) > 0.3f) wanted = dx > 0f ? 1 : -1;
            }
        }

        if (wanted != facing)
        {
            turnTimer += dt;
            if (turnTimer < turnDelay) return; // dönmeden önce duraklar: arkası açık
            facing = wanted;
        }
        turnTimer = 0f;

        if (chasing && Mathf.Abs(dx) < 0.8f) return; // dibine geldi, bekle

        Bounds b = col.bounds;
        float frontX = facing > 0 ? b.max.x : b.min.x;
        bool wallAhead = SolidHit(new Vector2(frontX, b.center.y), new Vector2(facing, 0f), 0.1f);
        bool groundAhead = SolidHit(new Vector2(frontX + facing * 0.05f, b.min.y + 0.05f), Vector2.down, 0.3f);

        if (wallAhead || !groundAhead)
        {
            if (!chasing) facing = -facing; // devriyede kenara gelince geri dön
        }
        else
        {
            rb.MovePosition(rb.position + new Vector2(facing * speed * dt, 0f));
        }
    }

    void Update()
    {
        if (sr != null) sr.flipX = facing > 0; // sprite sola bakıyor
        Bounds b = col.bounds;
        shield.transform.position = new Vector3(b.center.x + facing * (b.extents.x + 0.1f), b.center.y + 0.1f, 0f);

        shieldFlash -= Time.deltaTime;
        shield.color = shieldFlash > 0f ? Color.white : shieldColor;
        shield.enabled = !health.IsDead;
    }

    bool SolidHit(Vector2 origin, Vector2 dir, float distance)
    {
        int count = Physics2D.Raycast(origin, dir, solidFilter, hits, distance);
        for (int i = 0; i < count; i++)
        {
            Collider2D c = hits[i].collider;
            if (c != col && c.attachedRigidbody == null) return true;
        }
        return false;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, aggroRange);
    }
}
