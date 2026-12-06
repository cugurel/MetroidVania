using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Ateş eden düşman: yerinden kıpırdamaz, oyuncuyu görünce ona mermi atar.
// Duvarın arkasındaki oyuncuya ateş etmez.
[RequireComponent(typeof(EnemyHealth))]
public class EnemyShooter : MonoBehaviour
{
    public Sprite projectileSprite;
    public float range = 10f;
    public float fireInterval = 2f;
    public float projectileSpeed = 7f;
    public float projectileLifetime = 4f;

    SpriteRenderer sr;
    EnemyHealth health;
    ContactFilter2D solidFilter;
    readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();
    float timer;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        health = GetComponent<EnemyHealth>();
        solidFilter = new ContactFilter2D { useTriggers = false };
        timer = fireInterval * 0.5f;
    }

    void Update()
    {
        if (health.IsDead) return;
        PlayerMovement player = PlayerMovement.Instance;
        if (player == null) return;

        Vector2 from = transform.position;
        Vector2 to = (Vector2)player.transform.position - from;
        float distance = to.magnitude;
        if (distance > range || !HasLineOfSight(from, to, distance)) return;

        if (sr != null) sr.flipX = to.x > 0f; // sprite sola bakıyor

        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            timer = fireInterval;
            Fire(to / distance);
        }
    }

    bool HasLineOfSight(Vector2 from, Vector2 dir, float distance)
    {
        int count = Physics2D.Raycast(from, dir / distance, solidFilter, hits, distance);
        for (int i = 0; i < count; i++)
        {
            Collider2D c = hits[i].collider;
            if (c.attachedRigidbody == null) return false; // arada duvar/zemin var
        }
        return true;
    }

    void Fire(Vector2 direction)
    {
        SoundFX.Play(Sfx.EnemyShoot, transform.position, 0.7f);
        var go = new GameObject("Projectile");
        go.transform.position = transform.position + (Vector3)(direction * 0.6f);

        var psr = go.AddComponent<SpriteRenderer>();
        psr.sprite = projectileSprite;
        psr.sortingOrder = 6;

        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;

        var circle = go.AddComponent<CircleCollider2D>();
        circle.isTrigger = true;
        circle.radius = 0.2f;

        // Merminin etrafında küçük bir ışık (gece daha iyi görünsün)
        var glow = go.AddComponent<Light2D>();
        glow.lightType = Light2D.LightType.Point;
        glow.pointLightInnerRadius = 0f;
        glow.pointLightOuterRadius = 1.5f;
        glow.intensity = 1f;
        glow.color = new Color(1f, 0.4f, 0.6f);

        var projectile = go.AddComponent<EnemyProjectile>();
        projectile.velocity = direction * projectileSpeed;
        projectile.lifetime = projectileLifetime;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, range);
    }
}
