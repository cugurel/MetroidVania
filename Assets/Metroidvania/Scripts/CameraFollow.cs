using UnityEngine;

// Kamerayı karakteri yumuşakça takip ettirir ve seviye sınırlarının dışını göstermez.
[RequireComponent(typeof(Camera))]
public class CameraFollow : MonoBehaviour
{
    public Transform target;
    public Vector2 offset = new Vector2(0f, 1f);
    [Tooltip("Küçük değer = daha sıkı takip")]
    public float smoothTime = 0.15f;

    [Header("Seviye sınırları (dünya koordinatı)")]
    public bool useBounds = true;
    public Vector2 minBounds = Vector2.zero;
    public Vector2 maxBounds = new Vector2(48f, 16f);

    public static CameraFollow Main { get; private set; }

    Camera cam;
    Vector3 velocity;
    Vector3 followPosition;   // sarsıntısız konum
    float shakeStrength;
    float shakeDuration;
    float shakeTimer;

    void Awake()
    {
        cam = GetComponent<Camera>();
        Main = this;
        followPosition = transform.position;
    }

    // Takibi beklemeden doğrudan hedefe geç (ışınlanma, kayıttan yükleme)
    public void SnapToTarget()
    {
        if (target == null) return;
        followPosition = new Vector3(target.position.x + offset.x, target.position.y + offset.y, transform.position.z);
        velocity = Vector3.zero;
        transform.position = followPosition;
    }

    // Kamerayı sarsar. Hit-stop sırasında da sarsılsın diye gerçek zamanla çalışır.
    public void Shake(float strength, float duration)
    {
        if (strength < shakeStrength * (shakeTimer / Mathf.Max(0.0001f, shakeDuration))) return; // daha güçlü sarsıntı sürüyorsa bozma
        shakeStrength = strength;
        shakeDuration = duration;
        shakeTimer = duration;
    }

    void LateUpdate()
    {
        if (target == null) return;

        Vector3 desired = new Vector3(target.position.x + offset.x, target.position.y + offset.y, transform.position.z);
        Vector3 pos = Vector3.SmoothDamp(followPosition, desired, ref velocity, smoothTime);

        if (useBounds)
        {
            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            pos.x = ClampAxis(pos.x, minBounds.x + halfW, maxBounds.x - halfW);
            pos.y = ClampAxis(pos.y, minBounds.y + halfH, maxBounds.y - halfH);
        }

        followPosition = pos;

        if (shakeTimer > 0f)
        {
            shakeTimer -= Time.unscaledDeltaTime;
            float k = Mathf.Max(0f, shakeTimer) / shakeDuration;
            pos += (Vector3)(Random.insideUnitCircle * shakeStrength * k);
        }

        transform.position = pos;
    }

    // Oda kameradan küçükse ortala, değilse sınırla
    static float ClampAxis(float value, float min, float max)
    {
        return min > max ? (min + max) * 0.5f : Mathf.Clamp(value, min, max);
    }

    // Sahnede sınırları sarı kutu olarak göster
    void OnDrawGizmosSelected()
    {
        if (!useBounds) return;
        Gizmos.color = Color.yellow;
        Vector3 center = (minBounds + maxBounds) * 0.5f;
        Vector3 size = maxBounds - minBounds;
        Gizmos.DrawWireCube(center, size);
    }
}
