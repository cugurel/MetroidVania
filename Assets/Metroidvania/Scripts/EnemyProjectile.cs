using System.Collections.Generic;
using UnityEngine;

// Düşman mermisi: düz gider, oyuncuya değerse hasar verir, duvara değerse yok olur.
[RequireComponent(typeof(Rigidbody2D))]
public class EnemyProjectile : MonoBehaviour
{
    public Vector2 velocity;
    public float lifetime = 4f;
    public int damage = 1;

    Rigidbody2D rb;
    ContactFilter2D solidFilter;
    readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();
    float dieAt;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        solidFilter = new ContactFilter2D { useTriggers = false };
        dieAt = Time.time + lifetime;
    }

    void FixedUpdate()
    {
        if (Time.time > dieAt)
        {
            Destroy(gameObject);
            return;
        }

        Vector2 step = velocity * Time.fixedDeltaTime;
        float distance = step.magnitude;
        if (distance > 0f)
        {
            int count = Physics2D.Raycast(rb.position, step / distance, solidFilter, hits, distance);
            for (int i = 0; i < count; i++)
            {
                if (hits[i].collider.attachedRigidbody == null) // duvar/zemin
                {
                    Destroy(gameObject);
                    return;
                }
            }
        }

        rb.MovePosition(rb.position + step);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        PlayerHealth player = other.GetComponent<PlayerHealth>();
        if (player == null) return;
        player.TakeDamage(damage, transform.position);
        Destroy(gameObject);
    }
}
