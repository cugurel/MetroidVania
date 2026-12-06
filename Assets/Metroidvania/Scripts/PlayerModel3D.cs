using UnityEngine;

// 3D karakter modelini 2D oyuncuya bağlar:
// - Baktığı yöne döner (kameraya hafif dönük)
// - Animasyonları oynatır: Idle, Run, Jump, Attack, Death (ölünce)
// - Hasar alınca yanıp söner
[DefaultExecutionOrder(50)]
public class PlayerModel3D : MonoBehaviour
{
    public Transform model;
    public Animator animator;

    [Header("Yön")]
    [Tooltip("Sağa bakarken Y açısı. 90 = tam yandan, 110 = kameraya biraz dönük")]
    public float facingAngle = 110f;
    public float turnSpeed = 900f;

    [Header("Animasyon")]
    public float runThreshold = 0.5f;
    public float blendTime = 0.12f;

    [Header("Zıplama (JumpingUp klibi, 0.83 sn)")]
    [Tooltip("Yükselirken gösterilen an (sn): ayaklar yerden yeni kesilmiş, bacaklar itmiş")]
    public float jumpUpRiseTime = 0.55f;
    [Tooltip("Tepe noktasında gösterilen an (sn): klibin sonu")]
    public float jumpUpApexTime = 0.83f;
    [Tooltip("Düşerken gösterilen an (sn): itişin tersi, bacaklar inişe toplanır")]
    public float jumpUpFallTime = 0.6f;
    [Tooltip("Bu hızla yükselirken tam 'yükselme' karesi (birim/sn)")]
    public float jumpRiseSpeed = 12f;
    [Tooltip("Bu hızla düşerken tam 'düşme' karesi (birim/sn)")]
    public float jumpFallSpeed = 12f;
    [Tooltip("Kareler arası geçiş yumuşaklığı (büyük = daha hızlı)")]
    public float jumpPoseSharpness = 10f;
    [Tooltip("Zıplarken gövdeyi dikleştirme oranı (0 = klipteki gibi öne eğik, 1 = tam dik)")]
    [Range(0f, 1f)] public float jumpTorsoUpright = 0.8f;
    [Tooltip("Zıplarken başı dikleştirme oranı (0 = klipteki gibi aşağı bakar, 1 = tam karşıya bakar)")]
    [Range(0f, 1f)] public float jumpHeadUpright = 1f;

    [Header("Saldırı (kombo klibi)")]
    [Tooltip("Klipte elin en aşağıda olduğu anlar (sn). J'ye her basışta sıradaki vuruş oynar.")]
    public float[] strikeTimes = { 1.18f, 2.12f, 3.10f };
    [Tooltip("Her vuruşun toparlanmasının bittiği an (sn), strikeTimes ile aynı sırada")]
    public float[] swingEndTimes = { 1.35f, 2.25f, 3.25f };
    [Tooltip("Tuşa basıştan elin aşağı inmesine kadar geçen süre (sn). PlayerCombat.slashDelay ile aynı olmalı.")]
    public float windupTime = 0.06f;
    [Tooltip("Aşağı savuruşun oynatma hızı")]
    public float swingSpeed = 3f;
    [Tooltip("Vuruştan sonra toparlanma hızı")]
    public float recoverSpeed = 1.5f;
    [Tooltip("Bu süre içinde tekrar basılırsa kombo sıradaki vuruşla devam eder")]
    public float comboWindow = 0.5f;

    [Header("Kodla yürüme (koşma animasyonu yoksa)")]
    [Tooltip("Yürürken bacakları ve kolları kodla sallar. Animator klasörüne gerçek bir koşma animasyonu eklersen kapat.")]
    public bool proceduralWalk = true;
    [Tooltip("Birim yol başına adım döngüsü (büyük = daha sık adım)")]
    public float stepsPerUnit = 0.9f;
    [Tooltip("Uyluğun ileri/geri salınma açısı")]
    public float legSwing = 35f;
    [Tooltip("Bacak öne gelirken dizin bükülme açısı")]
    public float kneeBend = 50f;
    [Tooltip("Kolların salınma açısı")]
    public float armSwing = 15f;
    [Tooltip("Her adımda gövdenin yukarı-aşağı oynaması (birim)")]
    public float bobHeight = 0.04f;
    [Tooltip("Yürümeye başlarken/dururken geçiş hızı")]
    public float walkBlendSpeed = 10f;

    PlayerMovement movement;
    PlayerHealth health;
    PlayerCombat combat;
    Rigidbody2D rb;
    Renderer[] renderers;
    string currentState;
    float attackTimer;
    float strikeTimer;
    float lastAttackTime = -99f;
    int comboIndex;

    Transform leftUpperLeg, leftLowerLeg, rightUpperLeg, rightLowerLeg, leftUpperArm, rightUpperArm;
    Vector3 modelBasePosition;
    float walkPhase;
    float walkWeight;
    bool dead;
    static readonly int JumpTimeHash = Animator.StringToHash("JumpTime");
    bool hasJumpTime;
    float jumpClipLength;
    float jumpTime;
    float jumpWeight;
    Transform hipsBone, spineBone, headBone;

