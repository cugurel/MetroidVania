using System.Collections;
using UnityEngine;

// Kabuk Muhafız boss'unun 3D modeli (Warrok). GuardianBoss'un hareketlerini dinler ve animasyon oynatır:
//  - Bekleme / hazırlık: savaş duruşu          - Hücum: kodla koşan bacaklar
//  - Kılıç darbesi: kombo klibinin ilk vuruşu  - Sıçrama: zıplama klibi (dikey hıza göre)
//  - Kükreme / yere vurma: kolları kalkık duruş - Ölüm: ölüm klibi
// Vurulunca beyaz parlar, öfkelenince kızarır.
[DefaultExecutionOrder(60)]
public class BossModel3D : MonoBehaviour
{
    public Transform model;
    public Animator animator;

    [Header("Yön")]
    public float facingAngle = 110f;
    public float turnSpeed = 540f;

    [Header("Kılıç darbesi (kombo klibi)")]
    [Tooltip("Klipte elin en aşağıda olduğu an (sn)")]
    public float strikeTime = 1.18f;
    [Tooltip("Darbe anından ne kadar önce savurmaya başlasın (sn, klip zamanı)")]
    public float strikeLead = 0.3f;
    public float swingSpeed = 2.5f;
    [Tooltip("Kükreme / yere vurma için kullanılan kolları kalkık an (sn)")]
    public float roarPoseTime = 0.95f;

    [Header("Sıçrama (zıplama klibi)")]
    public float jumpRiseTime = 0.55f;
    public float jumpApexTime = 0.83f;
    public float jumpFallTime = 0.6f;

    [Header("Koşu (kodla)")]
    public float stepsPerUnit = 0.45f;
    public float legSwing = 40f;
    public float kneeBend = 55f;
    public float armSwing = 20f;

    [Header("Renk")]
    public Color normalTint = new Color(0.85f, 0.85f, 0.95f);
    public Color rageTint = new Color(1f, 0.55f, 0.5f);

    static readonly int JumpTimeHash = Animator.StringToHash("JumpTime");
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int ColorId = Shader.PropertyToID("_Color");

    GuardianBoss boss;
    EnemyHealth health;
    Renderer[] renderers;
    MaterialPropertyBlock block;
    string state;
    float actionTimer;
    float flashTimer;
    float walkPhase, walkWeight;
    float jumpClipLength = 0.83f;
    bool hasJumpTime;
    bool dead;
    Transform leftUpperLeg, leftLowerLeg, rightUpperLeg, rightLowerLeg, leftUpperArm, rightUpperArm;

    void Awake()
    {
        boss = GetComponent<GuardianBoss>();
        health = GetComponent<EnemyHealth>();
        block = new MaterialPropertyBlock();
        if (model != null) renderers = model.GetComponentsInChildren<Renderer>(true);
        if (boss != null) boss.OnMove += HandleMove;
        if (health != null) health.OnHit += HandleHit;

        // 3D model varken eski sprite gizlenir
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null && model != null) sr.enabled = false;

