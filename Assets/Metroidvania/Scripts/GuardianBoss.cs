using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Boss: Kabuk Muhafız. BossArena, oyuncu odaya girince Wake() ile uyandırır.
// Saldırılar:
//  1) Hücum: oyuncuya doğru koşar, önüne geniş bir kılıç darbesi indirir
//  2) Sıçrayıp ezme: oyuncunun üstüne zıplar, yere inince iki yana şok dalgası yollar (üstünden zıpla)
//  3) Öfke (canı yarıya inince): kızarır, daha hızlı saldırır, art arda sıçrar ve tavandan kaya düşürür
// Kendi basit yerçekimini kullanır (Kinematic Rigidbody2D), vurulunca geri itilmez.
[RequireComponent(typeof(EnemyHealth))]
public class GuardianBoss : BossBase
{
    public float gravity = 40f;

    [Header("Hücum")]
    public float chargeSpeed = 11f;
    public float chargeMaxTime = 0.9f;
    [Tooltip("Hücumun sonundaki kılıç darbesinin alanı")]
    public Vector2 slashSize = new Vector2(3.2f, 2.6f);
    public int slashDamage = 1;
    public Sprite slashSprite;

    [Header("Sıçrayıp ezme")]
    public float leapVelocity = 16f;
    public float shockwaveSpeed = 10f;
    public float shockwaveRange = 16f;
    public int shockwaveDamage = 1;

    [Header("Öfke (2. aşama)")]
    [Range(0f, 1f)] public float rageAt = 0.5f;
    public float rageSpeedMultiplier = 1.35f;
    public Color rageColor = new Color(1f, 0.45f, 0.4f);
    public int rocksPerRain = 6;
    public int rockDamage = 1;

    [Header("Arena (kurulum menüsü doldurur)")]
    public float arenaMinX;
    public float arenaMaxX;
    [Tooltip("Kayaların düştüğü tavanın alt kenarı (y)")]
    public float arenaCeilingY;

    public bool IsAwake { get; private set; }
    public bool IsEnraged { get; private set; }

    // 3D model (BossModel3D) için: bakış yönü, hız, yerde mi ve hareket anları
    public int Facing => facing;
    public Vector2 Velocity => velocity;
    public bool Grounded => grounded;
    public float SpeedMultiplier => Speed;
    // "Roar", "Telegraph", "Charge", "Slash", "Leap", "Land", "Slam", "Death"
    public event System.Action<string> OnMove;
    void Move(string name) { if (OnMove != null) OnMove(name); }


    Rigidbody2D rb;
    Collider2D col;
    SpriteRenderer sr;
    ContactFilter2D solidFilter;
    readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();
    readonly List<GameObject> spawned = new List<GameObject>();

    Vector3 startPosition;
    Vector3 baseScale;
    Color normalColor = Color.white;
    Vector2 velocity;
    Vector2 squash = Vector2.one;
    bool squashLocked;
    bool grounded;
    bool hitWall;
    int facing = -1;
    int lastAttack = -1;
    Coroutine brain;

