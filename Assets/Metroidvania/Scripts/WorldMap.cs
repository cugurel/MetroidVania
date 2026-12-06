using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Harita: seviye odalara (bölmelere) ayrılır, oyuncunun gezdiği odalar haritada açılır.
// M (gamepad: Select / Back) ile açılır-kapanır. Açıkken oyun durur.
// Haritada: sen, banklar, tüccar ve öldüğünde kalan para kesesi işaretlidir.
// Açılan odalar kayda geçer.
public class WorldMap : MonoBehaviour
{
    [Tooltip("Bir odanın genişliği ve yüksekliği (karo)")]
    public Vector2Int roomSize = new Vector2Int(12, 8);
    [Tooltip("Oyuncunun çevresinde bu genişlik/yükseklikteki alan 'gezilmiş' sayılır (birim)")]
    public Vector2 revealArea = new Vector2(14f, 9f);

    public static bool IsOpen { get; private set; }
    // Haritayı kapatan Esc aynı karede duraklatma menüsünü açmasın
    public static bool ClosedThisFrame => Time.frameCount == closedFrame;
    static int closedFrame = -1;

    static readonly Color EmptyColor = new Color(0.1f, 0.14f, 0.24f, 0.9f);
    static readonly Color WallColor = new Color(0.78f, 0.85f, 0.98f, 1f);
    static readonly Color ShadowGateColor = new Color(0.6f, 0.3f, 0.9f, 1f);
    static readonly Color SpikeColor = new Color(0.9f, 0.35f, 0.35f, 1f);
    static readonly Color PlayerColor = Color.white;
    static readonly Color BenchColor = new Color(1f, 0.85f, 0.35f);
    static readonly Color MerchantColor = new Color(0.45f, 1f, 0.6f);
    static readonly Color CacheColor = new Color(0.75f, 0.55f, 1f);

    LevelBuilder level;
    string[] rows;
    int width, height, roomsX, roomsY;
    Vector3 origin;
    bool[] revealed;
    bool dirty = true;
    RegionZone[] zones;

