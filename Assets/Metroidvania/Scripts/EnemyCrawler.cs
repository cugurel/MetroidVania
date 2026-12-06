using System.Collections.Generic;
using UnityEngine;

// Yerde yürüyen düşman: önünde duvar veya uçurum görünce geri döner.
[RequireComponent(typeof(EnemyHealth))]
public class EnemyCrawler : MonoBehaviour
{
    public float speed = 2f;
    [Tooltip("-1 sola, 1 sağa başlar")]
    public int direction = -1;

    Rigidbody2D rb;
    Collider2D col;
    SpriteRenderer sr;
    EnemyHealth health;
    ContactFilter2D solidFilter;
    readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        sr = GetComponent<SpriteRenderer>();
        health = GetComponent<EnemyHealth>();
        solidFilter = new ContactFilter2D { useTriggers = false };
    }

    void FixedUpdate()
    {
        if (health.IsDead || health.IsStunned) return;

        Bounds b = col.bounds;
        float frontX = direction > 0 ? b.max.x : b.min.x;

        bool wallAhead = SolidHit(new Vector2(frontX, b.center.y), new Vector2(direction, 0f), 0.1f);
        bool groundAhead = SolidHit(new Vector2(frontX + direction * 0.05f, b.min.y + 0.05f), Vector2.down, 0.3f);

        if (wallAhead || !groundAhead)
            direction = -direction;
        else
            rb.MovePosition(rb.position + new Vector2(direction * speed * Time.fixedDeltaTime, 0f));

        if (sr != null) sr.flipX = direction > 0; // sprite sola bakıyor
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
        Collider2D c = GetComponent<Collider2D>();
        if (c == null) return;
        Bounds b = c.bounds;
        float frontX = direction > 0 ? b.max.x : b.min.x;
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(new Vector3(frontX, b.center.y), new Vector3(frontX + direction * 0.1f, b.center.y));
        Vector3 foot = new Vector3(frontX + direction * 0.05f, b.min.y + 0.05f);
        Gizmos.DrawLine(foot, foot + Vector3.down * 0.3f);
    }
}