    float Speed => IsEnraged ? rageSpeedMultiplier : 1f;
    float PlayerX => PlayerMovement.Instance != null ? PlayerMovement.Instance.transform.position.x : rb.position.x;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        sr = GetComponent<SpriteRenderer>();
        if (displayName == "BOSS") displayName = "KABUK MUHAFIZ";
        Health = GetComponent<EnemyHealth>();
        Health.destroyOnDeath = false;
        Health.knockbackTime = 0f;
        Health.OnDied += HandleDied;
        if (sr != null) normalColor = sr.color;
        solidFilter = new ContactFilter2D { useTriggers = false };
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
        brain = StartCoroutine(Brain());
    }

    // Oyuncu ölünce: başa dön, uyu, canı fulle
    public override void ResetBoss()
    {
        StopAllCoroutines();
        brain = null;
        foreach (GameObject go in spawned) if (go != null) Destroy(go);
        spawned.Clear();

        gameObject.SetActive(true);
        Health.Revive();
        Health.SetBaseColor(normalColor);
        IsAwake = false;
        IsEnraged = false;
        lastAttack = -1;
        velocity = Vector2.zero;
        squash = Vector2.one;
        squashLocked = false;
        transform.localScale = baseScale;
        transform.position = startPosition;
        rb.position = startPosition;
        Move("Reset");
    }

    // ---------- Fizik ----------

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        velocity.y -= gravity * dt;
        Vector2 pos = rb.position;

        // Yatay hareket (duvara veya kapıya çarparsa dur)
        hitWall = false;
        if (velocity.x != 0f)
        {
            Vector2 stepX = new Vector2(velocity.x * dt, 0f);
            if (Health.CanMove(stepX)) pos += stepX;
            else
            {
                velocity.x = 0f;
                hitWall = true;
            }
        }

        // Dikey hareket: aşağı inerken zemini ışınla bul ve tam üstüne otur
        if (velocity.y > 0f)
        {
            Vector2 stepY = new Vector2(0f, velocity.y * dt);
            if (Health.CanMove(stepY)) pos += stepY;
            else velocity.y = 0f; // tavana çarptı
        }
        else
        {
            float fall = -velocity.y * dt;
            Bounds b = col.bounds;
            float centerOffset = b.center.y - rb.position.y;
            Vector2 origin = new Vector2(b.center.x, b.min.y + 0.1f);

            if (GroundBelow(origin, 0.1f + fall, out float groundY))
            {
                pos.y = groundY + b.extents.y - centerOffset;
                velocity.y = 0f;
                grounded = true;
            }
            else
            {
                pos.y -= fall;
                grounded = false;
            }
        }

        rb.MovePosition(pos);
    }

    bool GroundBelow(Vector2 origin, float distance, out float groundY)
    {
        groundY = 0f;
        int count = Physics2D.Raycast(origin, Vector2.down, solidFilter, hits, distance);
        for (int i = 0; i < count; i++)
        {
            Collider2D c = hits[i].collider;
            if (c != col && c.attachedRigidbody == null)
            {
                groundY = hits[i].point.y;
                return true;
            }
        }
        return false;
    }

    // Ezilme/uzama: saldırı hazırlığında çömelir, sıçrarken uzar, inince yayılır
    void Update()
    {
        if (!squashLocked) squash = Vector2.MoveTowards(squash, Vector2.one, 1.5f * Time.deltaTime);
        transform.localScale = new Vector3(baseScale.x * squash.x, baseScale.y * squash.y, baseScale.z);
        if (sr != null) sr.flipX = facing > 0; // sprite sola bakıyor
    }

    // ---------- Yapay zekâ ----------

    IEnumerator Brain()
    {
        yield return Roar();

        while (true)
        {
            if (!IsEnraged && Health.HealthFraction <= rageAt)
            {
                IsEnraged = true;
                Health.SetBaseColor(rageColor);
                yield return Roar();
                yield return RockRain();
            }

            FacePlayer();
            yield return Wait(Random.Range(0.45f, 0.85f));

            int attack = PickAttack();
            lastAttack = attack;
            if (attack == 0) yield return Charge();
            else if (attack == 1) yield return Leap();
            else yield return RockRain();
        }
    }

    // Uzaktaysan üstüne sıçrar, yakındaysan hücum eder. Öfkeliyken ara sıra kaya yağdırır.
    int PickAttack()
    {
        if (IsEnraged && lastAttack != 2 && Random.value < 0.3f) return 2;
        float distance = Mathf.Abs(PlayerX - rb.position.x);
        if (distance > 7f) return Random.value < 0.7f ? 1 : 0;
        return Random.value < 0.65f ? 0 : 1;
    }

    IEnumerator Roar()
    {
        FacePlayer();
        yield return Telegraph(0.5f);
        Move("Roar");
        SoundFX.Play(Sfx.BossRoar, 1f, 0f);
        HitFeedback.Shake(0.35f, 1f);
        squash = new Vector2(0.92f, 1.15f);
        yield return new WaitForSeconds(1.1f);
    }

    // 1) Hücum + kılıç darbesi
    IEnumerator Charge()
    {
        FacePlayer();
        Move("Telegraph");
        yield return Telegraph(0.45f);

        Move("Charge");
        velocity.x = facing * chargeSpeed * Speed;
        float t = 0f;
        while (t < chargeMaxTime)
        {
            t += Time.deltaTime;
            float dx = PlayerX - rb.position.x;
            if (hitWall || Mathf.Sign(dx) != facing || Mathf.Abs(dx) < 2.4f) break;
            yield return null;
        }
        velocity.x = 0f;

        Bounds b = col.bounds;
        Vector2 center = new Vector2(b.center.x + facing * (b.extents.x + slashSize.x * 0.35f), b.center.y);
        Move("Slash");
        SoundFX.Play(Sfx.BossSwing, 1f, 0.05f);
        HitPlayer(center, slashSize, slashDamage);
        ShowSlash(center);
        HitFeedback.Sparks(center, new Vector2(facing, 0f), 8, new Color(1f, 0.6f, 0.5f));
        HitFeedback.Shake(0.15f, 0.15f);
        squash = new Vector2(1.15f, 0.9f);

        yield return Wait(0.75f);
    }

    // 2) Oyuncunun üstüne sıçra, inince şok dalgası. Öfkeliyken iki kez.
    IEnumerator Leap()
    {
        int leaps = IsEnraged ? 2 : 1;
        for (int i = 0; i < leaps; i++)
        {
            FacePlayer();
            yield return Telegraph(i == 0 ? 0.35f : 0.2f);

            // Oyuncunun olduğu yere inecek yatay hız
            float airTime = 2f * leapVelocity / gravity;
            float targetX = Mathf.Clamp(PlayerX, arenaMinX + 2f, arenaMaxX - 2f);
            velocity = new Vector2((targetX - rb.position.x) / airTime, leapVelocity);
            grounded = false;
            Move("Leap");
            squash = new Vector2(0.85f, 1.2f);
            SoundFX.Play(Sfx.Dash, 0.8f);

            yield return new WaitForFixedUpdate();
            float timeout = 3f;
            while (!grounded && timeout > 0f)
            {
                timeout -= Time.deltaTime;
                yield return null;
            }
            velocity.x = 0f;

            // İniş
            Bounds b = col.bounds;
            Vector2 feet = new Vector2(b.center.x, b.min.y);
            Move("Land");
            SoundFX.Play(Sfx.BossSlam, 1f, 0.05f);
            HitFeedback.Shake(0.4f, 0.3f);
            HitFeedback.Sparks(feet + Vector2.left * b.extents.x, new Vector2(-1f, 0.4f), 8, new Color(0.8f, 0.85f, 1f));
            HitFeedback.Sparks(feet + Vector2.right * b.extents.x, new Vector2(1f, 0.4f), 8, new Color(0.8f, 0.85f, 1f));
            squash = new Vector2(1.25f, 0.8f);
            SpawnShockwave(feet + Vector2.left * (b.extents.x - 0.3f), -1);
            SpawnShockwave(feet + Vector2.right * (b.extents.x - 0.3f), 1);

            yield return Wait(i == leaps - 1 ? 0.8f : 0.35f);
        }
    }

    // 3) Yere vurup tavandan kaya düşür. İlk kaya oyuncunun tepesine.
    IEnumerator RockRain()
    {
        FacePlayer();
        yield return Telegraph(0.4f);
        Move("Slam");
        SoundFX.Play(Sfx.BossSlam, 1f, 0f);
        HitFeedback.Shake(0.35f, 0.5f);
        squash = new Vector2(1.2f, 0.82f);

        for (int i = 0; i < rocksPerRain; i++)
        {
            float x = i == 0 ? PlayerX : Random.Range(arenaMinX + 1f, arenaMaxX - 1f);
            SpawnRock(new Vector2(x, arenaCeilingY - 0.5f));
            yield return new WaitForSeconds(0.18f);
        }
        yield return Wait(0.9f);
    }

    // Saldırıdan önce çömelme: oyuncuya "geliyor" uyarısı
    IEnumerator Telegraph(float time)
    {
        time /= Speed;
        squashLocked = true;
        float t = 0f;
        while (t < time)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / time);
            squash = new Vector2(1f + 0.15f * k, 1f - 0.18f * k);
            yield return null;
        }
        squashLocked = false;
    }

    WaitForSeconds Wait(float seconds)
    {
        return new WaitForSeconds(seconds / Speed);
    }

    void FacePlayer()
    {
        float dx = PlayerX - rb.position.x;
        if (Mathf.Abs(dx) > 0.1f) facing = dx > 0f ? 1 : -1;
    }

    void HitPlayer(Vector2 center, Vector2 size, int damage)
    {
        foreach (Collider2D c in Physics2D.OverlapBoxAll(center, size, 0f))
        {
            PlayerHealth player = c.GetComponent<PlayerHealth>();
            if (player == null) continue;
            player.TakeDamage(damage, rb.position);
            return;
        }
    }

    void ShowSlash(Vector2 center)
    {
        if (slashSprite == null) return;
        var go = new GameObject("BossSlash");
        go.transform.position = new Vector3(center.x, center.y, 0f);
        go.transform.rotation = Quaternion.Euler(0f, 0f, facing > 0 ? 0f : 180f);
        go.transform.localScale = Vector3.one * 2.4f;
        var s = go.AddComponent<SpriteRenderer>();
        s.sprite = slashSprite;
        s.color = new Color(1f, 0.75f, 0.7f, 0.9f);
        s.sortingOrder = 6;
        if (HitFeedback.SparkMaterial != null) s.sharedMaterial = HitFeedback.SparkMaterial;
        Destroy(go, 0.15f);
    }

    void SpawnShockwave(Vector2 groundPoint, int direction)
    {
        var go = new GameObject("Shockwave");
        go.AddComponent<BossShockwave>().Init(groundPoint, direction, shockwaveSpeed * Speed, shockwaveRange, shockwaveDamage);
        spawned.Add(go);
    }

    void SpawnRock(Vector2 position)
    {
        var go = new GameObject("Rock");
        go.AddComponent<BossRock>().Init(position, rockDamage);
        spawned.Add(go);
    }

    // ---------- Ölüm ----------

    void HandleDied()
    {
        if (brain != null) StopCoroutine(brain);
        brain = null;
        StopAllCoroutines();
        squashLocked = false;
        Move("Death");
        StartCoroutine(DeathRoutine());
    }

    IEnumerator DeathRoutine()
    {
        velocity.x = 0f;
        foreach (GameObject go in spawned) if (go != null) Destroy(go);
        spawned.Clear();

        HitFeedback.HitStop(0.3f);
        HitFeedback.Shake(0.5f, 0.6f);
        SoundFX.Play(Sfx.Kill, 1f, 0f);
        SoundFX.Play(Sfx.BossRoar, 0.8f, 0f);

        // Titreyerek çatlar, her yanından kıvılcım saçar
        for (float t = 0f; t < 1.6f; t += 0.12f)
        {
            Bounds b = col.bounds;
            Vector2 p = new Vector2(Random.Range(b.min.x, b.max.x), Random.Range(b.min.y, b.max.y));
            HitFeedback.Sparks(p, Random.insideUnitCircle, 6, new Color(1f, 0.8f, 0.6f));
            HitFeedback.Shake(0.15f, 0.15f);
            squash = new Vector2(Random.Range(0.92f, 1.08f), Random.Range(0.92f, 1.08f));
            yield return new WaitForSeconds(0.12f);
        }

        // Son patlama ve sönme
        SoundFX.Play(Sfx.BossSlam, 1f, 0f);
        HitFeedback.HitStop(0.15f);
        HitFeedback.Shake(0.6f, 0.5f);
        HitFeedback.Sparks(col.bounds.center, Vector2.up, 30, Color.white, 14f, 180f, 0.3f);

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
        Gizmos.color = Color.red;
        Gizmos.DrawLine(new Vector3(arenaMinX, arenaCeilingY), new Vector3(arenaMaxX, arenaCeilingY));
        Gizmos.DrawLine(new Vector3(arenaMinX, arenaCeilingY), new Vector3(arenaMinX, arenaCeilingY - 10f));
        Gizmos.DrawLine(new Vector3(arenaMaxX, arenaCeilingY), new Vector3(arenaMaxX, arenaCeilingY - 10f));
    }
}

