using UnityEngine;

// Ekranın üstünden rastgele konumlarda düşman çıkarır; zamanla hızlanır.
public class EnemySpawner : MonoBehaviour
{
    public GameObject enemyPrefab;

    [Header("Zamanlama")]
    public float startInterval = 1.5f;
    public float minInterval = 0.4f;
    [Tooltip("Her düşmandan sonra aralık bu kadar kısalır")]
    public float intervalDecrease = 0.02f;

    [Header("Düşman hızı")]
    public float minSpeed = 2f;
    public float maxSpeed = 4f;

    float interval;
    float timer;
    Camera cam;

    void Start()
    {
        cam = Camera.main;
        interval = startInterval;
        timer = 1f; // ilk düşman 1 saniye sonra
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;

        Spawn();
        interval = Mathf.Max(minInterval, interval - intervalDecrease);
        timer = interval;
    }

    void Spawn()
    {
        if (enemyPrefab == null) return;

        Vector3 min = cam.ViewportToWorldPoint(new Vector3(0f, 0f, 0f));
        Vector3 max = cam.ViewportToWorldPoint(new Vector3(1f, 1f, 0f));
        float x = Random.Range(min.x + 0.5f, max.x - 0.5f);
        Vector3 pos = new Vector3(x, max.y + 1f, 0f);

        GameObject enemyGO = Instantiate(enemyPrefab, pos, Quaternion.identity);
        if (enemyGO.TryGetComponent(out Enemy enemy))
            enemy.speed = Random.Range(minSpeed, maxSpeed);
    }
}
