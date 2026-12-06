using UnityEngine;

// Düşman: aşağı iner, vurulunca puan verir, oyuncuya çarparsa can götürür.
[RequireComponent(typeof(Rigidbody2D))]
public class Enemy : MonoBehaviour
{
    public float speed = 3f;
    public int health = 1;
    public int scoreValue = 10;
    public int contactDamage = 1;

    float bottomY;

    void Start()
    {
        GetComponent<Rigidbody2D>().linearVelocity = Vector2.down * speed;
        bottomY = Camera.main.ViewportToWorldPoint(Vector3.zero).y - 1f;
    }

    void Update()
    {
        // Ekranın altından çıktıysa sil
        if (transform.position.y < bottomY) Destroy(gameObject);
    }

    public void TakeDamage(int amount)
    {
        health -= amount;
        if (health <= 0)
        {
            if (GameManager.Instance != null) GameManager.Instance.AddScore(scoreValue);
            Destroy(gameObject);
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.TryGetComponent(out PlayerController player))
        {
            player.TakeDamage(contactDamage);
            Destroy(gameObject);
        }
    }
}