    Transform player;
    Texture2D texture;
    GameObject canvasGO;
    RawImage mapImage;
    RectTransform markerRoot;
    Text title;
    readonly List<Image> markers = new List<Image>();
    Image playerMarker;
    int lastRoom = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        IsOpen = false;
        closedFrame = -1;
    }

    void Start()
    {
        level = FindAnyObjectByType<LevelBuilder>();
        PlayerHealth health = FindAnyObjectByType<PlayerHealth>();
        if (level == null || level.rows == null || level.rows.Length == 0 || health == null)
        {
            enabled = false;
            return;
        }
        player = health.transform;
        rows = level.rows;
        height = rows.Length;
        foreach (string r in rows) width = Mathf.Max(width, r.Length);
        origin = level.transform.position;
        roomsX = Mathf.CeilToInt(width / (float)roomSize.x);
        roomsY = Mathf.CeilToInt(height / (float)roomSize.y);
        revealed = new bool[roomsX * roomsY];

        foreach (int id in SaveGame.Current.mapRooms)
            if (id >= 0 && id < revealed.Length) revealed[id] = true;

        zones = FindObjectsByType<RegionZone>();

        BuildUI();
        canvasGO.SetActive(false);
    }

    void OnDestroy()
    {
        if (IsOpen)
        {
            IsOpen = false;
            HKInput.Blocked = false;
            Time.timeScale = 1f;
        }
        if (texture != null) Destroy(texture);
    }

    // ---------- Keşif ----------

    void Update()
    {
        if (player == null) return;

        if (!IsOpen) RevealAround(player.position);

        bool toggle = MapPressed();
        if (IsOpen)
        {
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            bool back = (kb != null && kb.escapeKey.wasPressedThisFrame)
                        || (pad != null && (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));
            if (toggle || back) Close();
            else UpdateMarkers();
        }
        else if (toggle && !GameMenu.IsOpen)
        {
            Open();
        }
    }

    static bool MapPressed()
    {
        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;
        return (kb != null && (kb.mKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame))
            || (pad != null && pad.selectButton.wasPressedThisFrame);
    }

    void RevealAround(Vector3 worldPos)
    {
        Vector2 tile = WorldToTile(worldPos);
        int room = RoomAt(Mathf.FloorToInt(tile.x), Mathf.FloorToInt(tile.y));
        if (room == lastRoom) return; // sadece oda değişince bak
        lastRoom = room;

        int x0 = Mathf.FloorToInt((tile.x - revealArea.x * 0.5f) / roomSize.x);
        int x1 = Mathf.FloorToInt((tile.x + revealArea.x * 0.5f) / roomSize.x);
        int y0 = Mathf.FloorToInt((tile.y - revealArea.y * 0.5f) / roomSize.y);
        int y1 = Mathf.FloorToInt((tile.y + revealArea.y * 0.5f) / roomSize.y);
        bool added = false;
        for (int ry = y0; ry <= y1; ry++)
        for (int rx = x0; rx <= x1; rx++)
        {
            if (rx < 0 || ry < 0 || rx >= roomsX || ry >= roomsY) continue;
            int id = ry * roomsX + rx;
            if (revealed[id]) continue;
            revealed[id] = true;
            SaveGame.Current.mapRooms.Add(id);
            added = true;
        }
        if (!added) return;
        dirty = true;
        SaveGame.Save();
    }

    // Dünya konumu → karo (x sağa, y yukarı; y=0 haritanın en alt satırı)
    Vector2 WorldToTile(Vector3 p)
    {
        return new Vector2(p.x - origin.x, p.y - origin.y);
    }

    int RoomAt(int tx, int ty)
    {
        int rx = Mathf.Clamp(tx / roomSize.x, 0, roomsX - 1);
        int ry = Mathf.Clamp(ty / roomSize.y, 0, roomsY - 1);
        return ry * roomsX + rx;
    }

    bool IsRevealedTile(int tx, int ty)
    {
        if (tx < 0 || ty < 0 || tx >= width || ty >= height) return false;
        return revealed[(ty / roomSize.y) * roomsX + tx / roomSize.x];
    }

    char TileAt(int tx, int ty)
    {
        if (tx < 0 || ty < 0 || tx >= width || ty >= height) return '#';
        string line = rows[height - 1 - ty];
        return tx < line.Length ? line[tx] : '#';
    }

    // Bu karonun içinde olduğu bölge (yoksa null = başlangıç bölgesi)
    RegionZone ZoneAt(Vector3 p)
    {
        foreach (RegionZone z in zones)
        {
            if (z == null) continue;
            Collider2D c = z.GetComponent<Collider2D>();
            if (c != null && p.x >= c.bounds.min.x && p.x <= c.bounds.max.x) return z;
        }
        return null;
    }

    // ---------- Çizim ----------

    void RebuildTexture()
    {
        dirty = false;
        if (texture == null)
        {
            texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
        }
        // Her sütunun bölge renkleri (bölgeler sütun aralıklarıdır)
        var emptyCols = new Color[width];
        var wallCols = new Color[width];
        for (int tx = 0; tx < width; tx++)
        {
            RegionZone z = ZoneAt(origin + new Vector3(tx + 0.5f, 0f, 0f));
            emptyCols[tx] = z == null ? EmptyColor : new Color(Mathf.Lerp(EmptyColor.r, z.lightColor.r, 0.3f),
                Mathf.Lerp(EmptyColor.g, z.lightColor.g, 0.3f), Mathf.Lerp(EmptyColor.b, z.lightColor.b, 0.3f), EmptyColor.a);
            wallCols[tx] = z == null ? WallColor : Color.Lerp(WallColor, z.lightColor, 0.45f);
        }

        var pixels = new Color[width * height];
        for (int ty = 0; ty < height; ty++)
        for (int tx = 0; tx < width; tx++)
        {
            Color c = Color.clear;
            char t = TileAt(tx, ty);
            if (t != '#')
            {
                if (IsRevealedTile(tx, ty))
                    c = t == '^' ? SpikeColor : t == 'G' ? ShadowGateColor : emptyCols[tx];
            }
            else if (TouchesRevealedSpace(tx, ty))
            {
                c = wallCols[tx]; // odanın duvar çizgisi
            }
            pixels[ty * width + tx] = c;
        }
        texture.SetPixels(pixels);
        texture.Apply();
    }

    bool TouchesRevealedSpace(int tx, int ty)
    {
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 1; dx++)
        {
            int x = tx + dx, y = ty + dy;
            if (x < 0 || y < 0 || x >= width || y >= height) continue;
            if (TileAt(x, y) != '#' && IsRevealedTile(x, y)) return true;
        }
        return false;
    }

    // ---------- Arayüz ----------

    void BuildUI()
    {
        canvasGO = new GameObject("MapCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(canvasGO.transform, false);
        var bgRt = (RectTransform)bg.transform;
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = bgRt.offsetMax = Vector2.zero;
        bg.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.06f, 0.88f);

        title = CreateText("HARİTA", 56, new Vector2(0f, 460f), new Vector2(1600f, 80f));
        Text legend = CreateText(
            "<color=#ffffff>●</color> Sen     <color=#ffd95a>■</color> Bank     <color=#73ff99>■</color> Tüccar     <color=#bf8cff>■</color> Kaybettiğin akçe" +
            "\n<color=#ffffff60>M / Tab / Esc kapat</color>", 26, new Vector2(0f, -470f), new Vector2(1600f, 80f));
        legend.supportRichText = true;

        var img = new GameObject("Map", typeof(RectTransform), typeof(RawImage));
        img.transform.SetParent(canvasGO.transform, false);
        mapImage = img.GetComponent<RawImage>();
        mapImage.raycastTarget = false;
        var rt = (RectTransform)img.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);

        markerRoot = (RectTransform)new GameObject("Markers", typeof(RectTransform)).transform;
        markerRoot.SetParent(img.transform, false);
        markerRoot.anchorMin = Vector2.zero;
        markerRoot.anchorMax = Vector2.one;
        markerRoot.offsetMin = markerRoot.offsetMax = Vector2.zero;
    }

    void Open()
    {
        IsOpen = true;
        HKInput.Blocked = true;
        Time.timeScale = 0f;
        RevealAround(player.position);
        if (dirty || texture == null) RebuildTexture();
        mapImage.texture = texture;
        FitToRevealed();
        BuildMarkers();
        RegionZone here = ZoneAt(player.position);
        title.text = "HARİTA — " + (here != null ? here.regionName : "UNUTULMUŞ YOL");
        canvasGO.SetActive(true);
        SoundFX.Play(Sfx.MapOpen, 1f, 0f);
    }

    void Close()
    {
        IsOpen = false;
        closedFrame = Time.frameCount;
        canvasGO.SetActive(false);
        Time.timeScale = 1f;
        SoundFX.Play(Sfx.MapOpen, 0.6f, 0f);
        StartCoroutine(UnblockNextFrame());
    }

    System.Collections.IEnumerator UnblockNextFrame()
    {
        yield return null;
        if (!IsOpen && !GameMenu.IsOpen) HKInput.Blocked = false;
    }

    RectInt view; // haritada gösterilen karo alanı (sadece açılmış odalar + kenar)

    // Sadece gezilen kısmı ekrana sığdırır (keşfettikçe harita büyür)
    void FitToRevealed()
    {
        int minX = width, minY = height, maxX = -1, maxY = -1;
        for (int ry = 0; ry < roomsY; ry++)
        for (int rx = 0; rx < roomsX; rx++)
        {
            if (!revealed[ry * roomsX + rx]) continue;
            minX = Mathf.Min(minX, rx * roomSize.x);
            minY = Mathf.Min(minY, ry * roomSize.y);
            maxX = Mathf.Max(maxX, Mathf.Min(width, (rx + 1) * roomSize.x));
            maxY = Mathf.Max(maxY, Mathf.Min(height, (ry + 1) * roomSize.y));
        }
        if (maxX < 0) { minX = 0; minY = 0; maxX = width; maxY = height; }
        const int pad = 2;
        minX = Mathf.Max(0, minX - pad);
        minY = Mathf.Max(0, minY - pad);
        maxX = Mathf.Min(width, maxX + pad);
        maxY = Mathf.Min(height, maxY + pad);
        view = new RectInt(minX, minY, maxX - minX, maxY - minY);

        mapImage.uvRect = new Rect((float)view.x / width, (float)view.y / height,
                                   (float)view.width / width, (float)view.height / height);
        float scale = Mathf.Min(1700f / view.width, 820f / view.height, 40f);
        ((RectTransform)mapImage.transform).sizeDelta = new Vector2(view.width * scale, view.height * scale);
    }

    void BuildMarkers()
    {
        foreach (Image m in markers) if (m != null) Destroy(m.gameObject);
        markers.Clear();

        foreach (Bench b in FindObjectsByType<Bench>()) AddMarker(b.transform.position, BenchColor, 16f, false);
        foreach (Merchant m in FindObjectsByType<Merchant>()) AddMarker(m.transform.position + Vector3.up, MerchantColor, 16f, false);
        foreach (LostMoneyCache c in FindObjectsByType<LostMoneyCache>()) AddMarker(c.transform.position, CacheColor, 18f, true);
        playerMarker = AddMarker(player.position, PlayerColor, 20f, true, true);
    }

    Image AddMarker(Vector3 worldPos, Color color, float size, bool round, bool always = false)
    {
        Vector2 tile = WorldToTile(worldPos);
        if (!always && !IsRevealedTile(Mathf.FloorToInt(tile.x), Mathf.FloorToInt(tile.y))) return null;

        var go = new GameObject("Marker", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(markerRoot, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2((tile.x - view.x) / view.width, (tile.y - view.y) / view.height);
        rt.sizeDelta = Vector2.one * size;
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        if (round) img.sprite = MoneyCoin.CoinSprite;
        markers.Add(img);
        return img;
    }

    // Oyuncu işareti nabız gibi atar
    void UpdateMarkers()
    {
        if (playerMarker == null) return;
        float s = 1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.25f;
        playerMarker.rectTransform.localScale = Vector3.one * s;
    }

    Text CreateText(string content, int size, Vector2 position, Vector2 box)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(canvasGO.transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = box;
        var text = go.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.raycastTarget = false;
        text.text = content;
        return text;
    }
}
