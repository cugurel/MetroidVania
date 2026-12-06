using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Tüccar: yanındayken W / ↑ ile alışveriş menüsü açılır.
// Satılanlar: maske parçası (can +1), kılıç bileme (hasar +1), tılsım çentiği ve tılsımlar.
// Alınanlar kayda geçer, tekrar satılmaz.
[RequireComponent(typeof(BoxCollider2D))]
public class Merchant : MonoBehaviour
{
    public string merchantName = "GEZGİN TÜCCAR";
    public int[] maskPrices = { 150, 300 };
    public int[] swordPrices = { 250, 500 };
    public int[] notchPrices = { 200, 400 };

    [TextArea]
    public string greeting = "Hoş geldin yolcu. Akçen varsa malım var.";

    static Sprite sprite;

    PlayerHealth playerInside;
    SpriteRenderer sr;
    Light2D lantern;
    Vector3 baseScale;

    // Kodla çizilmiş piksel figür: kapüşonlu tüccar, sırtında çanta, elinde fenerli asa
    static readonly string[] Art =
    {
        ".................m",
        "......hhhh......lll",
        ".....hhhhhh.....lLl",
        "....hhhhhhhh....lll",
        "...bhhkkkkkhh....m",
        "..bbhkkekkekh....m",
        "..bbhkkkkkkkh....m",
        ".bbbhhkkkkkhh....m",
        ".bbbbhhhhhhhcc...m",
        ".bbsbcccccccccc..m",
        ".bbsbccccccccccaam",
        ".bbsbcccccccccc..m",
        ".bbbbcccccccccc..m",
        ".bbbbcccdcccccc..m",
        ".bbbbcccdcccccc..m",
        "..bbbcccdcccccc..m",
        "..bbccccdccccccc.m",
        "...cccccdccccccc.m",
        "...cccccdcccccccc.m",
        "..ccccccdccccccccm",
        "..cccccccccccccccm",
        "..cccccccccccccccm",
        "...ff.......ff...m",
        "...ff.......ff...m",
    };

    static Color ArtColor(char c)
    {
        switch (c)
        {
            case 'h': return new Color(0.2f, 0.16f, 0.26f);
            case 'c': return new Color(0.33f, 0.25f, 0.38f);
            case 'd': return new Color(0.24f, 0.18f, 0.28f);
            case 'k': return new Color(0.03f, 0.03f, 0.05f);
            case 'e': return new Color(1f, 0.85f, 0.4f);
            case 'b': return new Color(0.5f, 0.34f, 0.2f);
            case 's': return new Color(0.3f, 0.2f, 0.12f);
            case 'a': return new Color(0.28f, 0.2f, 0.32f);
            case 'm': return new Color(0.42f, 0.32f, 0.22f);
            case 'l': return new Color(0.55f, 0.5f, 0.45f);
            case 'L': return new Color(1f, 0.85f, 0.45f);
            case 'f': return new Color(0.1f, 0.08f, 0.1f);
            default: return Color.clear;
        }
    }