    void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        health = GetComponent<PlayerHealth>();
        combat = GetComponent<PlayerCombat>();
        rb = GetComponent<Rigidbody2D>();
        if (model != null)
        {
            renderers = model.GetComponentsInChildren<Renderer>(true);
            modelBasePosition = model.localPosition;
        }
        if (combat != null) combat.OnAttack += HandleAttack;
        if (health != null)
        {
            health.OnDied += HandleDied;
            health.OnRespawned += HandleRespawned;
        }

        if (animator != null && animator.isHuman)
        {
            leftUpperLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            leftLowerLeg = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            rightUpperLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            rightLowerLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            hipsBone = animator.GetBoneTransform(HumanBodyBones.Hips);
            spineBone = animator.GetBoneTransform(HumanBodyBones.Spine);
            headBone = animator.GetBoneTransform(HumanBodyBones.Head);
        }

        // Zıplama klibi JumpTime parametresiyle kontrol ediliyorsa uzunluğunu bul
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter p in animator.parameters)
                if (p.nameHash == JumpTimeHash) hasJumpTime = true;
            foreach (AnimationClip c in animator.runtimeAnimatorController.animationClips)
            {
                string n = c.name.ToLowerInvariant();
                bool deathClip = n.Contains("death") || n.Contains("dead") || n.Contains("die");
                if (!deathClip && (n.Contains("jump") || n.Contains("fall"))) { jumpClipLength = c.length; break; }
            }
            if (jumpClipLength <= 0f) hasJumpTime = false;
        }
    }

    void OnDestroy()
    {
        if (combat != null) combat.OnAttack -= HandleAttack;
        if (health != null)
        {
            health.OnDied -= HandleDied;
            health.OnRespawned -= HandleRespawned;
        }
    }

    // Ölüm animasyonu (Animator'de "Death" durumu varsa): bankta doğana kadar yerde kalır
    void HandleDied()
    {
        if (animator == null || !animator.HasState(0, Animator.StringToHash("Death"))) return;
        dead = true;
        attackTimer = 0f;
        strikeTimer = 0f;
        animator.speed = 1f;
        animator.CrossFadeInFixedTime("Death", 0.1f, 0, 0f);
        currentState = "Death";
    }

    void HandleRespawned()
    {
        dead = false;
        currentState = null; // Update bir sonraki karede Idle'a geçirir
    }

    // Büyü / güçlü kesik atarken de kılıç savurma animasyonu oynar
    public void PlayCast()
    {
        HandleAttack(0);
    }

    void HandleAttack(int vertical)
    {
        if (animator == null || strikeTimes.Length == 0 || dead) return;

        // Hızlı arka arkaya basınca sıradaki vuruş, yoksa ilk vuruş
        comboIndex = Time.time - lastAttackTime < comboWindow ? (comboIndex + 1) % strikeTimes.Length : 0;
        lastAttackTime = Time.time;

        // Savuruşun son kısmından başla: windupTime sonra el aşağıda (beyaz dalga o an çıkar)
        float strike = strikeTimes[comboIndex];
        float end = comboIndex < swingEndTimes.Length ? swingEndTimes[comboIndex] : strike;
        animator.speed = swingSpeed;
        animator.PlayInFixedTime("Attack", 0, Mathf.Max(0f, strike - windupTime * swingSpeed));
        currentState = "Attack";

        strikeTimer = windupTime;
        attackTimer = windupTime + Mathf.Max(0f, end - strike) / recoverSpeed;
    }

    void Update()
    {
        if (model == null) return;

        // Yöne dön
        float target = movement != null && movement.FacingDirection < 0 ? -facingAngle : facingAngle;
        model.localRotation = Quaternion.RotateTowards(
            model.localRotation, Quaternion.Euler(0f, target, 0f), turnSpeed * Time.deltaTime);

        // Dokunulmazken yanıp sön
        if (health != null && renderers != null)
        {
            bool visible = dead || !health.IsInvincible || Mathf.FloorToInt(Time.time * 20f) % 2 == 0;
            foreach (Renderer r in renderers) r.enabled = visible;
        }

        if (animator == null || movement == null || dead) return;

        if (attackTimer > 0f)
        {
            attackTimer -= Time.deltaTime;
            if (strikeTimer > 0f)
            {
                strikeTimer -= Time.deltaTime;
                if (strikeTimer <= 0f) animator.speed = recoverSpeed;
            }
            if (attackTimer > 0f) return;
            animator.speed = 1f;
            currentState = null;
        }

        UpdateJumpPose();

        string next;
        if (!movement.IsGrounded) next = "Jump";
        else if (rb != null && Mathf.Abs(rb.linearVelocity.x) > runThreshold) next = "Run";
        else next = "Idle";

        if (next != currentState)
        {
            animator.CrossFadeInFixedTime(next, blendTime);
            currentState = next;
        }
    }

    // Havadayken dikey hıza göre zıplama klibinin bir karesini gösterir:
    // yükselirken itiş, tepede toplanma, düşerken inişe hazırlık
    void UpdateJumpPose()
    {
        if (!hasJumpTime) return;
        float vy = rb != null ? rb.linearVelocity.y : 0f;
        float target = vy >= 0f
            ? Mathf.Lerp(jumpUpApexTime, jumpUpRiseTime, vy / Mathf.Max(0.01f, jumpRiseSpeed))
            : Mathf.Lerp(jumpUpApexTime, jumpUpFallTime, -vy / Mathf.Max(0.01f, jumpFallSpeed));

        // Yerdeyken bir sonraki zıplama doğrudan itiş karesinden başlasın
        if (movement.IsGrounded) jumpTime = jumpUpRiseTime;
        else jumpTime = Mathf.Lerp(jumpTime, target, 1f - Mathf.Exp(-jumpPoseSharpness * Time.deltaTime));

        animator.SetFloat(JumpTimeHash, Mathf.Clamp01(jumpTime / jumpClipLength));
    }

    // Animator pozu yazdıktan sonra bacak ve kolları adım döngüsüne göre döndürür
    void LateUpdate()
    {
        ApplyJumpPosture();
        if (!proceduralWalk || model == null || leftUpperLeg == null || rightUpperLeg == null) return;

        float speed = rb != null ? Mathf.Abs(rb.linearVelocity.x) : 0f;
        bool walking = currentState == "Run" && speed > runThreshold;
        walkWeight = Mathf.MoveTowards(walkWeight, walking ? 1f : 0f, walkBlendSpeed * Time.deltaTime);
        walkPhase = Mathf.Repeat(walkPhase + speed * stepsPerUnit * Time.deltaTime, 1f);

        if (walkWeight <= 0f)
        {
            model.localPosition = modelBasePosition;
            return;
        }

        // Modelin sağ ekseni etrafında döndürmek, karakter hangi yöne bakarsa baksın ileri/geri salınım verir.
        // Pozitif açı aşağı bakan bir kemiği geriye, negatif ileriye götürür.
        Vector3 axis = model.right;
        float phase = walkPhase * Mathf.PI * 2f;
        SwingLeg(leftUpperLeg, leftLowerLeg, phase, axis);
        SwingLeg(rightUpperLeg, rightLowerLeg, phase + Mathf.PI, axis);

        // Kollar karşı bacakla birlikte salınır
        float arm = Mathf.Sin(phase) * armSwing * walkWeight;
        Rotate(leftUpperArm, -arm, axis);
        Rotate(rightUpperArm, arm, axis);

        // Bacaklar dikey geçerken gövde en yüksekte
        float bob = (1f - Mathf.Abs(Mathf.Sin(phase))) * bobHeight * walkWeight;
        model.localPosition = modelBasePosition + Vector3.up * bob;
    }

    // Zıplama klibi (aşağı atlama) öne eğilip yere bakıyor: havadayken gövdeyi ve başı dikleştirir
    void ApplyJumpPosture()
    {
        bool jumping = hasJumpTime && !dead && currentState == "Jump";
        jumpWeight = Mathf.MoveTowards(jumpWeight, jumping ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, blendTime));
        if (jumpWeight <= 0f || model == null) return;

        Vector3 axis = model.right;
        // Gövde: kalçadan başa uzanan çizgiyi dikeye yaklaştır
        if (hipsBone != null && spineBone != null && headBone != null)
            Rotate(spineBone, PitchToUp(headBone.position - hipsBone.position, axis) * jumpTorsoUpright * jumpWeight, axis);
        // Baş: başın yukarı ekseni dikeye baksın
        if (headBone != null)
            Rotate(headBone, PitchToUp(headBone.up, axis) * jumpHeadUpright * jumpWeight, axis);
    }

    // Bir yönü, verilen eksen etrafında döndürerek dikeye getiren açı
    static float PitchToUp(Vector3 dir, Vector3 axis)
    {
        Vector3 flat = Vector3.ProjectOnPlane(dir, axis);
        if (flat.sqrMagnitude < 1e-6f) return 0f;
        return Vector3.SignedAngle(flat, Vector3.up, axis);
    }

    void SwingLeg(Transform upper, Transform lower, float phase, Vector3 axis)
    {
        Rotate(upper, Mathf.Sin(phase) * legSwing * walkWeight, axis);
        // Bacak geriden öne gelirken (havadayken) diz bükülür
        Rotate(lower, Mathf.Max(0f, -Mathf.Cos(phase)) * kneeBend * walkWeight, axis);
    }

    static void Rotate(Transform bone, float angle, Vector3 axis)
    {
        if (bone != null) bone.rotation = Quaternion.AngleAxis(angle, axis) * bone.rotation;
    }
}
