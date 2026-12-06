using System.Collections;
using UnityEngine;

// Bölümün sonu: kristal kalp. Etrafında mühürler döner; her boss yenildiğinde bir mühür kırılır (söner).
// Tüm mühürler kırılınca kalbe dokunmak oyunu bitirir. Mühürler kırılmadan dokunursan ipucu verir.
[RequireComponent(typeof(Collider2D))]
public class EndingShrine : MonoBehaviour
{
    public string endingTitle = "KRİSTAL KALP";
    [TextArea]
    public string endingStory = "Gece Yolcusu mağaraların en derinindeki kristal kalbe ulaştı.\n" +
                                "Kalp yeniden atmaya başladı ve diyarın unutulmuş ışığı geri döndü.";
    public float bobAmplitude = 0.2f;
    public float bobSpeed = 1.5f;

    [Header("Mühürler")]
    [Tooltip("Kalbi açmak için yenilmesi gereken boss'lar (Guardian = Kabuk Muhafız)")]
    public string[] requiredBosses = { "Guardian", "StormEye" };
    [Tooltip("Mühür eksikken gösterilen ipuçları (requiredBosses ile aynı sırada)")]
    public string[] sealHints =
    {
        "Kabuk Muhafız'ı yen.",
        "Kristal Mağaraların en sağındaki büyük salonda, duvara tırman: yukarıda Fırtına Kuleleri var. Fırtına Gözü'nü yen."
    };

    static readonly Color SealOn = new Color(0.6f, 0.35f, 1f);
    static readonly Color SealOff = new Color(1f, 1f, 1f, 0.15f);

    Vector3 startPos;
    Vector3 baseScale;
    bool reached;
    float nextHintTime;
    Transform[] seals;

    void Start()
    {
        startPos = transform.position;
        baseScale = transform.localScale;
        CreateSeals();
    }

    void CreateSeals()
    {
        seals = new Transform[requiredBosses.Length];
        for (int i = 0; i < seals.Length; i++)
        {
            var go = new GameObject("Seal" + i);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = MoneyCoin.CoinSprite;
            sr.sortingOrder = 5;
            go.transform.localScale = Vector3.one * 0.45f;
            seals[i] = go.transform;
        }
        RefreshSeals();
    }

    void RefreshSeals()
    {
        for (int i = 0; i < seals.Length; i++)
        {
            bool broken = SaveGame.IsBossDefeated(requiredBosses[i]);
            seals[i].GetComponent<SpriteRenderer>().color = broken ? SealOff : SealOn;
        }
    }

    int RemainingSeals()
    {
        int n = 0;
        foreach (string id in requiredBosses) if (!SaveGame.IsBossDefeated(id)) n++;
        return n;
    }

    // Kalp gibi atar ve süzülür, mühürler etrafında döner
    void Update()
    {
        if (reached) return;
        float beat = 1f + 0.08f * Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.time * 2.2f)), 8f);
        transform.localScale = baseScale * beat;
        transform.position = startPos + Vector3.up * Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;

        if (seals == null) return;
        for (int i = 0; i < seals.Length; i++)
        {
            float a = Time.time * 1.2f + i * Mathf.PI * 2f / seals.Length;
            seals[i].position = transform.position + new Vector3(Mathf.Cos(a) * 1.3f, Mathf.Sin(a) * 0.6f, 0f);
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (reached) return;
        PlayerMovement movement = other.GetComponent<PlayerMovement>();
        if (movement == null) return;

        RefreshSeals();
        if (RemainingSeals() > 0)
        {
            if (Time.time < nextHintTime) return;
            nextHintTime = Time.time + 5f;
            PlayerHealth health = other.GetComponent<PlayerHealth>();
            if (health != null) health.ShowMessage(SealMessage());
            SoundFX.Play(Sfx.Clink, 0.8f, 0f);
            HitFeedback.Shake(0.1f, 0.15f);
            return;
        }

        reached = true;
        StartCoroutine(EndRoutine(movement));
    }

    string SealMessage()
    {
        int remaining = RemainingSeals();
        string msg = "Kristal kalbi " + requiredBosses.Length + " mühür sarıyor, " + remaining + " tanesi hâlâ sağlam.";
        for (int i = 0; i < requiredBosses.Length; i++)
        {
            if (SaveGame.IsBossDefeated(requiredBosses[i])) continue;
            if (i < sealHints.Length) msg += "\n" + sealHints[i];
            break;
        }
        return msg;
    }

    IEnumerator EndRoutine(PlayerMovement movement)
    {
        movement.Frozen = true;
        SaveGame.RecordFlag("GameCompleted");
        foreach (Transform s in seals) if (s != null) Destroy(s.gameObject);

        SoundFX.Play(Sfx.Pickup, 1f, 0f);
        SoundFX.Play(Sfx.Bench, 1f, 0f);
        for (int i = 0; i < 6; i++)
        {
            HitFeedback.Sparks(transform.position, Random.insideUnitCircle, 12, new Color(1f, 0.8f, 0.95f), 9f, 180f, 0.25f);
            HitFeedback.Shake(0.1f + i * 0.05f, 0.2f);
            transform.localScale = baseScale * (1f + i * 0.15f);
            yield return new WaitForSeconds(0.2f);
        }
        HitFeedback.Sparks(transform.position, Vector2.up, 40, Color.white, 15f, 180f, 0.35f);
        SoundFX.Play(Sfx.BossSlam, 1f, 0f);
        GetComponent<SpriteRenderer>().enabled = false;

        yield return new WaitForSeconds(1.2f);
        GameMenu.ShowEnding(endingTitle, endingStory);
    }
}
