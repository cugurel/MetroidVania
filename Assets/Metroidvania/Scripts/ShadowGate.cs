using UnityEngine;
using UnityEngine.Rendering.Universal;

// Gölge perdesi: katı, mor-siyah bir duvar. Sadece Gölge Atılışı (dash sırasında) ile içinden geçilir.
// Düşmanlar ve mermiler geçemez. Arkasında genellikle gizli ödüller vardır.
[RequireComponent(typeof(BoxCollider2D))]
public class ShadowGate : MonoBehaviour
{
    static readonly Color GateColor = new Color(0.16f, 0.06f, 0.25f, 0.92f);
    static readonly Color WispColor = new Color(0.55f, 0.3f, 0.85f);

    BoxCollider2D gate;
    PlayerMovement player;
    Collider2D[] playerColliders;
    bool ignoring;
    float nextHintTime;
    SpriteRenderer[] blocks;

    void Start()
    {
        gate = GetComponent<BoxCollider2D>();
        gate.isTrigger = false;
        blocks = GetComponentsInChildren<SpriteRenderer>();

        if (GetComponentInChildren<Light2D>() == null)
        {
            var light = gameObject.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = WispColor;
            light.intensity = 0.8f;
            light.pointLightOuterRadius = 3f;
        }
    }

    void FindPlayer()
    {
        if (player != null) return;
        player = PlayerMovement.Instance;
        if (player != null) playerColliders = player.GetComponents<Collider2D>();
    }

    void FixedUpdate()
    {
        FindPlayer();
        if (player == null) return;

        // Gölge atılışındayken geçilir; atılış perdenin içinde biterse oyuncu çıkana kadar geçilebilir kalır
        bool pass = player.IsShadowDashing || (ignoring && Overlapping());
        if (pass == ignoring) return;
        ignoring = pass;
        foreach (Collider2D c in playerColliders)
            if (c != null) Physics2D.IgnoreCollision(gate, c, pass);
    }

    bool Overlapping()
    {
        foreach (Collider2D c in playerColliders)
            if (c != null && c.bounds.Intersects(gate.bounds)) return true;
        return false;
    }

    // Kıpırdayan gölge görüntüsü ve ara sıra yükselen duman
    void Update()
    {
        float t = Time.time;
        if (blocks != null)
            for (int i = 0; i < blocks.Length; i++)
            {
                float a = GateColor.a * (0.8f + 0.2f * Mathf.Sin(t * 3f + i * 1.3f));
                blocks[i].color = new Color(GateColor.r, GateColor.g, GateColor.b, ignoring ? a * 0.5f : a);
            }
        if (Random.value < Time.deltaTime * 5f)
        {
            Bounds b = gate != null ? gate.bounds : new Bounds(transform.position, Vector3.one);
            Vector2 p = new Vector2(Random.Range(b.min.x, b.max.x), Random.Range(b.min.y, b.max.y));
            HitFeedback.Sparks(p, Vector2.up, 1, WispColor, 1.2f, 40f, 0.6f);
        }
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        if (Time.time < nextHintTime) return;
        PlayerHealth health = collision.collider.GetComponent<PlayerHealth>();
        if (health == null) return;
        nextHintTime = Time.time + 6f;
        PlayerMovement movement = health.GetComponent<PlayerMovement>();
        health.ShowMessage(movement != null && movement.canShadowDash
            ? "Gölge perdesi. Dash ile gölgeye dönüşüp içinden geç!"
            : "Karanlık bir perde... İçinden geçmek için gölgeye dönüşmen gerek.");
    }
}