    public static Sprite MerchantSprite
    {
        get
        {
            if (sprite != null) return sprite;
            int h = Art.Length, w = 0;
            foreach (string row in Art) w = Mathf.Max(w, row.Length);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int row = 0; row < h; row++)
            for (int x = 0; x < w; x++)
            {
                char c = x < Art[row].Length ? Art[row][x] : '.';
                tex.SetPixel(x, h - 1 - row, ArtColor(c));
            }
            tex.Apply();
            sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 10f);
            return sprite;
        }
    }

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = MerchantSprite;
        sr.sortingOrder = 1;
        baseScale = transform.localScale;

        var box = GetComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = new Vector2(3.5f, 2.5f);
        box.offset = new Vector2(0f, 1.2f);

        lantern = GetComponentInChildren<Light2D>();
        if (lantern == null)
        {
            var go = new GameObject("Lantern");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0.75f, 2.2f, 0f);
            lantern = go.AddComponent<Light2D>();
            lantern.lightType = Light2D.LightType.Point;
            lantern.color = new Color(1f, 0.8f, 0.45f);
            lantern.intensity = 1.3f;
            lantern.pointLightOuterRadius = 5f;
            lantern.pointLightInnerRadius = 0.4f;
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        PlayerHealth player = other.GetComponent<PlayerHealth>();
        if (player == null) return;
        playerInside = player;
        player.ShowMessage("Tüccarla alışveriş için W / ↑");
    }

    void OnTriggerExit2D(Collider2D other)
    {
        if (playerInside != null && other.gameObject == playerInside.gameObject) playerInside = null;
    }

    void Update()
    {
        // Nefes alır gibi hafifçe büyüyüp küçülür, fener titrer, oyuncuya döner
        float t = Time.time;
        transform.localScale = new Vector3(baseScale.x, baseScale.y * (1f + Mathf.Sin(t * 2f) * 0.015f), baseScale.z);
        if (lantern != null) lantern.intensity = 1.2f + Mathf.PerlinNoise(t * 3f, 0f) * 0.4f;

        PlayerWallet wallet = PlayerWallet.Instance;
        if (wallet != null) sr.flipX = wallet.transform.position.x < transform.position.x;
        if (lantern != null)
            lantern.transform.localPosition = new Vector3(sr.flipX ? -0.75f : 0.75f, 2.2f, 0f);

        if (playerInside == null || GameMenu.IsOpen) return;
        PlayerMovement movement = playerInside.GetComponent<PlayerMovement>();
        if (movement != null && movement.IsGrounded && HKInput.InteractPressed) OpenShop();
    }

    // ---------- Dükkân ----------

    void OpenShop()
    {
        SoundFX.Play(Sfx.Coin, 0.8f, 0f);
        GameMenu.ShowChoices(merchantName, () => greeting + "      Akçen: " + Money, BuildStock,
                             "↑ ↓ seç     Enter satın al     Esc ayrıl");
    }

    int Money => PlayerWallet.Instance != null ? PlayerWallet.Instance.Money : 0;

    List<MenuChoice> BuildStock()
    {
        var list = new List<MenuChoice>();
        GameObject player = playerInside != null ? playerInside.gameObject : null;
        if (player == null) return list;

        // Sıradaki maske / kılıç / çentik (biri alınınca bir sonraki daha pahalısı gelir)
        int mask = NextIndex("shop_mask_", maskPrices.Length);
        if (mask >= 0)
            AddItem(list, "Maske Parçası", "En fazla canın bir maske artar.", maskPrices[mask], "shop_mask_" + mask, () =>
            {
                playerInside.AddMaxMask();
            });

        int sword = NextIndex("shop_sword_", swordPrices.Length);
        if (sword >= 0)
            AddItem(list, "Kılıç Bileme", "Kılıcın her vuruşta bir fazla hasar verir.", swordPrices[sword], "shop_sword_" + sword, () =>
            {
                PlayerCombat combat = player.GetComponent<PlayerCombat>();
                if (combat != null) combat.damage++;
            });

        PlayerCharms charms = player.GetComponent<PlayerCharms>();
        if (charms != null)
        {
            int notch = NextIndex("shop_notch_", notchPrices.Length);
            if (notch >= 0 && charms.Notches < PlayerCharms.MaxNotches)
                AddItem(list, "Tılsım Çentiği", "Aynı anda daha çok tılsım takabilirsin (+1 çentik).", notchPrices[notch],
                        "shop_notch_" + notch, charms.AddNotch);

            foreach (CharmInfo info in PlayerCharms.All)
            {
                if (charms.Owns(info.charm) || !info.Sold) continue;
                CharmInfo c = info;
                AddItem(list, "Tılsım: " + c.name, c.description + "  (" + c.notches + " çentik)\nBankta oturunca takabilirsin.",
                        c.price, "charm_" + c.charm, () => charms.Give(c.charm));
            }
        }

        if (list.Count == 0)
            list.Add(new MenuChoice { label = "Satacak bir şeyim kalmadı.", detail = "Her şeyimi aldın yolcu. Yolun açık olsun.", dim = true });
        return list;
    }

    // Bu serideki ilk alınmamış ürünün sırası, hepsi alındıysa -1
    static int NextIndex(string prefix, int count)
    {
        for (int i = 0; i < count; i++)
            if (!SaveGame.IsCollected(prefix + i)) return i;
        return -1;
    }

    void AddItem(List<MenuChoice> list, string name, string description, int price, string id, System.Action give)
    {
        bool affordable = Money >= price;
        list.Add(new MenuChoice
        {
            label = name + "   —   " + price + " akçe",
            detail = description + (affordable ? "" : "\nYeterli akçen yok."),
            dim = !affordable,
            submit = () => Buy(name, price, id, give)
        });
    }

    void Buy(string name, int price, string id, System.Action give)
    {
        PlayerWallet wallet = PlayerWallet.Instance;
        if (playerInside == null || wallet == null || !wallet.TrySpend(price))
        {
            SoundFX.Play(Sfx.Clink, 0.6f, 0f);
            return;
        }
        give();
        SoundFX.Play(Sfx.Buy, 1f, 0f);
        SaveGame.RecordPickup(playerInside.gameObject, id); // alınanı ve oyuncunun yeni değerlerini kaydet
        playerInside.ShowMessage(name + " satın alındı.");
    }
}
