using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Fırtına Gözü: Fırtına Kulelerinin uçan boss'u. Yerçekimi yok, arenada süzülür.
// Saldırılar:
//  - Pike: titreyip parlar, sonra oyuncunun olduğu yere dalar; yere çarpınca şok dalgası
//  - Halka: etrafına mermi halkası saçar (öfkeliyken iki halka)
//  - Dolu: tavana çıkar, gökten taş yağdırır
// Canı yarıya inince öfkelenir: kızarır, hızlanır, saldırıları sertleşir.
[RequireComponent(typeof(EnemyHealth))]
[RequireComponent(typeof(Rigidbody2D))]
public class StormEyeBoss : BossBase
{
    [Header("Hareket")]
    public float hoverHeight = 5f;
    public float moveSpeed = 5f;

    [Header("Pike")]
    public float diveSpeed = 15f;
    public float diveWarnTime = 0.85f;
    public float shockwaveSpeed = 7f;
    public float shockwaveRange = 12f;

    [Header("Halka")]
    public Sprite projectileSprite;
    public int ringCount = 8;
    public float projectileSpeed = 5f;

    [Header("Dolu")]
    public int hailCount = 5;

    [Header("Öfke")]
    [Range(0f, 1f)] public float rageAt = 0.5f;
    public float rageSpeedMultiplier = 1.15f;
    public Color rageColor = new Color(1f, 0.5f, 0.55f);

    [Header("Arena (kurulum menüsü doldurur)")]
    public float arenaMinX;
    public float arenaMaxX;
    public float arenaFloorY;
    public float arenaCeilingY;

    public bool IsAwake { get; private set; }
    public bool IsEnraged { get; private set; }

    Rigidbody2D rb;
    SpriteRenderer sr;
    Collider2D col;
    Light2D glow;
    Vector3 startPosition;
    Vector3 baseScale;
    Color normalColor = Color.white;
    int lastAttack = -1;
    float wobble;
    readonly List<GameObject> spawned = new List<GameObject>();

    float Speed => IsEnraged ? rageSpeedMultiplier : 1f;

    Vector2 PlayerPos => PlayerMovement.Instance != null ? (Vector2)PlayerMovement.Instance.transform.position : rb.position;

    void Awake()
    {
        if (displayName == "BOSS") displayName = "FIRTINA GÖZÜ";
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();
        glow = GetComponentInChildren<Light2D>();
        Health = GetComponent<EnemyHealth>();
        Health.destroyOnDeath = false;
        Health.knockbackTime = 0f;
        Health.OnDied += HandleDied;
        if (sr != null) normalColor = sr.color;
        startPosition = transform.position;
        baseScale = transform.localScale;
    }

    void OnDestroy()
    {
        if (Health != null) Health.OnDied -= HandleDied;
    }

    public override void Wake()
    {
        if (IsAwake || Health.IsDead) return;
        IsAwake = true;
        StartCoroutine(Brain());
    }

    public override void ResetBoss()
    {
        StopAllCoroutines();
        ClearSpawned();
        gameObject.SetActive(true);
        Health.Revive();
        Health.SetBaseColor(normalColor);
        IsAwake = false;
        IsEnraged = false;
        lastAttack = -1;
        transform.localScale = baseScale;
        transform.rotation = Quaternion.identity;
        rb.position = startPosition;
        transform.position = startPosition;
    }

    void ClearSpawned()
    {
        foreach (GameObject go in spawned) if (go != null) Destroy(go);
        spawned.Clear();
    }

    // Uyurken ve dövüşte hafifçe süzülür, göz gibi nabız atar
    void Update()
    {
        if (Health.IsDead) return;
        wobble += Time.deltaTime;
        float pulse = 1f + Mathf.Sin(wobble * (IsEnraged ? 9f : 5f)) * 0.04f;
        transform.localScale = baseScale * pulse;
        if (glow != null) glow.intensity = (IsEnraged ? 1.3f : 0.9f) + Mathf.Sin(wobble * 7f) * 0.2f;
        if (!IsAwake) transform.position = startPosition + Vector3.up * Mathf.Sin(wobble * 1.5f) * 0.3f;
    }

    // ---------- Beyin ----------

    IEnumerator Brain()
    {
        // Uyanış: kükrer ve yükselir
        SoundFX.Play(Sfx.BossRoar, 1f, 0f);
        HitFeedback.Shake(0.4f, 0.6f);
        yield return MoveTo(new Vector2(rb.position.x, arenaFloorY + hoverHeight), 0.8f);

        while (!Health.IsDead)
        {
            CheckRage();
            yield return Hover(Random.Range(1.8f, 2.6f) / Speed); // saldırılar arası nefes alma payı

            int attack;
            do attack = Random.Range(0, 3); while (attack == lastAttack);
            lastAttack = attack;

            if (attack == 0)
            {
                yield return Dive();
                if (IsEnraged) yield return Dive();
            }
            else if (attack == 1) yield return Ring();
            else yield return Hail();
        }
    }