// Yerde iki yana kayan şok dalgası: değince hasar verir, duvara çarpınca veya menzili bitince söner.
public class BossShockwave : MonoBehaviour
{
    const float Width = 0.6f;
    const float Height = 1.1f;

    int direction;
    float speed;
    float distanceLeft;
    float age;
    int damage;
    SpriteRenderer sr;
    ContactFilter2D solidFilter;
    readonly RaycastHit2D[] hits = new RaycastHit2D[4];

    public void Init(Vector2 groundPoint, int dir, float moveSpeed, float range, int dmg)
    {
        direction = dir;
        speed = moveSpeed;
        distanceLeft = range;
        damage = dmg;
        solidFilter = new ContactFilter2D { useTriggers = false };

        transform.position = new Vector3(groundPoint.x, groundPoint.y + Height * 0.5f, 0f);
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = HitFeedback.WhiteSprite;
        sr.color = new Color(0.75f, 0.9f, 1f, 0.85f);
        sr.sortingOrder = 6;
        if (HitFeedback.SparkMaterial != null) sr.sharedMaterial = HitFeedback.SparkMaterial;

        var rb = gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        var box = gameObject.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = Vector2.one * 0.9f;
        Apply();
    }

    void Update()
    {
        age += Time.deltaTime;
        float step = speed * Time.deltaTime;

        int count = Physics2D.Raycast(transform.position, new Vector2(direction, 0f), solidFilter, hits, Width * 0.5f + step);
        for (int i = 0; i < count; i++)
        {
            if (hits[i].collider.attachedRigidbody == null)
            {
                HitFeedback.Sparks(transform.position, new Vector2(-direction, 0.5f), 4, sr.color);
                Destroy(gameObject);
                return;
            }
        }

        transform.position += new Vector3(direction * step, 0f, 0f);
        distanceLeft -= step;
        if (distanceLeft <= 0f)
        {
            Destroy(gameObject);
            return;
        }
        if (Random.value < 20f * Time.deltaTime)
            HitFeedback.Sparks(transform.position + Vector3.down * Height * 0.4f, new Vector2(-direction, 1f), 1, sr.color, 4f, 30f, 0.15f);
        Apply();
    }

