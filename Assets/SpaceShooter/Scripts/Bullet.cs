using UnityEngine;

// Oyuncunun mermisi: yukarı uçar, düşmana çarpınca hasar verir.
[RequireComponent(typeof(Rigidbody2D))]
public class Bullet : MonoBehaviour
{
    public float speed = 12f;
    public int damage = 1;
    [Tooltip("Hiçbir şeye çarpmazsa kaç saniye sonra yok olsun")]
    public float lifetime = 2f;

    void Start()
    {
        GetComponent<Rigidbody2D>().linearVelocity = Vector2.up * speed;
        Destroy(gameObject, lifetime);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.TryGetComponent(out Enemy enemy))
        {
            enemy.TakeDamage(damage);
            Destroy(gameObject);
        }
    }
}
