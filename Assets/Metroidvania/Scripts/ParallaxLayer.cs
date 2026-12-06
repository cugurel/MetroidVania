using UnityEngine;

// Arka plan katmanını kameradan daha yavaş kaydırır (derinlik hissi).
// factor 1 = kamerayla birlikte gider (çok uzak), 0 = dünyada sabit durur (çok yakın).
[DefaultExecutionOrder(100)] // kamera hareket ettikten sonra çalışsın
public class ParallaxLayer : MonoBehaviour
{
    public Transform cam;
    public Vector2 factor = new Vector2(0.85f, 0.9f);

    Vector3 startPos;
    Vector3 camStart;

    void Start()
    {
        if (cam == null && Camera.main != null) cam = Camera.main.transform;
        startPos = transform.position;
        if (cam != null) camStart = cam.position;
    }

    void LateUpdate()
    {
        if (cam == null) return;
        Vector3 delta = cam.position - camStart;
        transform.position = new Vector3(
            startPos.x + delta.x * factor.x,
            startPos.y + delta.y * factor.y,
            startPos.z);
    }
}