    // Titreşerek ilerler, menzilin son 2 biriminde söner
    void Apply()
    {
        float fade = Mathf.Clamp01(distanceLeft / 2f);
        float pulse = 1f + 0.15f * Mathf.Sin(age * 40f);
        transform.localScale = new Vector3(Width, Height * pulse * (0.5f + 0.5f * fade), 1f);
        if (sr != null) sr.color = new Color(sr.color.r, sr.color.g, sr.color.b, 0.85f * fade);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        PlayerHealth player = other.GetComponent<PlayerHealth>();
        if (player != null) player.TakeDamage(damage, transform.position - new Vector3(direction, 0f, 0f));
    }
}

// Tavandan düşen kaya: önce titreyip toz döker (uyarı), sonra düşer. Değince hasar verir, yerde parçalanır.
public class BossRock : MonoBehaviour
{
    const float WarnTime = 0.7f;
    const float Gravity = 35f;
    const float Size = 0.8f;

    int damage;
    float timer;
    float velocityY;
    bool falling;
    Vector3 anchor;
    ContactFilter2D solidFilter;
    readonly RaycastHit2D[] hits = new RaycastHit2D[4];
    static readonly Color RockColor = new Color(0.45f, 0.42f, 0.5f);

    public void Init(Vector2 position, int dmg)
    {
        damage = dmg;
        anchor = new Vector3(position.x, position.y, 0f);
        transform.position = anchor;
        transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 90f));
        transform.localScale = Vector3.one * Size;
        solidFilter = new ContactFilter2D { useTriggers = false };

        var sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = HitFeedback.WhiteSprite;
        sr.color = RockColor;
        sr.sortingOrder = 4;

        var rb = gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        var box = gameObject.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
    }

    void Update()
    {
        if (!falling)
        {
            timer += Time.deltaTime;
            transform.position = anchor + (Vector3)(Random.insideUnitCircle * 0.06f);
            if (Random.value < 12f * Time.deltaTime)
                HitFeedback.Sparks(anchor + Vector3.down * 0.4f, Vector2.down, 1, new Color(0.7f, 0.65f, 0.6f), 3f, 20f, 0.12f);
            if (timer >= WarnTime)
            {
                falling = true;
                transform.position = anchor;
            }
            return;
        }

        velocityY -= Gravity * Time.deltaTime;
        float step = -velocityY * Time.deltaTime;
        int count = Physics2D.Raycast(transform.position, Vector2.down, solidFilter, hits, Size * 0.5f + step);
        for (int i = 0; i < count; i++)
        {
            if (hits[i].collider.attachedRigidbody == null)
            {
                Shatter();
                return;
            }
        }
        transform.position += Vector3.down * step;
        transform.Rotate(0f, 0f, 240f * Time.deltaTime);
    }

    void Shatter()
    {
        HitFeedback.Sparks(transform.position, Vector2.up, 8, RockColor, 7f, 80f, 0.2f);
        SoundFX.Play(Sfx.Crumble, transform.position, 0.6f);
        Destroy(gameObject);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        if (!falling) return;
        PlayerHealth player = other.GetComponent<PlayerHealth>();
        if (player == null) return;
        player.TakeDamage(damage, transform.position);
        Shatter();
    }
}
