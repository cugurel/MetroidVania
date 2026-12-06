using System;
using System.Collections.Generic;
using UnityEngine;

// Metroidvania karakter hareketi:
// koşma, zıplama (coyote time, tampon, değişken yükseklik), hızlı düşüş
// + açılabilir yetenekler: dash, duvar kayma/zıplama, çift zıplama
// + savaş için: geri itilme (knockback), pogo, geri tepme (recoil).
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour
{
    public static PlayerMovement Instance { get; private set; }

    [Header("Koşma")]
    public float moveSpeed = 8f;
    public float acceleration = 70f;
    public float deceleration = 80f;
    [Range(0f, 1f), Tooltip("Havadayken yön değiştirme gücü")]
    public float airControl = 0.8f;

    [Header("Zıplama")]
    public float jumpForce = 15f;
    [Tooltip("Platformdan düştükten sonra hâlâ zıplayabildiğin süre")]
    public float coyoteTime = 0.1f;
    [Tooltip("Yere değmeden hemen önce basılan zıplamanın hatırlanma süresi")]
    public float jumpBufferTime = 0.12f;
    [Range(0f, 1f), Tooltip("Tuş erken bırakılınca yükselme hızı bununla çarpılır")]
    public float jumpCutMultiplier = 0.5f;

    [Header("Yerçekimi")]
    public float gravityScale = 3f;
    public float fallGravityMultiplier = 1.6f;
    public float maxFallSpeed = 20f;

    [Header("Yetenekler (oyunda pickup'larla açılır)")]
    public bool canDash;
    public bool canWallJump;
    public bool canDoubleJump;
    [Tooltip("Gölge Atılışı: dash sırasında gölge perdelerinden geçer, düşman hasarı almaz")]
    public bool canShadowDash;

    [Header("Dash")]
    public float dashSpeed = 18f;
    public float dashTime = 0.18f;
    public float dashCooldown = 0.4f;
    [Tooltip("Gölge atılışının bekleme süresi (bu sürede normal dash yapılır)")]
    public float shadowDashCooldown = 1.2f;

    [Header("Duvar")]
    public float wallSlideSpeed = 3f;
    public Vector2 wallJumpForce = new Vector2(9f, 15f);
    [Tooltip("Duvardan zıpladıktan sonra kontrolün geri gelme süresi")]
    public float wallJumpInputLock = 0.15f;

    [Header("Çift zıplama")]
    public float doubleJumpForce = 15f;

    [Header("Diğer")]
    public float groundCheckDistance = 0.05f;
    [Tooltip("Karakter bu yüksekliğin altına düşerse")]
    public float deathY = -5f;

    // Diğer scriptlerin okuyabildiği durumlar
    public bool IsGrounded { get; private set; }
    public bool IsDashing { get; private set; }
    public bool IsShadowDashing { get; private set; }
    // Ruh Dalışı: düz aşağı çakılma (PlayerSpells başlatır)
    public bool IsDiving { get; private set; }
    public event Action OnDiveLanded;
    float diveSpeed;
    float lowestAirVelocityY;
    const float landSoundSpeed = 6f;
    public bool IsWallSliding { get; private set; }
    public int FacingDirection { get; private set; } = 1;
    public Vector3 LastSafePosition { get; private set; }
    // true iken karakter hareket edemez (iyileşirken, ölürken...)
    public bool Frozen { get; set; }

    // Haritadan düşünce çağrılır (PlayerHealth dinler). Kimse dinlemiyorsa başlangıca döner.
    public event Action OnFellOut;

    Rigidbody2D rb;
    SpriteRenderer sr;
    Collider2D col;
    ContactFilter2D solidFilter;
    readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();
    readonly List<RaycastHit2D> rayHits = new List<RaycastHit2D>();

    float moveInput;
    bool jumpHeld;
    bool dashRequested;
    float lastJumpPressedTime = -10f;
    float lastGroundedTime = -10f;
    bool isJumping;
    bool jumpCutDone;
    int airJumpsLeft;
    bool dashAvailable = true;
    float dashTimer;
    float dashCooldownTimer;
    float shadowCooldownTimer;
    int dashDir = 1;
    float inputLockTimer;
    int wallDir; // -1 solda duvar, 1 sağda duvar, 0 yok
    Vector3 spawnPoint;

    void Awake()
    {
        Instance = this;
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();
        solidFilter = new ContactFilter2D { useTriggers = false };
        spawnPoint = transform.position;
        LastSafePosition = transform.position;
        rb.gravityScale = gravityScale;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ---------- Update: giriş okuma ----------
    void Update()
    {
        bool locked = Frozen || IsDiving;
        moveInput = locked ? 0f : HKInput.MoveX;
        jumpHeld = HKInput.JumpHeld;
        if (!locked && HKInput.JumpPressed) lastJumpPressedTime = Time.time;
        if (!locked && canDash && HKInput.DashPressed) dashRequested = true;

        if (IsWallSliding) Face(-wallDir);
        else if (inputLockTimer <= 0f && !IsDashing && moveInput != 0f) Face(moveInput > 0f ? 1 : -1);

        if (transform.position.y < deathY)
        {
            if (OnFellOut != null) OnFellOut();
            else TeleportTo(spawnPoint);
        }
    }

    // ---------- FixedUpdate: fizik ----------
    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        if (inputLockTimer > 0f) inputLockTimer -= dt;
        if (dashCooldownTimer > 0f) dashCooldownTimer -= dt;
        if (shadowCooldownTimer > 0f) shadowCooldownTimer -= dt;

        CheckGround();
        CheckWall();

        if (IsDiving)
        {
            if (!IsGrounded)
            {
                rb.linearVelocity = new Vector2(0f, -diveSpeed);
                return;
            }
            IsDiving = false;
            rb.gravityScale = gravityScale;
            rb.linearVelocity = Vector2.zero;
            if (OnDiveLanded != null) OnDiveLanded();
        }

        if (IsDashing)
        {
            DashTick(dt);
            return;
        }

        if (dashRequested)
        {
            dashRequested = false;
            TryStartDash();
            if (IsDashing) return;
        }

        Run(dt);
        Jump();
        WallSlide();
        ApplyGravity();
    }

    void CheckGround()
    {
        bool wasGrounded = IsGrounded;
        if (!wasGrounded) lowestAirVelocityY = Mathf.Min(lowestAirVelocityY, rb.linearVelocity.y);
        IsGrounded = false;
        int count = rb.Cast(Vector2.down, solidFilter, hits, groundCheckDistance);
        for (int i = 0; i < count; i++)
        {
            if (hits[i].normal.y > 0.7f)
            {
                IsGrounded = true;
                break;
            }
        }

        if (IsGrounded)
        {
            // Yeterince hızlı düşüp yere inince iniş sesi
            if (!wasGrounded && lowestAirVelocityY < -landSoundSpeed) SoundFX.Play(Sfx.Land);
            lowestAirVelocityY = 0f;
            lastGroundedTime = Time.time;
            if (rb.linearVelocity.y <= 0.01f) isJumping = false;
            airJumpsLeft = 1;
            if (!IsDashing) dashAvailable = true;
            UpdateSafePosition();
        }
    }

    // Dikenlere düşünce geri dönülecek "güvenli" nokta: iki ayağın da altı sağlam zemin olmalı
    void UpdateSafePosition()
    {
        Bounds b = col.bounds;
        float y = b.min.y + 0.05f;
        if (StaticGroundBelow(new Vector2(b.min.x + 0.05f, y)) &&
            StaticGroundBelow(new Vector2(b.max.x - 0.05f, y)))
        {
            LastSafePosition = transform.position;
        }
    }

    bool StaticGroundBelow(Vector2 origin)
    {
        int count = Physics2D.Raycast(origin, Vector2.down, solidFilter, rayHits, 0.3f);
        for (int i = 0; i < count; i++)
        {
            Collider2D c = rayHits[i].collider;
            if (c != col && c.attachedRigidbody == null) return true;
        }
        return false;
    }

    void CheckWall()
    {
        wallDir = 0;
        if (IsGrounded) return;

        for (int dir = -1; dir <= 1; dir += 2)
        {
            int count = rb.Cast(new Vector2(dir, 0f), solidFilter, hits, 0.08f);
            for (int i = 0; i < count; i++)
            {
                if (Mathf.Abs(hits[i].normal.x) > 0.7f && hits[i].collider.attachedRigidbody == null)
                {
                    wallDir = dir;
                    break;
                }
            }
        }
    }

    void Run(float dt)
    {
        if (inputLockTimer > 0f) return; // geri itilirken / duvardan zıplarken hızı koru

        float targetSpeed = moveInput * moveSpeed;
        float rate = Mathf.Abs(targetSpeed) > 0.01f ? acceleration : deceleration;
        if (!IsGrounded) rate *= airControl;

        float vx = Mathf.MoveTowards(rb.linearVelocity.x, targetSpeed, rate * dt);
        rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
    }

    void Jump()
    {
        if (Frozen) return;

        bool jumpBuffered = Time.time - lastJumpPressedTime <= jumpBufferTime;
        if (jumpBuffered)
        {
            bool canCoyote = Time.time - lastGroundedTime <= coyoteTime && !isJumping;

            if (canCoyote)
            {
                DoJump(jumpForce);
            }
            else if (canWallJump && wallDir != 0 && !IsGrounded)
            {
                // Duvardan ters yöne zıpla
                rb.linearVelocity = new Vector2(-wallDir * wallJumpForce.x, wallJumpForce.y);
                Face(-wallDir);
                inputLockTimer = wallJumpInputLock;
                MarkJumped();
            }
            else if (canDoubleJump && airJumpsLeft > 0 && !IsGrounded)
            {
                airJumpsLeft--;
                DoJump(doubleJumpForce);
            }
        }

        // Değişken zıplama: tuş erken bırakılırsa daha alçak zıpla
        if (isJumping && !jumpCutDone && !jumpHeld && rb.linearVelocity.y > 0f)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * jumpCutMultiplier);
            jumpCutDone = true;
        }
    }

    void DoJump(float force)
    {
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, force);
        MarkJumped();
    }

    void MarkJumped()
    {
        SoundFX.Play(Sfx.Jump);
        isJumping = true;
        jumpCutDone = false;
        lastJumpPressedTime = -10f;
        lastGroundedTime = -10f;
    }

    void WallSlide()
    {
        // Havadayken duvara doğru basılı tutarsan yavaşça kayarsın
        IsWallSliding = canWallJump && !IsGrounded && wallDir != 0 && moveInput == wallDir
                        && rb.linearVelocity.y < 0f;
        if (!IsWallSliding) return;

        airJumpsLeft = 1;
        dashAvailable = true;
        if (rb.linearVelocity.y < -wallSlideSpeed)
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, -wallSlideSpeed);
    }

    void ApplyGravity()
    {
        rb.gravityScale = rb.linearVelocity.y < 0f ? gravityScale * fallGravityMultiplier : gravityScale;
        if (rb.linearVelocity.y < -maxFallSpeed)
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, -maxFallSpeed);
    }

    // ---------- Dash ----------
    void TryStartDash()
    {
        if (!canDash || !dashAvailable || dashCooldownTimer > 0f || Frozen) return;

        dashDir = IsWallSliding ? -wallDir : FacingDirection;
        Face(dashDir);
        IsDashing = true;
        IsShadowDashing = canShadowDash && shadowCooldownTimer <= 0f;
        if (IsShadowDashing)
        {
            shadowCooldownTimer = shadowDashCooldown;
            SoundFX.Play(Sfx.Shriek, 0.5f);
            HitFeedback.Sparks(transform.position, new Vector2(-dashDir, 0f), 12, ShadowColor, 6f, 40f, 0.3f);
        }
        SoundFX.Play(Sfx.Dash);
        IsWallSliding = false;
        dashAvailable = false;
        dashTimer = dashTime;
        dashCooldownTimer = dashCooldown;
        rb.gravityScale = 0f;
    }

    void DashTick(float dt)
    {
        rb.linearVelocity = new Vector2(dashDir * dashSpeed, 0f);
        if (IsShadowDashing && UnityEngine.Random.value < 0.7f)
            HitFeedback.Sparks(transform.position, new Vector2(-dashDir, 0f), 2, ShadowColor, 3f, 50f, 0.35f);
        dashTimer -= dt;
        if (dashTimer <= 0f)
        {
            IsDashing = false;
            IsShadowDashing = false;
            rb.gravityScale = gravityScale;
            rb.linearVelocity = new Vector2(dashDir * moveSpeed, 0f);
        }
    }

    static readonly Color ShadowColor = new Color(0.35f, 0.2f, 0.55f);

    void CancelDash()
    {
        if (!IsDashing) return;
        IsDashing = false;
        IsShadowDashing = false;
        rb.gravityScale = gravityScale;
    }

    void Face(int dir)
    {
        FacingDirection = dir;
        if (sr != null) sr.flipX = dir < 0;
    }

    // ---------- Diğer scriptlerin çağırdığı fonksiyonlar ----------

    // Hasar alınca geri savrulma
    public void ApplyKnockback(Vector2 velocity, float lockTime)
    {
        CancelDash();
        rb.linearVelocity = velocity;
        inputLockTimer = lockTime;
        isJumping = true;
        jumpCutDone = true;
    }

    // Aşağı vuruşta düşmana/dikene değince yukarı sekme
    public void Pogo(float force)
    {
        CancelDash();
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, force);
        isJumping = true;
        jumpCutDone = true;
        airJumpsLeft = 1;
        dashAvailable = true;
    }

    // Düz aşağı çakıl; yere değince OnDiveLanded çağrılır
    public void StartDive(float speed)
    {
        CancelDash();
        IsDiving = true;
        diveSpeed = speed;
        rb.gravityScale = 0f;
        rb.linearVelocity = new Vector2(0f, -speed);
    }

    // Yana vuruşta hafif geri tepme
    public void Recoil(float velocityX, float lockTime)
    {
        rb.linearVelocity = new Vector2(velocityX, rb.linearVelocity.y);
        inputLockTimer = Mathf.Max(inputLockTimer, lockTime);
    }

    public void SetSpawnPoint(Vector3 point)
    {
        spawnPoint = point;
    }

    public void TeleportTo(Vector3 position)
    {
        CancelDash();
        if (IsDiving)
        {
            IsDiving = false;
            rb.gravityScale = gravityScale;
        }
        rb.linearVelocity = Vector2.zero;
        rb.position = position;
        transform.position = position;
        isJumping = false;
        inputLockTimer = 0f;
    }
}
