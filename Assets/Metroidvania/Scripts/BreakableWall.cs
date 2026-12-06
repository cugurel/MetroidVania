using UnityEngine;

// Kırılabilir duvar: kılıç, büyü veya kılıç dalgasıyla birkaç vuruşta kırılır, arkasındaki gizli yeri açar.
// Kırılınca kayda geçer, oyun yeniden açılınca kırık kalır.
public class BreakableWall : MonoBehaviour
{
    public int hitsToBreak = 3;
    [Tooltip("Kayıtta bu duvarı tanıyan ad (kurulum menüsü doldurur)")]
    public string saveId;

    static readonly Color DustColor = new Color(0.7f, 0.65f, 0.6f);

    int hitsTaken;
    float jitter;
    Transform[] blocks;
    Vector3[] blockPositions;

    void Start()
    {
        if (!string.IsNullOrEmpty(saveId) && SaveGame.IsCollected(saveId))
        {
            Destroy(gameObject);
            return;
        }

        blocks = new Transform[transform.childCount];
        blockPositions = new Vector3[blocks.Length];
        for (int i = 0; i < blocks.Length; i++)
        {
            blocks[i] = transform.GetChild(i);
            blockPositions[i] = blocks[i].localPosition;
        }
    }

    public void Hit(Vector2 point, Vector2 direction)
    {
        if (hitsTaken >= hitsToBreak) return;
        hitsTaken++;
        SoundFX.Play(Sfx.Crumble, transform.position);
        HitFeedback.Sparks(point, -direction, 6, DustColor, 6f, 60f, 0.15f);
        HitFeedback.Shake(0.08f, 0.08f);
        jitter = 0.15f;
        if (hitsTaken >= hitsToBreak) Break();
    }

    void Break()
    {
        foreach (Transform block in blocks)
            HitFeedback.Sparks(block.position, Random.insideUnitCircle, 10, DustColor, 8f, 180f, 0.25f);
        SoundFX.Play(Sfx.BossSlam, transform.position, 0.7f);
        SoundFX.Play(Sfx.Crumble, transform.position);
        HitFeedback.Shake(0.25f, 0.25f);
        if (!string.IsNullOrEmpty(saveId)) SaveGame.RecordFlag(saveId);
        Destroy(gameObject);
    }

    // Vurulunca kısa süre titrer
    void Update()
    {
        if (blocks == null) return;
        jitter -= Time.deltaTime;
        for (int i = 0; i < blocks.Length; i++)
            blocks[i].localPosition = blockPositions[i] + (jitter > 0f ? (Vector3)(Random.insideUnitCircle * 0.05f) : Vector3.zero);
    }
}
