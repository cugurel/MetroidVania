using UnityEngine;
using UnityEngine.InputSystem;

// Oyuncu gemisi: hareket, ateş etme ve can.
public class PlayerController : MonoBehaviour
{
    [Header("Hareket")]
    public float moveSpeed = 7f;
    [Tooltip("Geminin ekran kenarına ne kadar yaklaşabileceği")]
    public float screenPadding = 0.5f;

    [Header("Ateş")]
    public GameObject bulletPrefab;
    public Transform firePoint;
    [Tooltip("İki atış arasındaki süre (saniye)")]
    public float fireRate = 0.2f;

    [Header("Can")]
    public int maxHealth = 3;

    int health;
    float nextFireTime;
    Camera cam;

    void Start()
    {
        cam = Camera.main;
        health = maxHealth;
        if (GameManager.Instance != null) GameManager.Instance.UpdateHealth(health);
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        // 1) Klavyeden yön oku (WASD veya ok tuşları)
        Vector2 input = Vector2.zero;
        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input.x -= 1;
        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input.x += 1;
        if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input.y -= 1;
        if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input.y += 1;

        // 2) Gemiyi hareket ettir
        Vector3 pos = transform.position + (Vector3)(input.normalized * moveSpeed * Time.deltaTime);

        // 3) Ekranın dışına çıkmasını engelle
        Vector3 min = cam.ViewportToWorldPoint(new Vector3(0f, 0f, 0f));
        Vector3 max = cam.ViewportToWorldPoint(new Vector3(1f, 1f, 0f));
        pos.x = Mathf.Clamp(pos.x, min.x + screenPadding, max.x - screenPadding);
        pos.y = Mathf.Clamp(pos.y, min.y + screenPadding, max.y - screenPadding);
        pos.z = 0f;
        transform.position = pos;

        // 4) Boşluk tuşu basılıyken belirli aralıklarla ateş et
        if (kb.spaceKey.isPressed && Time.time >= nextFireTime)
        {
            nextFireTime = Time.time + fireRate;
            Fire();
        }
    }

    void Fire()
    {
        if (bulletPrefab == null) return;
        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        Instantiate(bulletPrefab, spawnPos, Quaternion.identity);
    }

    public void TakeDamage(int amount)
    {
        health = Mathf.Max(0, health - amount);
        if (GameManager.Instance != null) GameManager.Instance.UpdateHealth(health);

        if (health <= 0)
        {
            if (GameManager.Instance != null) GameManager.Instance.GameOver();
            gameObject.SetActive(false);
        }
    }
}
