using UnityEngine;
using UnityEngine.Rendering.Universal;

// Düşmandan saçılan akçe: zıplayarak yere düşer, oyuncu yaklaşınca ona doğru çekilir ve toplanır.
//   MoneyCoin.Spawn(position, 12);
public class MoneyCoin : MonoBehaviour
{
    public int value = 1;

    const float Gravity = 35f;
    const float PickupDelay = 0.35f;   // saçıldıktan sonra toplanmaya başlama süresi
    const float MagnetRadius = 2.2f;
    const float PickupRadius = 0.5f;
    const int BigCoinValue = 5;

    static Sprite coinSprite;
    static readonly Color SmallColor = new Color(1f, 0.82f, 0.35f);
    static readonly Color BigColor = new Color(1f, 0.95f, 0.6f);

    Vector2 velocity;
    float age;
    bool resting;
    float radius;
    readonly RaycastHit2D[] hits = new RaycastHit2D[8];

    // amount kadar parayı birkaç sikkeye bölüp saçar (büyük sikke = 5 akçe)
    public static void Spawn(Vector3 position, int amount)
    {
        while (amount > 0)
        {
            int v = amount >= BigCoinValue * 2 ? BigCoinValue : 1;
            amount -= v;
            Create(position, v);
        }
    }

    static void Create(Vector3 position, int value)
    {
        var go = new GameObject("Coin");
        go.transform.position = position + (Vector3)(Random.insideUnitCircle * 0.2f);
        float size = value >= BigCoinValue ? 0.42f : 0.28f;
        go.transform.localScale = Vector3.one * size;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = CoinSprite;
        sr.color = value >= BigCoinValue ? BigColor : SmallColor;
        sr.sortingOrder = 6;
        var coin = go.AddComponent<MoneyCoin>();
        coin.value = value;
        coin.radius = size * 0.5f;
        coin.velocity = new Vector2(Random.Range(-5f, 5f), Random.Range(7f, 13f));
    }

    // Kodla çizilmiş yuvarlak sikke (ortası delikli, parlak kenarlı)
    public static Sprite CoinSprite
    {
        get
        {
            if (coinSprite != null) return coinSprite;
            const int n = 16;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = x - 7.5f, dy = y - 7.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                Color c = Color.clear;
                if (d < 7.5f) c = new Color(0.85f, 0.85f, 0.85f);
                if (d < 6f) c = Color.white;
                if (d < 2f) c = new Color(0.55f, 0.55f, 0.55f);
                if (d < 7.5f && dx < -2f && dy > 2f && d > 4f) c = Color.white * 1.2f; // parıltı
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            coinSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            return coinSprite;
        }
    }

    void Update()
    {
        age += Time.deltaTime;
        PlayerWallet wallet = PlayerWallet.Instance;

        // Oyuncu yakındaysa ona doğru uç
        if (wallet != null && age > PickupDelay)
        {
            Vector2 toPlayer = (Vector2)wallet.transform.position - (Vector2)transform.position;
            float d = toPlayer.magnitude;
            if (d < PickupRadius)
            {
                wallet.Add(value);
                SoundFX.Play(Sfx.Coin, 0.6f, 0.15f);
                Destroy(gameObject);
                return;
            }
            float magnet = MagnetRadius * PlayerCharms.MagnetMultiplier;
            if (d < magnet)
            {
                resting = false;
                transform.position += (Vector3)(toPlayer.normalized * Mathf.Lerp(18f, 6f, d / magnet) * Time.deltaTime);
                return;
            }
        }

        if (resting) return;
        velocity.y -= Gravity * Time.deltaTime;
        Vector2 step = velocity * Time.deltaTime;

        // Zemine çarpınca sek, yavaşlayınca dur
        if (Cast(step, out RaycastHit2D hit))
        {
            transform.position = hit.centroid;
            if (Mathf.Abs(hit.normal.y) > 0.5f)
            {
                velocity.y = -velocity.y * 0.45f;
                velocity.x *= 0.6f;
                if (hit.normal.y > 0f && Mathf.Abs(velocity.y) < 1.5f) resting = true;
            }
            else
            {
                velocity.x = -velocity.x * 0.5f;
            }
            return;
        }
        transform.position += (Vector3)step;
    }

    bool Cast(Vector2 step, out RaycastHit2D result)
    {
        result = default;
        float dist = step.magnitude;
        if (dist < 0.0001f) return false;
        var filter = new ContactFilter2D { useTriggers = false };
        int count = Physics2D.CircleCast(transform.position, radius, step / dist, filter, hits, dist);
        for (int i = 0; i < count; i++)
        {
            Collider2D c = hits[i].collider;
            if (c.isTrigger || c.attachedRigidbody != null) continue; // sadece zemin ve duvarlar
            result = hits[i];
            return true;
        }
        return false;
    }
}

// Öldüğün yerde kalan para kesesi. Dokununca para geri gelir.
public class LostMoneyCache : MonoBehaviour
{
    public int amount;

    Vector3 startPos;
    SpriteRenderer sr;
    bool taken;

    public static LostMoneyCache Spawn(Vector3 position, int amount)
    {
        var go = new GameObject("LostMoneyCache");
        go.transform.position = position + Vector3.up * 0.3f;
        go.transform.localScale = Vector3.one * 0.9f;
        var cache = go.AddComponent<LostMoneyCache>();
        cache.amount = amount;
        cache.sr = go.AddComponent<SpriteRenderer>();
        cache.sr.sprite = MoneyCoin.CoinSprite;
        cache.sr.color = new Color(0.75f, 0.55f, 1f);
        cache.sr.sortingOrder = 6;

        var light = go.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.color = new Color(0.7f, 0.5f, 1f);
        light.intensity = 1.2f;
        light.pointLightOuterRadius = 3f;
        light.pointLightInnerRadius = 0.3f;
        return cache;
    }

    void Start()
    {
        startPos = transform.position;
    }

    void Update()
    {
        if (taken) return;
        float t = Time.time;
        transform.position = startPos + Vector3.up * Mathf.Sin(t * 2f) * 0.15f;
        transform.localScale = Vector3.one * (0.9f + Mathf.Sin(t * 5f) * 0.08f);
        if (Random.value < Time.deltaTime * 6f)
            HitFeedback.Sparks(transform.position, Vector2.up, 1, new Color(0.75f, 0.55f, 1f), 1.5f, 120f, 0.5f);

        PlayerWallet wallet = PlayerWallet.Instance;
        if (wallet == null) return;
        if (Vector2.Distance(wallet.transform.position, transform.position) > 0.9f) return;

        taken = true;
        SoundFX.Play(Sfx.Buy, 1f, 0f);
        HitFeedback.Sparks(transform.position, Vector2.up, 20, new Color(0.85f, 0.7f, 1f), 8f, 180f, 0.3f);
        wallet.RecoverCache(this);
        Destroy(gameObject);
    }
}
