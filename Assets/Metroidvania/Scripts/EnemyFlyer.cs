using UnityEngine;

// Uçan düşman: oyuncu yaklaşınca kovalar, uzaklaşınca yerinde süzülür.
[RequireComponent(typeof(EnemyHealth))]
public class EnemyFlyer : MonoBehaviour
{
    public float aggroRange = 7f;
    public float speed = 3f;
    public float acceleration = 6f;
    public float bobAmplitude = 0.3f;
    public float bobSpeed = 2f;

    Rigidbody2D rb;
    SpriteRenderer sr;
    EnemyHealth health;
    Vector2 home;
    Vector2 velocity;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        health = GetComponent<EnemyHealth>();
    }

    void Start()
    {
        home = rb.position;
    }

    void FixedUpdate()
    {
        if (health.IsDead || health.IsStunned)
        {
            velocity = Vector2.zero;
            return;
        }

        Vector2 target = home + Vector2.up * Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;
        PlayerMovement player = PlayerMovement.Instance;
        if (player != null && Vector2.Distance(player.transform.position, rb.position) < aggroRange)
            target = player.transform.position;

        Vector2 toTarget = target - rb.position;
        Vector2 desired = Vector2.ClampMagnitude(toTarget, 1f) * speed;
        velocity = Vector2.MoveTowards(velocity, desired, acceleration * Time.fixedDeltaTime);

        Vector2 step = velocity * Time.fixedDeltaTime;
        if (health.CanMove(step)) rb.MovePosition(rb.position + step);
        else velocity = Vector2.zero;

        if (sr != null && Mathf.Abs(velocity.x) > 0.05f) sr.flipX = velocity.x > 0f;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(transform.position, aggroRange);
    }
}
