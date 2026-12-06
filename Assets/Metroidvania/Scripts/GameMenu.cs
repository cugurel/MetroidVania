using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Ana menü (oyun açılınca), duraklatma menüsü (Esc / Start), oyunun son ekranı ve ekran ortasında çıkan büyük başlık kartları
// (bölge adı, boss yenildi...). Menü açıkken oyun durur ve oyun tuşları kilitlenir.
// Gezinme: ↑ ↓ (W S) seç, Enter / Boşluk / J onayla, ← → ses ayarı. Gamepad: D-pad / sol çubuk, A onayla, B geri.
// Fareyle de seçip tıklanabilir.
// Tüccar ve tılsım menüsündeki bir satır
public class MenuChoice
{
    public string label;
    [TextArea] public string detail;   // seçiliyken altta görünen açıklama
    public System.Action submit;
    public bool dim;                   // alınamaz / pahalı: soluk görünür
}

public class GameMenu : MonoBehaviour
{
    public string gameTitle = "GECE YOLCUSU";
    public string gameSubtitle = "Kabuk Diyarı";
    [Tooltip("Oyuna başlayınca ekranda beliren bölge adı")]
    public string areaName = "UNUTULMUŞ YOL";

    public static bool IsOpen { get; private set; }

    static GameMenu instance;
    static bool skipTitleOnce; // "Yeni Oyun" sahneyi yeniden yükleyince ana menüyü tekrar gösterme

    const string VolumeKey = "MasterVolume";
    const float ItemSpacing = 72f;
    static readonly Color SelectedColor = Color.white;
    static readonly Color IdleColor = new Color(1f, 1f, 1f, 0.45f);

    class MenuItem
    {
        public Text text;
        public string label;
        public System.Action submit;
        public System.Action<int> adjust; // ← → ile değiştirilebilen öğeler (ses)
        public string detail;
        public bool dim;
    }

    enum Screen { None, Title, Pause, Ending, Choices }

    Screen screen;
    Font font;
    RectTransform canvasRoot;
    GameObject panel;
    readonly List<MenuItem> items = new List<MenuItem>();
    int selected;
    float stickRepeat;
    Vector2 lastMousePosition;

    Text cardTitle;
    Text cardSubtitle;
    CanvasGroup cardGroup;
    Coroutine cardRoutine;
    int openFrame = -1;

    // Seçenek listesi ekranı (tüccar, tılsımlar)
    string choiceTitle;
    System.Func<string> choiceSubtitle;
    System.Func<List<MenuChoice>> choiceBuilder;
    System.Action choiceClosed;
    string choiceFooter;
    Text choiceDetail;

