using UnityEngine;
using UnityEngine.Rendering.Universal;

// Bölge alanı: oyuncu girince bölge adı ekranda belirir, genel ışık ve arka plan bölgeye göre
// yavaşça değişir, gökyüzü gizlenir. Çıkınca her şey eski haline döner.
// Birden çok bölge olabilir: ışığı her zaman oyuncunun son girdiği bölge belirler
// (iki bölge arasında geçerken birbirleriyle çakışmazlar).
[RequireComponent(typeof(Collider2D))]
public class RegionZone : MonoBehaviour
{
    public string regionName = "KRİSTAL MAĞARALAR";
    public string regionSubtitle = "Işığın unutulduğu derinlik";
    public Color lightColor = new Color(0.55f, 0.45f, 0.9f);
    public float lightIntensity = 0.55f;
    public Color backgroundColor = new Color(0.03f, 0.02f, 0.06f);
    [Tooltip("Bölgedeyken gizlenen objelerin adları (gökyüzü, dağlar)")]
    public string[] hideWhileInside = { "NightSkyLayers", "NightBackground" };
    public float blendSpeed = 1.5f;

    [HideInInspector] public int levelWidthBefore; // kurulum menüsü tekrar çalışınca haritayı geri kırpmak için

    // Oyuncunun içinde olduğu bölge (yoksa null = dışarısı)
    public static RegionZone Current { get; private set; }

    // Tüm bölgelerin paylaştığı ışık durumu
    static bool captured;
    static Light2D globalLight;
    static Color outsideLight, outsideBackground, shownLight, shownBackground;
    static float outsideIntensity, shownIntensity;
    static Camera cam;
    static GameObject[] hidden;
    static int lastUpdateFrame = -1;

    bool announced;
    int insideCount; // oyuncunun birden çok collider'ı olabilir

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Current = null;
        captured = false;
        globalLight = null;
        cam = null;
        hidden = null;
        lastUpdateFrame = -1;
    }

    void Start()
    {
        if (captured) return;
        captured = true;

        cam = Camera.main;
        if (cam != null) outsideBackground = cam.backgroundColor;
        foreach (Light2D light in FindObjectsByType<Light2D>())
        {
            if (light.lightType != Light2D.LightType.Global) continue;
            globalLight = light;
            outsideLight = light.color;
            outsideIntensity = light.intensity;
            break;
        }
        shownLight = outsideLight;
        shownIntensity = outsideIntensity;
        shownBackground = outsideBackground;

        hidden = new GameObject[hideWhileInside.Length];
        for (int i = 0; i < hideWhileInside.Length; i++) hidden[i] = GameObject.Find(hideWhileInside[i]);
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponent<PlayerHealth>() == null) return;
        insideCount++;
        Current = this;
        SetHidden(true);
        if (!announced)
        {
            announced = true;
            GameMenu.ShowTitleCard(regionName, regionSubtitle);
        }
    }

    void OnTriggerExit2D(Collider2D other)
    {
        if (other.GetComponent<PlayerHealth>() == null) return;
        insideCount = Mathf.Max(0, insideCount - 1);
        if (insideCount > 0 || Current != this) return;
        Current = null;
        SetHidden(false);
    }

    static void SetHidden(bool hide)
    {
        if (hidden == null) return;
        foreach (GameObject go in hidden)
            if (go != null) go.SetActive(!hide);
    }

    // Işığı her karede bir kez, oyuncunun bulunduğu bölgeye (yoksa dışarıya) doğru kaydırır
    void Update()
    {
        if (lastUpdateFrame == Time.frameCount) return;
        lastUpdateFrame = Time.frameCount;

        Color targetLight = Current != null ? Current.lightColor : outsideLight;
        float targetIntensity = Current != null ? Current.lightIntensity : outsideIntensity;
        Color targetBackground = Current != null ? Current.backgroundColor : outsideBackground;

        float step = blendSpeed * Time.deltaTime;
        shownLight = MoveTowards(shownLight, targetLight, step);
        shownBackground = MoveTowards(shownBackground, targetBackground, step);
        shownIntensity = Mathf.MoveTowards(shownIntensity, targetIntensity, step);

        if (globalLight != null)
        {
            globalLight.color = shownLight;
            globalLight.intensity = shownIntensity;
        }
        if (cam != null) cam.backgroundColor = shownBackground;
    }

    static Color MoveTowards(Color a, Color b, float step)
    {
        return new Color(Mathf.MoveTowards(a.r, b.r, step), Mathf.MoveTowards(a.g, b.g, step),
                         Mathf.MoveTowards(a.b, b.b, step), Mathf.MoveTowards(a.a, b.a, step));
    }
}
