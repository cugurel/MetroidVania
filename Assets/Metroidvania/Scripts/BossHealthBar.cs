using UnityEngine;
using UnityEngine.UI;

// Ekranın üstünde boss adı ve can barı. Vurulunca kaybedilen can önce beyaz kalır, sonra yavaşça erir.
// BossArena dövüş başlayınca Create() ile oluşturur, bitince Hide() ile kaldırır.
public class BossHealthBar : MonoBehaviour
{
    const float Width = 900f;
    const float BarHeight = 18f;
    const float FadeSpeed = 2.5f;
    const float TrailDelay = 0.4f;
    const float TrailSpeed = 0.5f;

    BossBase boss;
    RectTransform fill;
    RectTransform trail;
    CanvasGroup group;
    float trailValue = 1f;
    float lastValue = 1f;
    float trailWait;
    bool hiding;

    public static BossHealthBar Create(BossBase boss)
    {
        // HUD'un tuvaline ekle; yoksa kendi tuvalini kur
        HUD hud = FindAnyObjectByType<HUD>();
        Transform parent = hud != null ? hud.transform : CreateCanvas();

        var root = new GameObject("BossHealthBar", typeof(RectTransform), typeof(CanvasGroup));
        root.transform.SetParent(parent, false);
        var rt = (RectTransform)root.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -30f);
        rt.sizeDelta = new Vector2(Width, 70f);

        var bar = root.AddComponent<BossHealthBar>();
        bar.boss = boss;
        bar.group = root.GetComponent<CanvasGroup>();
        bar.group.alpha = 0f;

        // Ad
        var nameGO = new GameObject("Name", typeof(RectTransform), typeof(Text));
        nameGO.transform.SetParent(rt, false);
        var nameRt = (RectTransform)nameGO.transform;
        nameRt.anchorMin = new Vector2(0f, 1f);
        nameRt.anchorMax = new Vector2(1f, 1f);
        nameRt.pivot = new Vector2(0.5f, 1f);
        nameRt.sizeDelta = new Vector2(0f, 40f);
        var text = nameGO.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 30;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = new Color(1f, 0.9f, 0.85f);
        text.raycastTarget = false;
        text.text = boss.displayName;

        // Bar: arka plan, beyaz gecikme şeridi, kırmızı can
        RectTransform back = CreateBlock("Back", rt, new Color(0f, 0f, 0f, 0.65f));
        back.anchorMin = new Vector2(0f, 0f);
        back.anchorMax = new Vector2(1f, 0f);
        back.pivot = new Vector2(0.5f, 0f);
        back.sizeDelta = new Vector2(0f, BarHeight);
        back.anchoredPosition = new Vector2(0f, 4f);

        bar.trail = CreateBlock("Trail", back, new Color(1f, 1f, 1f, 0.85f));
        bar.fill = CreateBlock("Fill", back, new Color(0.85f, 0.2f, 0.2f));
        bar.SetBar(bar.trail, 1f);
        bar.SetBar(bar.fill, 1f);
        return bar;
    }

    public void Hide()
    {
        hiding = true;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime; // hit-stop sırasında da çalışsın
        group.alpha = Mathf.MoveTowards(group.alpha, hiding ? 0f : 1f, FadeSpeed * dt);
        if (hiding && group.alpha <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        float value = boss != null && boss.Health != null ? boss.Health.HealthFraction : 0f;
        if (value < lastValue) trailWait = TrailDelay;
        if (value > trailValue) trailValue = value; // boss sıfırlandı
        lastValue = value;

        if (trailWait > 0f) trailWait -= dt;
        else trailValue = Mathf.MoveTowards(trailValue, value, TrailSpeed * dt);

        SetBar(fill, value);
        SetBar(trail, trailValue);
    }

    void SetBar(RectTransform rect, float value)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);
        rect.offsetMin = new Vector2(3f, 3f);
        rect.offsetMax = new Vector2(-3f, -3f);
    }

    static RectTransform CreateBlock(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return (RectTransform)go.transform;
    }

    static Transform CreateCanvas()
    {
        var go = new GameObject("BossCanvas", typeof(Canvas), typeof(CanvasScaler));
        go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return go.transform;
    }
}