    void CheckRage()
    {
        if (IsEnraged || Health.HealthFraction > rageAt) return;
        IsEnraged = true;
        Health.SetBaseColor(rageColor);
        SoundFX.Play(Sfx.BossRoar, 1f, 0f);
        HitFeedback.Shake(0.5f, 0.5f);
        HitFeedback.Sparks(rb.position, Vector2.up, 25, rageColor, 10f, 180f, 0.3f);
    }

    // Oyuncunun üstünde dalgalanarak dolaşır
    IEnumerator Hover(float duration)
    {
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            Vector2 target = new Vector2(PlayerPos.x + Mathf.Sin(Time.time * 1.7f) * 3f,
                                         arenaFloorY + hoverHeight + Mathf.Sin(Time.time * 2.3f) * 0.8f);
            Step(Vector2.MoveTowards(rb.position, Clamp(target), moveSpeed * Speed * Time.deltaTime));
            yield return null;
        }
    }

    IEnumerator MoveTo(Vector2 target, float duration)
    {
        Vector2 from = rb.position;
        target = Clamp(target);
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            Step(Vector2.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t / duration)));
            yield return null;
        }
        Step(target);
    }

    // Titreyip parlar, sonra oyuncuya dalar
    IEnumerator Dive()
    {
        Vector2 anchor = rb.position;
        for (float t = 0f; t < diveWarnTime / Speed; t += Time.deltaTime)
        {
            Step(anchor + Random.insideUnitCircle * 0.12f);
            if (sr != null) sr.color = Color.Lerp(IsEnraged ? rageColor : normalColor, Color.white, Mathf.PingPong(t * 8f, 1f));
            yield return null;
        }
        if (sr != null) sr.color = IsEnraged ? rageColor : normalColor;
        Step(anchor);

        Vector2 dir = (PlayerPos - anchor).normalized;
        if (dir.y > -0.3f) dir = new Vector2(dir.x, -0.3f).normalized; // hep biraz aşağı doğru
        SoundFX.Play(Sfx.BossSwing, 1f, 0f);

        float radius = col != null ? col.bounds.extents.y : 1f;
        for (float t = 0f; t < 1.5f; t += Time.deltaTime)
        {
            Vector2 next = rb.position + dir * diveSpeed * Speed * Time.deltaTime;
            bool hitFloor = next.y - radius <= arenaFloorY;
            bool hitSide = next.x < arenaMinX + radius || next.x > arenaMaxX - radius;
            Step(Clamp(next));
            if (hitFloor)
            {
                Slam();
                break;
            }
            if (hitSide) break;
            yield return null;
        }
        yield return new WaitForSeconds(0.7f / Speed); // yere çakılınca vurmak için zaman
        yield return MoveTo(new Vector2(rb.position.x, arenaFloorY + hoverHeight), 0.8f / Speed);
    }

    void Slam()
    {
        SoundFX.Play(Sfx.BossSlam, 1f, 0f);
        HitFeedback.Shake(0.45f, 0.35f);
        Vector2 ground = new Vector2(rb.position.x, arenaFloorY);
        HitFeedback.Sparks(ground, Vector2.up, 18, new Color(0.7f, 0.85f, 1f), 9f, 70f, 0.25f);
        for (int dir = -1; dir <= 1; dir += 2)
        {
            var go = new GameObject("StormShockwave");
            go.AddComponent<BossShockwave>().Init(ground, dir, shockwaveSpeed * Speed, shockwaveRange, 1);
            spawned.Add(go);
        }
    }

    // Kendi etrafında mermi halkası
    IEnumerator Ring()
    {
        // Şişip toplanır
        for (float t = 0f; t < 0.6f / Speed; t += Time.deltaTime)
        {
            transform.localScale = baseScale * (1f + t * 0.4f);
            yield return null;
        }
        int rings = IsEnraged ? 2 : 1;
        for (int r = 0; r < rings; r++)
        {
            float offset = r * Mathf.PI / ringCount + Random.Range(0f, 0.3f);
            for (int i = 0; i < ringCount; i++)
            {
                float a = offset + i * Mathf.PI * 2f / ringCount;
                Fire(new Vector2(Mathf.Cos(a), Mathf.Sin(a)));
            }
            SoundFX.Play(Sfx.EnemyShoot, 1f, 0.05f);
            HitFeedback.Shake(0.15f, 0.15f);
            yield return new WaitForSeconds(0.35f);
        }
        yield return new WaitForSeconds(0.4f / Speed);
    }

    void Fire(Vector2 direction)
    {
        var go = new GameObject("StormProjectile");
        go.transform.position = rb.position + direction * 1.2f;
        var psr = go.AddComponent<SpriteRenderer>();
        psr.sprite = projectileSprite != null ? projectileSprite : HitFeedback.WhiteSprite;
        psr.color = new Color(0.7f, 0.9f, 1f);
        psr.sortingOrder = 6;
        if (projectileSprite == null) go.transform.localScale = Vector3.one * 0.35f;
        var prb = go.AddComponent<Rigidbody2D>();
        prb.bodyType = RigidbodyType2D.Kinematic;
        var circle = go.AddComponent<CircleCollider2D>();
        circle.isTrigger = true;
        circle.radius = 0.2f;
        var light = go.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.pointLightOuterRadius = 1.5f;
        light.intensity = 1f;
        light.color = new Color(0.5f, 0.8f, 1f);
        var projectile = go.AddComponent<EnemyProjectile>();
        projectile.velocity = direction * projectileSpeed * Speed;
        projectile.lifetime = 5f;
        spawned.Add(go);
    }

    // Tavana çıkıp taş yağdırır
    IEnumerator Hail()
    {
        float centerX = (arenaMinX + arenaMaxX) * 0.5f;
        yield return MoveTo(new Vector2(centerX, arenaCeilingY - 2f), 0.7f / Speed);
        SoundFX.Play(Sfx.BossRoar, 0.7f, 0f);
        HitFeedback.Shake(0.3f, 0.5f);

        int count = hailCount + (IsEnraged ? 3 : 0);
        for (int i = 0; i < count; i++)
        {
            // Yarısı oyuncunun üstüne, yarısı rastgele
            float x = i % 2 == 0 ? PlayerPos.x + Random.Range(-1.5f, 1.5f) : Random.Range(arenaMinX + 1f, arenaMaxX - 1f);
            var go = new GameObject("StormHail");
            go.AddComponent<BossRock>().Init(new Vector2(x, arenaCeilingY - 0.6f), 1);
            spawned.Add(go);
            yield return new WaitForSeconds(0.32f / Speed);
        }
        yield return new WaitForSeconds(0.8f);
        yield return MoveTo(new Vector2(rb.position.x, arenaFloorY + hoverHeight), 0.6f / Speed);
    }

    Vector2 Clamp(Vector2 p)
    {
        float r = col != null ? col.bounds.extents.x : 1f;
        return new Vector2(Mathf.Clamp(p.x, arenaMinX + r, arenaMaxX - r),
                           Mathf.Clamp(p.y, arenaFloorY + r * 0.8f, arenaCeilingY - r));
    }

    void Step(Vector2 p)
    {
        rb.MovePosition(p);
        transform.position = p;
    }

    // ---------- Ölüm ----------

    void HandleDied()
    {
        StopAllCoroutines();
        StartCoroutine(DeathRoutine());
    }

    IEnumerator DeathRoutine()
    {
        ClearSpawned();
        HitFeedback.HitStop(0.3f);
        HitFeedback.Shake(0.5f, 0.6f);
        SoundFX.Play(Sfx.Kill, 1f, 0f);
        SoundFX.Play(Sfx.BossRoar, 0.8f, 0f);

        // Dönerek yere düşer, kıvılcım saçar
        float vy = 2f;
        for (float t = 0f; t < 1.6f; t += Time.deltaTime)
        {
            vy -= 20f * Time.deltaTime;
            Vector2 p = rb.position + Vector2.up * vy * Time.deltaTime;
            Step(new Vector2(p.x, Mathf.Max(p.y, arenaFloorY + 0.6f)));
            transform.Rotate(0f, 0f, 360f * Time.deltaTime);
            if (Random.value < 0.3f) HitFeedback.Sparks(rb.position, Random.insideUnitCircle, 5, new Color(0.7f, 0.9f, 1f));
            yield return null;
        }

        SoundFX.Play(Sfx.BossSlam, 1f, 0f);
        HitFeedback.HitStop(0.15f);
        HitFeedback.Shake(0.6f, 0.5f);
        HitFeedback.Sparks(rb.position, Vector2.up, 35, Color.white, 14f, 180f, 0.3f);

        Color c = sr != null ? sr.color : Color.white;
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            if (sr != null) sr.color = new Color(c.r, c.g, c.b, 1f - t / 0.5f);
            yield return null;
        }

        RaiseDefeated();
        gameObject.SetActive(false);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Vector3 a = new Vector3(arenaMinX, arenaFloorY), b = new Vector3(arenaMaxX, arenaFloorY);
        Vector3 c = new Vector3(arenaMaxX, arenaCeilingY), d = new Vector3(arenaMinX, arenaCeilingY);
        Gizmos.DrawLine(a, b); Gizmos.DrawLine(b, c); Gizmos.DrawLine(c, d); Gizmos.DrawLine(d, a);
    }
}
