using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Ekrandaki arayüz: ruh küresi, maske canlar ve mesajlar.
public class HUD : MonoBehaviour
{
    public PlayerHealth player;

    [Header("Maskeler")]
    public Sprite maskSprite;
    public RectTransform maskContainer;
    public Vector2 maskSize = new Vector2(44f, 55f);
    public Color maskFullColor = Color.white;
    public Color maskEmptyColor = new Color(1f, 1f, 1f, 0.15f);

    [Header("Ruh küresi")]
    public Image soulFill;

    [Header("Mesaj")]
    public Text messageText;
    public float messageDuration = 3.5f;

    [Header("Yetenekler (boş bırakılırsa otomatik oluşturulur)")]
    public Text abilitiesText;

    // Kontroller yazısına eklenen büyü tuşları
    public const string SpellControls = "Büyü (ruh harcar): L   (W/S ile yukarı/aşağı)\n" +
                                        "Güçlü kesik: J basılı tut, bırak";
    public const string PauseControls = "Duraklat: Esc";
    public const string MapControls = "Harita: M";

    readonly List<Image> masks = new List<Image>();
    PlayerWallet wallet;
    Text moneyText;
    float shownMoney;
    float moneyPulse;
    Coroutine messageRoutine;
    PlayerMovement movement;
    int lastAbilityState = -1;

    void Start()
    {
        if (messageText != null) messageText.text = "";
        AddSpellControls();
        if (player == null) return;

        movement = player.GetComponent<PlayerMovement>();
        if (abilitiesText == null) abilitiesText = CreateAbilitiesText();

        player.OnChanged += Refresh;
        player.OnMessage += ShowMessage;
        Refresh();

        wallet = player.GetComponent<PlayerWallet>();
        if (wallet != null)
        {
            moneyText = CreateMoneyText();
            shownMoney = wallet.Money;
        }
    }

    void Update()
    {
        UpdateMoney();
        if (movement == null || abilitiesText == null) return;

        // Sadece bir yetenek değişince yazıyı yenile
        int state = (movement.canDash ? 1 : 0) | (movement.canWallJump ? 2 : 0) | (movement.canDoubleJump ? 4 : 0)
                    | (movement.canShadowDash ? 8 : 0);
        if (state == lastAbilityState) return;
        lastAbilityState = state;

        abilitiesText.text =
            AbilityLabel("Dash [K]", movement.canDash, "#9fb3ff") + "     " +
            AbilityLabel("Duvar Zıplama", movement.canWallJump, "#ffb366") + "     " +
            AbilityLabel("Çift Zıplama", movement.canDoubleJump, "#99ffcc") + "     " +
            AbilityLabel("Gölge Atılışı", movement.canShadowDash, "#b38cff");
    }

    // Eski sahnelerde kontroller yazısında büyüler yoksa ekle
    void AddSpellControls()
    {
        Transform t = transform.Find("Controls");
        Text controls = t != null ? t.GetComponent<Text>() : null;
        if (controls == null) return;
        if (!controls.text.Contains("Büyü")) controls.text += "\n" + SpellControls;
        if (!controls.text.Contains("Duraklat")) controls.text += "\n" + PauseControls;
        if (!controls.text.Contains("Harita")) controls.text += "\n" + MapControls;
        RectTransform rt = controls.rectTransform;
        rt.sizeDelta = new Vector2(rt.sizeDelta.x, Mathf.Max(rt.sizeDelta.y, 340f));
    }

    // Alınan yetenek renkli, alınmayan "???" olarak görünür
    static string AbilityLabel(string name, bool unlocked, string color)
    {
        return unlocked ? "<color=" + color + ">" + name + "</color>" : "<color=#ffffff40>???</color>";
    }

    // Para sayacı: değişince sayı hızla sayar ve büyüyüp küçülür
    void UpdateMoney()
    {
        if (wallet == null || moneyText == null) return;
        if (Mathf.Abs(shownMoney - wallet.Money) > 0.01f)
        {
            float speed = Mathf.Max(20f, Mathf.Abs(wallet.Money - shownMoney) * 4f);
            shownMoney = Mathf.MoveTowards(shownMoney, wallet.Money, speed * Time.unscaledDeltaTime);
            moneyPulse = 1f;
        }
        moneyPulse = Mathf.MoveTowards(moneyPulse, 0f, Time.unscaledDeltaTime * 4f);
        moneyText.text = Mathf.RoundToInt(shownMoney).ToString();
        moneyText.transform.parent.localScale = Vector3.one * (1f + moneyPulse * 0.12f);
    }

    Text CreateMoneyText()
    {
        var root = new GameObject("Money", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        var rt = (RectTransform)root.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(40f, -165f);
        rt.sizeDelta = new Vector2(220f, 40f);

        var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        icon.transform.SetParent(root.transform, false);
        var irt = (RectTransform)icon.transform;
        irt.anchorMin = irt.anchorMax = new Vector2(0f, 0.5f);
        irt.pivot = new Vector2(0f, 0.5f);
        irt.anchoredPosition = Vector2.zero;
        irt.sizeDelta = new Vector2(30f, 30f);
        Image img = icon.GetComponent<Image>();
        img.sprite = MoneyCoin.CoinSprite;
        img.color = new Color(1f, 0.82f, 0.35f);
        img.raycastTarget = false;

        var label = new GameObject("Amount", typeof(RectTransform), typeof(Text));
        label.transform.SetParent(root.transform, false);
        var lrt = (RectTransform)label.transform;
        lrt.anchorMin = lrt.anchorMax = new Vector2(0f, 0.5f);
        lrt.pivot = new Vector2(0f, 0.5f);
        lrt.anchoredPosition = new Vector2(42f, 0f);
        lrt.sizeDelta = new Vector2(180f, 40f);
        var text = label.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 30;
        text.alignment = TextAnchor.MiddleLeft;
        text.color = new Color(1f, 0.92f, 0.7f);
        text.raycastTarget = false;
        return text;
    }

    Text CreateAbilitiesText()
    {
        var go = new GameObject("Abilities", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(transform, false);

        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(160f, -120f);
        rt.sizeDelta = new Vector2(1300f, 40f);

        var text = go.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 24;
        text.supportRichText = true;
        text.alignment = TextAnchor.UpperLeft;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }

    void OnDestroy()
    {
        if (player == null) return;
        player.OnChanged -= Refresh;
        player.OnMessage -= ShowMessage;
    }

    // Maske sayısı artabilir (maske parçası, kayıttan yükleme): eksik maske resimlerini ekle
    void EnsureMasks()
    {
        while (masks.Count < player.maxMasks)
        {
            var go = new GameObject("Mask" + masks.Count, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(maskContainer, false);
            ((RectTransform)go.transform).sizeDelta = maskSize;
            Image img = go.GetComponent<Image>();
            img.sprite = maskSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            masks.Add(img);
        }
    }

    void Refresh()
    {
        EnsureMasks();
        for (int i = 0; i < masks.Count; i++)
            masks[i].color = i < player.Masks ? maskFullColor : maskEmptyColor;

        if (soulFill != null)
            soulFill.fillAmount = player.Soul / (float)player.maxSoul;
    }

    public void ShowMessage(string message)
    {
        if (messageText == null) return;
        if (messageRoutine != null) StopCoroutine(messageRoutine);
        messageRoutine = StartCoroutine(MessageRoutine(message));
    }

    IEnumerator MessageRoutine(string message)
    {
        messageText.text = message;
        yield return new WaitForSecondsRealtime(messageDuration);
        messageText.text = "";
    }
}
