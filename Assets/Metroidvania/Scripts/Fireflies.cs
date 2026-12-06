using UnityEngine;

// Kameranın etrafında yavaşça süzülen, yanıp sönen ateş böcekleri.
[DefaultExecutionOrder(100)]
public class Fireflies : MonoBehaviour
{
    public Sprite sprite;
    public Material material;
    public int count = 28;
    [Tooltip("Kameranın etrafında böceklerin dağıldığı alan")]
    public Vector2 area = new Vector2(26f, 15f);
    public Color color = new Color(1f, 0.95f, 0.55f, 1f);
    public float size = 0.35f;
    public float speed = 0.4f;

    Transform cam;
    Transform[] flies;
    SpriteRenderer[] renderers;
    Vector2[] velocities;
    float[] phases;

    void Start()
    {
        if (Camera.main == null || sprite == null) return;
        cam = Camera.main.transform;

        flies = new Transform[count];
        renderers = new SpriteRenderer[count];
        velocities = new Vector2[count];
        phases = new float[count];

        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Firefly");
            go.transform.SetParent(transform, false);
            go.transform.position = (Vector2)cam.position + new Vector2(
                Random.Range(-area.x, area.x) * 0.5f,
                Random.Range(-area.y, area.y) * 0.5f);
            go.transform.localScale = Vector3.one * size * Random.Range(0.7f, 1.3f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            if (material != null) sr.sharedMaterial = material;
            sr.sortingOrder = -5;

            flies[i] = go.transform;
            renderers[i] = sr;
            velocities[i] = Random.insideUnitCircle * speed;
            phases[i] = Random.value * 10f;
        }
    }

    void LateUpdate()
    {
        if (flies == null || cam == null) return;
        float t = Time.time;
        Vector2 camPos = cam.position;
        Vector2 half = area * 0.5f;

        for (int i = 0; i < flies.Length; i++)
        {
            // Yavaşça yön değiştirerek süzül
            velocities[i] = Vector2.ClampMagnitude(
                velocities[i] + Random.insideUnitCircle * speed * Time.deltaTime, speed);
            Vector2 p = (Vector2)flies[i].position + velocities[i] * Time.deltaTime;

            // Kamera alanından çıkarsa diğer taraftan geri gelsin
            Vector2 r = p - camPos;
            if (r.x > half.x) p.x -= area.x;
            else if (r.x < -half.x) p.x += area.x;
            if (r.y > half.y) p.y -= area.y;
            else if (r.y < -half.y) p.y += area.y;

            flies[i].position = new Vector3(p.x, p.y, 0f);

            // Yanıp sönme
            float glow = 0.35f + 0.65f * Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 1.3f + phases[i])), 3f);
            Color c = color;
            c.a = glow;
            renderers[i].color = c;
        }
    }
}
