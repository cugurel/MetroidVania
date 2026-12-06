using System.Collections.Generic;
using UnityEngine;

// Zıplayan düşman: yerde bekler, oyuncu yaklaşınca ona doğru sıçrar.
// Kendi basit yerçekimini kullanır (Kinematic Rigidbody2D).
[RequireComponent(typeof(EnemyHealth))]
public class EnemyHopper : MonoBehaviour
{
    public float gravity = 30f;
    [Tooltip("x: yatay hız, y: zıplama hızı")]
    public Vector2 jumpVelocity = new Vector2(4.5f, 11f);
    [Tooltip("İki zıplama arası bekleme")]
    public float waitTime = 1.1f;
    public float aggroRange = 9f;

    Rigidbody2D rb;
    Collider2D col;
    SpriteRenderer sr;
    EnemyHealth health;
    ContactFilter2D solidFilter;
    readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();

    Vector2 velocity;
    bool grounded;
    float waitTimer;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        sr = GetComponent<SpriteRenderer>();
        health = GetComponent<EnemyHealth>();
        solidFilter = new ContactFilter2D { useTriggers = false };
        waitTimer = waitTime;
    }

    void FixedUpdate()
    {
        if (health.IsDead || health.IsStunned) return;

        float dt = Time.fixedDeltaTime;
        PlayerMovement player = PlayerMovement.Instance;

        // Yerdeyken bekle, sonra oyuncuya doğru sıçra
        if (grounded)
        {
            velocity.x = 0f;
            waitTimer -= dt;

            if (player != null)
            {
                float dx = player.transform.position.x - rb.position.x;
                if (sr != null && Mathf.Abs(dx) > 0.1f) sr.flipX = dx > 0f; // sprite sola bakıyor

                bool inRange = Vector2.Distance(player.transform.position, rb.position) < aggroRange;
                if (inRange && waitTimer <= 0f)
                {
                    velocity = new Vector2(Mathf.Sign(dx) * jumpVelocity.x, jumpVelocity.y);
                    grounded = false;
                    waitTimer = waitTime;
                }
            }
        }

        velocity.y -= gravity * dt;
        Vector2 pos = rb.position;

        // Yatay hareket (duvara çarparsa dur)
        Vector2 stepX = new Vector2(velocity.x * dt, 0f);
        if (health.CanMove(stepX)) pos += stepX;
        else velocity.x = 0f;

        // Dikey hareket
        if (velocity.y > 0f)
        {
            Vector2 stepY = new Vector2(0f, velocity.y * dt);
            if (health.CanMove(stepY)) pos += stepY;
            else velocity.y = 0f; // tavana çarptı
        }
        else
        {
            // Aşağı inerken zemini ışınla bul ve tam üstüne otur
            float fall = -velocity.y * dt;
            float halfHeight = col.bounds.extents.y;
            float centerOffset = col.bounds.center.y - rb.position.y;
            Vector2 origin = new Vector2(col.bounds.center.x, col.bounds.min.y + 0.1f);

            if (GroundBelow(origin, 0.1f + fall, out float groundY))
            {
                pos.y = groundY + halfHeight - centerOffset;
                velocity.y = 0f;
                grounded = true;
            }
            else
            {
                pos.y -= fall;
                grounded = false;
            }
        }

        rb.MovePosition(pos);
    }

    bool GroundBelow(Vector2 origin, float distance, out float groundY)
    {
        groundY = 0f;
        int count = Physics2D.Raycast(origin, Vector2.down, solidFilter, hits, distance);
        for (int i = 0; i < count; i++)
        {
            Collider2D c = hits[i].collider;
            if (c != col && c.attachedRigidbody == null)
            {
                groundY = hits[i].point.y;
                return true;
            }
        }
        return false;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(transform.position, aggroRange);
    }
}