        if (animator != null)
        {
            animator.applyRootMotion = false;
            foreach (AnimatorControllerParameter p in animator.parameters)
                if (p.nameHash == JumpTimeHash) hasJumpTime = true;
            if (animator.runtimeAnimatorController != null)
                foreach (AnimationClip c in animator.runtimeAnimatorController.animationClips)
                    if (c.name.ToLowerInvariant().Contains("jump")) jumpClipLength = c.length;
            if (animator.isHuman)
            {
                leftUpperLeg = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                leftLowerLeg = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                rightUpperLeg = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                rightLowerLeg = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            }
        }
    }

    void OnDestroy()
    {
        if (boss != null) boss.OnMove -= HandleMove;
        if (health != null) health.OnHit -= HandleHit;
    }

    void Start()
    {
        Play("Idle", 0f, 0.1f);
        ApplyTint();
    }

    void HandleMove(string move)
    {
        if (animator == null) return;
        switch (move)
        {
            case "Slash":
                // Darbe anında el aşağı insin diye klibi darbeden biraz önceden hızlı oynat
                animator.speed = swingSpeed;
                animator.CrossFadeInFixedTime("Attack", 0.05f, 0, Mathf.Max(0f, strikeTime - strikeLead));
                state = "Attack";
                actionTimer = 0.55f;
                break;
            case "Roar":
            case "Slam":
                animator.speed = 1f;
                Play("Roar", roarPoseTime, 0.15f);
                actionTimer = move == "Roar" ? 1.2f : 0.6f;
                break;
            case "Leap":
                animator.speed = 1f;
                Play("Jump", 0f, 0.1f);
                actionTimer = 0f;
                break;
            case "Land":
                animator.speed = 1f;
                Play("Idle", 0f, 0.12f);
                break;
            case "Death":
                dead = true;
                animator.speed = 1f;
                if (animator.HasState(0, Animator.StringToHash("Death")))
                    animator.CrossFadeInFixedTime("Death", 0.1f, 0, 0f);
                state = "Death";
                break;
            case "Reset":
                dead = false;
                animator.speed = 1f;
                actionTimer = 0f;
                Play("Idle", 0f, 0f);
                break;
        }
    }

    void Play(string name, float time, float blend)
    {
        if (!animator.HasState(0, Animator.StringToHash(name))) return;
        animator.CrossFadeInFixedTime(name, blend, 0, time);
        state = name;
    }

    void HandleHit()
    {
        flashTimer = 0.08f;
    }

    void Update()
    {
        if (model == null || boss == null) return;

        // Boss'un baktığı yöne dön
        Quaternion target = Quaternion.Euler(0f, boss.Facing > 0 ? facingAngle : -facingAngle, 0f);
        model.localRotation = Quaternion.RotateTowards(model.localRotation, target, turnSpeed * Time.deltaTime);

        if (flashTimer > 0f) flashTimer -= Time.deltaTime;
        ApplyTint();

        if (animator == null || dead) return;

        if (actionTimer > 0f)
        {
            actionTimer -= Time.deltaTime;
            if (actionTimer <= 0f)
            {
                animator.speed = 1f;
                if (boss.Grounded) Play("Idle", 0f, 0.15f);
            }
            return;
        }

        // Havada: zıplama klibinin dikey hıza uyan karesi
        if (!boss.Grounded && state == "Jump" && hasJumpTime)
        {
            float vy = boss.Velocity.y;
            float t = vy >= 0f ? Mathf.Lerp(jumpApexTime, jumpRiseTime, vy / 14f)
                               : Mathf.Lerp(jumpApexTime, jumpFallTime, -vy / 14f);
            animator.SetFloat(JumpTimeHash, Mathf.Clamp01(t / jumpClipLength));
        }
    }

    void ApplyTint()
    {
        if (renderers == null) return;
        Color c = flashTimer > 0f ? Color.white * 2f : (boss != null && boss.IsEnraged ? rageTint : normalTint);
        foreach (Renderer r in renderers)
        {
            r.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            block.SetColor(ColorId, c);
            r.SetPropertyBlock(block);
        }
    }

    // Hücum ederken bacakları kodla koşturur (animator pozu yazdıktan sonra)
    void LateUpdate()
    {
        if (model == null || boss == null || dead || leftUpperLeg == null) return;
        float speed = Mathf.Abs(boss.Velocity.x);
        bool running = boss.Grounded && speed > 0.5f && state != "Attack";
        walkWeight = Mathf.MoveTowards(walkWeight, running ? 1f : 0f, 8f * Time.deltaTime);
        walkPhase = Mathf.Repeat(walkPhase + speed * stepsPerUnit * Time.deltaTime, 1f);
        if (walkWeight <= 0f) return;

        Vector3 axis = model.right;
        float phase = walkPhase * Mathf.PI * 2f;
        Swing(leftUpperLeg, leftLowerLeg, phase, axis);
        Swing(rightUpperLeg, rightLowerLeg, phase + Mathf.PI, axis);
        float arm = Mathf.Sin(phase) * armSwing * walkWeight;
        Rotate(leftUpperArm, -arm, axis);
        Rotate(rightUpperArm, arm, axis);
    }

    void Swing(Transform upper, Transform lower, float phase, Vector3 axis)
    {
        Rotate(upper, Mathf.Sin(phase) * legSwing * walkWeight, axis);
        Rotate(lower, Mathf.Max(0f, -Mathf.Cos(phase)) * kneeBend * walkWeight, axis);
    }

    static void Rotate(Transform bone, float angle, Vector3 axis)
    {
        if (bone != null) bone.rotation = Quaternion.AngleAxis(angle, axis) * bone.rotation;
    }
}