    // Domain reload kapalıyken önceki oyunun durumu kalmasın
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        IsOpen = false;
        instance = null;
        skipTitleOnce = false;
        HKInput.Blocked = false;
    }

    // ---------- Diğer scriptlerin kullandığı ----------

    // Ekranın ortasında büyük başlık (örn. boss adı / "YENİLDİ")
    public static void ShowTitleCard(string title, string subtitle)
    {
        if (instance == null) return;
        if (instance.cardRoutine != null) instance.StopCoroutine(instance.cardRoutine);
        instance.cardRoutine = instance.StartCoroutine(instance.CardRoutine(title, subtitle));
    }

    // Seçenek listesi açar (oyun durur). Bir seçenek seçilince liste yeniden oluşturulur
    // (fiyatlar, "alındı" yazıları güncellensin diye). En altta otomatik "Kapat" satırı vardır.
    public static void ShowChoices(string title, System.Func<string> subtitle, System.Func<List<MenuChoice>> build,
                                   string footer = null, System.Action onClosed = null)
    {
        if (instance == null || IsOpen) return;
        instance.choiceTitle = title;
        instance.choiceSubtitle = subtitle;
        instance.choiceBuilder = build;
        instance.choiceFooter = footer;
        instance.choiceClosed = onClosed;
        instance.OpenChoices(false);
    }

    // Oyunun sonu: başlık, kısa hikâye metni ve teşekkür
    public static void ShowEnding(string title, string story)
    {
        if (instance != null) instance.OpenEnding(title, story);
    }

    // ---------- Kurulum ----------

    void Awake()
    {
        instance = this;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        SoundFX.MasterVolume = PlayerPrefs.GetFloat(VolumeKey, SoundFX.MasterVolume);
        BuildCanvas();
        if (GetComponent<WorldMap>() == null && FindAnyObjectByType<WorldMap>() == null) gameObject.AddComponent<WorldMap>();

        if (skipTitleOnce)
        {
            skipTitleOnce = false;
            ShowTitleCard(areaName, gameSubtitle);
        }
        else
        {
            OpenTitle();
        }
    }

    void OnDestroy()
    {
        if (instance != this) return;
        instance = null;
        IsOpen = false;
        HKInput.Blocked = false;
        Time.timeScale = 1f;
    }

    void BuildCanvas()
    {
        var go = new GameObject("MenuCanvas", typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(transform, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100; // HUD'un üstünde
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasRoot = (RectTransform)go.transform;

        // Başlık kartı (menüden bağımsız, oyun sırasında da görünür)
        var card = new GameObject("TitleCard", typeof(RectTransform), typeof(CanvasGroup));
        card.transform.SetParent(canvasRoot, false);
        Stretch((RectTransform)card.transform);
        cardGroup = card.GetComponent<CanvasGroup>();
        cardGroup.alpha = 0f;
        cardGroup.blocksRaycasts = false;
        cardTitle = CreateText(card.transform, "", 84, new Vector2(0f, 60f), new Vector2(1600f, 120f));
        cardSubtitle = CreateText(card.transform, "", 34, new Vector2(0f, -30f), new Vector2(1600f, 60f));
        cardSubtitle.color = new Color(1f, 1f, 1f, 0.75f);
    }

    // ---------- Ekranlar ----------

    void OpenTitle()
    {
        Open(Screen.Title, 0.94f);

        CreateText(panel.transform, gameTitle, 110, new Vector2(0f, 250f), new Vector2(1600f, 150f));
        Text sub = CreateText(panel.transform, "— " + gameSubtitle + " —", 36, new Vector2(0f, 160f), new Vector2(1600f, 60f));
        sub.color = new Color(0.75f, 0.85f, 1f, 0.8f);

        if (SaveGame.Exists)
        {
            AddItem("Devam Et", StartPlaying);
            AddItem("Yeni Oyun", NewGame);
        }
        else
        {
            AddItem("Oyuna Başla", StartPlaying);
        }
        AddItem("Çıkış", Quit);

        AddFooter("↑ ↓ seç     Enter onayla");
        Select(0);
    }

    void OpenPause()
    {
        Open(Screen.Pause, 0.75f);

        CreateText(panel.transform, "DURAKLATILDI", 72, new Vector2(0f, 230f), new Vector2(1600f, 110f));

        AddItem("Devam Et", Close);
        AddItem(VolumeLabel(), () => ChangeVolume(1, true), ChangeVolume);
        AddItem("Ana Menü", ReloadScene);
        AddItem("Oyundan Çık", Quit);

        AddFooter("Oyun banka oturunca, yetenek alınca ve boss yenilince otomatik kaydedilir.\n" +
                  "↑ ↓ seç     ← → ses     Enter onayla     Esc devam");
        Select(0);
    }

    void OpenEnding(string title, string story)
    {
        if (cardRoutine != null) StopCoroutine(cardRoutine);
        cardGroup.alpha = 0f;
        Open(Screen.Ending, 0.97f);

        CreateText(panel.transform, title, 90, new Vector2(0f, 300f), new Vector2(1600f, 130f));
        Text body = CreateText(panel.transform, story, 32, new Vector2(0f, 170f), new Vector2(1400f, 140f));
        body.color = new Color(0.8f, 0.88f, 1f, 0.9f);
        body.horizontalOverflow = HorizontalWrapMode.Wrap;
        Text thanks = CreateText(panel.transform, "— Oynadığın için teşekkürler —", 30, new Vector2(0f, 80f), new Vector2(1600f, 50f));
        thanks.color = new Color(1f, 1f, 1f, 0.6f);

        AddItem("Ana Menü", ReloadScene);
        AddItem("Çıkış", Quit);
        Select(0);
    }

    void OpenChoices(bool keepSelection)
    {
        int keep = selected;
        Open(Screen.Choices, 0.85f);

        CreateText(panel.transform, choiceTitle, 64, new Vector2(0f, 360f), new Vector2(1600f, 90f));
        if (choiceSubtitle != null)
        {
            Text sub = CreateText(panel.transform, choiceSubtitle(), 32, new Vector2(0f, 290f), new Vector2(1600f, 50f));
            sub.color = new Color(1f, 0.88f, 0.55f);
        }

        foreach (MenuChoice c in choiceBuilder())
        {
            MenuChoice choice = c;
            AddItem(choice.label, () =>
            {
                if (choice.submit != null) choice.submit();
                if (screen == Screen.Choices) OpenChoices(true);
            });
            items[items.Count - 1].detail = choice.detail;
            items[items.Count - 1].dim = choice.dim;
        }
        AddItem("Kapat", CloseChoices);

        choiceDetail = CreateText(panel.transform, "", 28, new Vector2(0f, -300f), new Vector2(1300f, 100f));
        choiceDetail.horizontalOverflow = HorizontalWrapMode.Wrap;
        choiceDetail.color = new Color(0.8f, 0.88f, 1f, 0.9f);

        AddFooter(choiceFooter ?? "↑ ↓ seç     Enter onayla     Esc kapat");
        Select(keepSelection ? Mathf.Min(keep, items.Count - 1) : 0);
    }

    void CloseChoices()
    {
        Close();
        System.Action closed = choiceClosed;
        choiceClosed = null;
        if (closed != null) closed();
    }

    void Open(Screen s, float backgroundAlpha)
    {
        ClearPanel();
        openFrame = Time.frameCount;
        screen = s;
        IsOpen = true;
        HKInput.Blocked = true;
        Time.timeScale = 0f;

        panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvasRoot, false);
        panel.transform.SetAsFirstSibling(); // başlık kartı menünün üstünde kalsın
        Stretch((RectTransform)panel.transform);
        var bg = panel.GetComponent<Image>();
        bg.color = new Color(0.02f, 0.03f, 0.07f, backgroundAlpha);
    }

    void Close()
    {
        ClearPanel();
        screen = Screen.None;
        IsOpen = false;
        Time.timeScale = 1f;
        // Onaylamak için basılan tuş (J, Boşluk) aynı karede oyunda saldırı/zıplama yapmasın
        StartCoroutine(UnblockNextFrame());
    }

    IEnumerator UnblockNextFrame()
    {
        yield return null;
        if (!IsOpen) HKInput.Blocked = false;
    }

    void ClearPanel()
    {
        if (panel != null) Destroy(panel);
        panel = null;
        items.Clear();
        choiceDetail = null;
    }

    // ---------- Menü eylemleri ----------

    void StartPlaying()
    {
        Close();
        ShowTitleCard(areaName, gameSubtitle);
    }

    void NewGame()
    {
        SaveGame.Delete();
        skipTitleOnce = true;
        ReloadScene();
    }

    void ReloadScene()
    {
        IsOpen = false;
        HKInput.Blocked = false;
        Time.timeScale = 1f;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
        else SceneManager.LoadScene(scene.name);
    }

    void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // dir: +1 / -1. wrap: sona gelince başa dön (Enter ile değiştirirken)
    void ChangeVolume(int dir, bool wrap)
    {
        int percent = Mathf.RoundToInt(SoundFX.MasterVolume * 10f) * 10 + dir * 10;
        if (wrap && percent > 100) percent = 0;
        percent = Mathf.Clamp(percent, 0, 100);
        SoundFX.MasterVolume = percent / 100f;
        PlayerPrefs.SetFloat(VolumeKey, SoundFX.MasterVolume);
        PlayerPrefs.Save();
        SoundFX.Play(Sfx.Hit, 0.8f, 0f); // yeni ses seviyesini duyur

        MenuItem item = items[selected];
        item.label = VolumeLabel();
        Refresh();
    }

    void ChangeVolume(int dir)
    {
        ChangeVolume(dir, false);
    }

    static string VolumeLabel()
    {
        return "Ses: %" + Mathf.RoundToInt(SoundFX.MasterVolume * 100f);
    }

    // ---------- Girdi ----------

    void Update()
    {
        if (screen == Screen.None)
        {
            if (HKInput.PausePressed && !WorldMap.IsOpen && !WorldMap.ClosedThisFrame) OpenPause();
            return;
        }

        // Menüyü açan tuş (W, J...) aynı karede menüde de işlenmesin
        if (Time.frameCount == openFrame) return;

        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;

        int move = 0;
        int adjust = 0;
        bool submit = false;
        bool back = false;

        if (kb != null)
        {
            if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) move = -1;
            if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) move = 1;
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) adjust = -1;
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) adjust = 1;
            submit |= kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame
                      || kb.spaceKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame;
            back |= kb.escapeKey.wasPressedThisFrame;
        }
        if (pad != null)
        {
            if (pad.dpad.up.wasPressedThisFrame) move = -1;
            if (pad.dpad.down.wasPressedThisFrame) move = 1;
            if (pad.dpad.left.wasPressedThisFrame) adjust = -1;
            if (pad.dpad.right.wasPressedThisFrame) adjust = 1;
            submit |= pad.buttonSouth.wasPressedThisFrame;
            back |= pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame;

            // Sol çubuk: basılı tutunca tekrar et
            float y = pad.leftStick.y.ReadValue();
            stickRepeat -= Time.unscaledDeltaTime;
            if (Mathf.Abs(y) < 0.5f) stickRepeat = 0f;
            else if (stickRepeat <= 0f)
            {
                move = y > 0f ? -1 : 1;
                stickRepeat = 0.25f;
            }
        }

        HandleMouse(ref submit);

        if (items.Count == 0) return;
        if (move != 0)
        {
            Select((selected + move + items.Count) % items.Count);
            SoundFX.Play(Sfx.Land, 0.5f, 0f);
        }
        if (adjust != 0 && items[selected].adjust != null) items[selected].adjust(adjust);

        if (submit)
        {
            SoundFX.Play(Sfx.Swing, 0.7f, 0f);
            items[selected].submit();
        }
        else if (back && screen == Screen.Pause)
        {
            Close();
        }
        else if (back && screen == Screen.Choices)
        {
            CloseChoices();
        }
    }

    void HandleMouse(ref bool submit)
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        Vector2 pos = mouse.position.ReadValue();
        bool moved = (pos - lastMousePosition).sqrMagnitude > 1f;
        lastMousePosition = pos;

        for (int i = 0; i < items.Count; i++)
        {
            if (!RectTransformUtility.RectangleContainsScreenPoint(items[i].text.rectTransform, pos, null)) continue;
            if (moved && i != selected) Select(i);
            if (mouse.leftButton.wasPressedThisFrame)
            {
                Select(i);
                submit = true;
            }
            return;
        }
    }

    // ---------- Arayüz yardımcıları ----------

    void AddItem(string label, System.Action submit, System.Action<int> adjust = null)
    {
        bool list = screen == Screen.Choices;
        float y = list ? 200f - items.Count * 58f : (screen == Screen.Ending ? -60f : 30f) - items.Count * ItemSpacing;
        Text text = CreateText(panel.transform, label, list ? 36 : 44, new Vector2(0f, y), new Vector2(list ? 1200f : 700f, list ? 54f : 64f));
        items.Add(new MenuItem { text = text, label = label, submit = submit, adjust = adjust });
    }

    void AddFooter(string message)
    {
        Text t = CreateText(panel.transform, message, 24, new Vector2(0f, -400f), new Vector2(1600f, 80f));
        t.color = new Color(1f, 1f, 1f, 0.4f);
    }

    void Select(int index)
    {
        selected = index;
        Refresh();
    }

    void Refresh()
    {
        for (int i = 0; i < items.Count; i++)
        {
            bool on = i == selected;
            items[i].text.text = on ? "»   " + items[i].label + "   «" : items[i].label;
            items[i].text.color = items[i].dim ? (on ? new Color(1f, 0.6f, 0.6f, 0.8f) : new Color(1f, 1f, 1f, 0.22f))
                                               : (on ? SelectedColor : IdleColor);
        }
        if (choiceDetail != null && selected < items.Count) choiceDetail.text = items[selected].detail ?? "";
    }

    // Kart: yavaşça belirir, bir süre kalır, söner (oyun donukken de çalışır)
    IEnumerator CardRoutine(string title, string subtitle)
    {
        cardTitle.text = title;
        cardSubtitle.text = subtitle;
        for (float t = 0f; t < 0.8f; t += Time.unscaledDeltaTime)
        {
            cardGroup.alpha = t / 0.8f;
            yield return null;
        }
        cardGroup.alpha = 1f;
        yield return new WaitForSecondsRealtime(2.2f);
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime)
        {
            cardGroup.alpha = 1f - t;
            yield return null;
        }
        cardGroup.alpha = 0f;
        cardRoutine = null;
    }

    Text CreateText(Transform parent, string content, int size, Vector2 position, Vector2 boxSize)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = boxSize;
        var text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        text.text = content;
        return text;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
