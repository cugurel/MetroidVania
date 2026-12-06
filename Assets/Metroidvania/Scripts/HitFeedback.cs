using System.Collections;
using UnityEngine;

// Vuruş hissi: kısa donma (hit-stop), kamera sarsıntısı ve kıvılcımlar.
// Sahneye eklemen gerekmez, ilk kullanıldığında kendini oluşturur.
//   HitFeedback.HitStop(0.05f);
//   HitFeedback.Shake(0.15f, 0.12f);
//   HitFeedback.Sparks(nokta, yön, 8, Color.white);
public class HitFeedback : MonoBehaviour
{
    // Kıvılcımların malzemesi. Boşsa varsayılan sprite malzemesi kullanılır.
    // PlayerCombat bunu beyaz dalganın malzemesiyle doldurur (gece ışığında da parlak görünsün diye).
    public static Material SparkMaterial;

    static HitFeedback instance;
    static Sprite whiteSprite;

    // 1x1 birimlik beyaz kare (kıvılcım, şok dalgası, kaya gibi basit efektler için)
    public static Sprite WhiteSprite
    {
        get
        {
            if (whiteSprite == null)
            {
                var tex = new Texture2D(1, 1);
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                whiteSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            }
            return whiteSprite;
        }
    }

    float freezeUntil;
    Coroutine freezeRoutine;

    static HitFeedback Instance
    {
        get
        {
            if (instance == null) instance = new GameObject("HitFeedback").AddComponent<HitFeedback>();
            return instance;
        }
    }

    // Oyunu kısa bir süre dondurur. Üst üste gelen donmalar birleşir, en uzun olan geçerli olur.
    public static void HitStop(float duration)
    {
        if (duration <= 0f) return;
        HitFeedback f = Instance;
        f.freezeUntil = Mathf.Max(f.freezeUntil, Time.unscaledTime + duration);
        if (f.freezeRoutine == null) f.freezeRoutine = f.StartCoroutine(f.Freeze());
    }

    IEnumerator Freeze()
    {
        Time.timeScale = 0f;
        while (Time.unscaledTime < freezeUntil) yield return null;
        if (!GameMenu.IsOpen) Time.timeScale = 1f; // donma sırasında menü açıldıysa oyunu başlatma
        freezeRoutine = null;
    }

    void OnDestroy()
    {
        if (freezeRoutine != null) Time.timeScale = 1f;
    }

    public static void Shake(float strength, float duration)
    {
        if (CameraFollow.Main != null) CameraFollow.Main.Shake(strength, duration);
    }

    // direction yönünde, yelpaze gibi açılan kıvılcımlar
    public static void Sparks(Vector2 position, Vector2 direction, int count, Color color,
                              float speed = 9f, float spread = 70f, float size = 0.2f)
    {
        float baseAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        for (int i = 0; i < count; i++)
        {
            float angle = baseAngle + Random.Range(-spread, spread);
            Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));

            var go = new GameObject("Spark");
            go.transform.position = new Vector3(position.x, position.y, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = WhiteSprite;
            sr.color = color;
            sr.sortingOrder = 7;
            if (SparkMaterial != null) sr.sharedMaterial = SparkMaterial;

            go.AddComponent<Spark>().Init(dir * speed * Random.Range(0.5f, 1.2f), size * Random.Range(0.7f, 1.3f));
        }
    }
}

// Tek bir kıvılcım: hızıyla aynı yöne uzanır, yavaşlar, küçülür ve kaybolur.
// Hit-stop sırasında donar, sonra fırlar.
public class Spark : MonoBehaviour
{
    const float Life = 0.25f;
    const float Drag = 8f;

    Vector2 velocity;
    float length;
    float age;

    public void Init(Vector2 startVelocity, float startLength)
    {
        velocity = startVelocity;
        length = startLength;
        Apply();
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= Life)
        {
            Destroy(gameObject);
            return;
        }
        transform.position += (Vector3)(velocity * Time.deltaTime);
        velocity *= Mathf.Exp(-Drag * Time.deltaTime);
        Apply();
    }

    void Apply()
    {
        float k = 1f - age / Life;
        float angle = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
        transform.localScale = new Vector3(length * (0.4f + k), 0.05f * k + 0.01f, 1f);
    }
}
