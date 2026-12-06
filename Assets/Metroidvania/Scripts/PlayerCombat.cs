using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Kılıç saldırısı: yana, yukarı ve (havadayken) aşağı.
// Aşağı vuruş düşmana veya dikene değerse karakter yukarı seker (pogo).
[RequireComponent(typeof(PlayerMovement))]
public class PlayerCombat : MonoBehaviour
{
    public int damage = 1;
    public float attackCooldown = 0.35f;

    [Header("Vuruş alanları")]
    public Vector2 sideSize = new Vector2(1.6f, 1.1f);
    public float sideReach = 1.0f;
    public Vector2 verticalSize = new Vector2(1.2f, 1.6f);
    public float verticalReach = 1.2f;

    [Header("Vuruş hissi")]
    public float pogoForce = 13f;
    public float sideRecoil = 5f;
    public float enemyKnockback = 8f;
    [Tooltip("Düşmana vurunca oyunun donma süresi (sn)")]
    public float hitStop = 0.05f;
    [Tooltip("Düşmanı öldürünce donma süresi (sn)")]
    public float killHitStop = 0.1f;
    [Tooltip("Kamera sarsıntısı gücü (birim)")]
    public float hitShake = 0.12f;
    public float killShake = 0.25f;
    public int hitSparks = 6;
    public int killSparks = 14;
    public int hazardSparks = 4;

    [Header("Görsel")]
    public SpriteRenderer slash;
    public float slashShowTime = 0.1f;
    [Tooltip("Vuruşun (beyaz dalga + hasar) tuşa bastıktan ne kadar sonra olacağı (sn). PlayerModel3D.windupTime ile aynı olmalı ki el aşağıdayken olsun.")]
    public float slashDelay = 0.06f;

    // Saldırı yapıldığında çağrılır (animasyon için). Parametre: 1 yukarı, -1 aşağı, 0 yana
    public event System.Action<int> OnAttack;
    // Kılıç bir düşmana isabet edince (tılsımlar dinler)
    public event System.Action OnEnemyHit;

    PlayerMovement movement;
    PlayerHealth health;
    Collider2D ownCollider;
    ContactFilter2D filter;
    readonly List<Collider2D> results = new List<Collider2D>();
    float nextAttackTime;
    Coroutine attackRoutine;

    void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        health = GetComponent<PlayerHealth>();
        ownCollider = GetComponent<Collider2D>();
        filter = new ContactFilter2D { useTriggers = true }; // düşmanlar ve dikenler trigger
        if (slash != null)
        {
            slash.enabled = false;
            HitFeedback.SparkMaterial = slash.sharedMaterial;
        }

        // Uzaktan saldırılar: sahnede eklenmemişse oyun başında ekle
        if (GetComponent<PlayerSpells>() == null) gameObject.AddComponent<PlayerSpells>();
        if (GetComponent<PlayerWallet>() == null) gameObject.AddComponent<PlayerWallet>();
        if (GetComponent<PlayerCharms>() == null) gameObject.AddComponent<PlayerCharms>();
    }

    void Update()
    {
        if (movement.Frozen || movement.IsDashing || movement.IsDiving) return;
        if (Time.time < nextAttackTime) return;
        if (!HKInput.AttackPressed) return;

        nextAttackTime = Time.time + attackCooldown;

        // Yön: yukarı basılıysa yukarı, havadayken aşağı basılıysa aşağı, yoksa yana
        float y = HKInput.MoveY;
        int vertical = 0;
        if (y > 0.5f) vertical = 1;
        else if (y < -0.5f && !movement.IsGrounded) vertical = -1;

        // Animasyon hemen başlar; vuruş, el aşağı indiğinde (slashDelay sonra) gerçekleşir
        if (OnAttack != null) OnAttack(vertical);
        SoundFX.Play(Sfx.Swing);
        if (attackRoutine != null) StopCoroutine(attackRoutine);
        attackRoutine = StartCoroutine(AttackRoutine(vertical, movement.FacingDirection));
    }

    IEnumerator AttackRoutine(int vertical, int facing)
    {
        if (slash != null) slash.enabled = false;
        if (slashDelay > 0f) yield return new WaitForSeconds(slashDelay);

        Vector2 pos = transform.position;
        Vector2 dir = vertical == 0 ? new Vector2(facing, 0f) : new Vector2(0f, vertical);
        Vector2 center = pos + dir * (vertical == 0 ? sideReach : verticalReach);
        Vector2 size = vertical == 0 ? sideSize : verticalSize;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

        bool hitEnemy = false;
        bool killedEnemy = false;
        bool hitHazard = false;
        bool hitWall = false;

        results.Clear();
        Physics2D.OverlapBox(center, size, 0f, filter, results);
        foreach (Collider2D c in results)
        {
            if (c == ownCollider) continue;

            BreakableWall wall = c.GetComponent<BreakableWall>();
            if (wall != null)
            {
                wall.Hit(c.ClosestPoint(pos), dir);
                hitWall = true;
                continue;
            }

            EnemyHealth enemy = c.GetComponentInParent<EnemyHealth>();
            if (enemy != null && !enemy.IsDead)
            {
                if (!enemy.TakeHit(damage, dir * enemyKnockback))
                {
                    hitWall = true; // kalkana çarptı: geri tep ama ruh kazanma
                    continue;
                }
                hitEnemy = true;
                if (enemy.IsDead) killedEnemy = true;
                HitFeedback.Sparks(c.ClosestPoint(pos), dir, enemy.IsDead ? killSparks : hitSparks, Color.white);
                continue;
            }

            if (c.GetComponent<Hazard>() != null)
            {
                hitHazard = true;
                HitFeedback.Sparks(c.ClosestPoint(pos), -dir, hazardSparks, new Color(1f, 0.85f, 0.5f), 7f, 50f, 0.15f);
            }
        }

        if (hitEnemy && health != null) health.AddSoul(health.soulPerHit);
        if (hitEnemy && OnEnemyHit != null) OnEnemyHit();

        if (killedEnemy)
        {
            SoundFX.Play(Sfx.Kill);
            HitFeedback.HitStop(killHitStop);
            HitFeedback.Shake(killShake, 0.2f);
        }
        else if (hitEnemy)
        {
            SoundFX.Play(Sfx.Hit);
            HitFeedback.HitStop(hitStop);
            HitFeedback.Shake(hitShake, 0.12f);
        }
        else if (hitHazard)
        {
            SoundFX.Play(Sfx.Clink);
            HitFeedback.Shake(hitShake * 0.5f, 0.08f);
        }

        if (vertical == -1 && (hitEnemy || hitHazard || hitWall))
            movement.Pogo(pogoForce);
        else if (vertical == 0 && (hitEnemy || hitWall))
            movement.Recoil(-facing * sideRecoil, 0.08f);

        // Beyaz dalga
        if (slash != null)
        {
            slash.transform.position = new Vector3(center.x, center.y, 0f);
            slash.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            slash.enabled = true;
            yield return new WaitForSeconds(slashShowTime);
            slash.enabled = false;
        }
        attackRoutine = null;
    }

    // Seçiliyken vuruş alanlarını sahnede göster
    void OnDrawGizmosSelected()
    {
        Vector3 p = transform.position;
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(p + Vector3.right * sideReach, sideSize);
        Gizmos.DrawWireCube(p + Vector3.left * sideReach, sideSize);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(p + Vector3.up * verticalReach, verticalSize);
        Gizmos.DrawWireCube(p + Vector3.down * verticalReach, verticalSize);
    }
}
