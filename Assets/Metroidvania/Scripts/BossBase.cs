using UnityEngine;

// Tüm boss'ların ortak parçası. BossArena ve BossHealthBar boss'la bu sınıf üzerinden konuşur,
// böylece her boss kendi saldırılarını yazar ama arena / can barı / kayıt ortak kalır.
[RequireComponent(typeof(EnemyHealth))]
public abstract class BossBase : MonoBehaviour
{
    public string displayName = "BOSS";
    [Tooltip("Kayıtta bu boss'u tanıyan ad. Boş = ilk boss (Kabuk Muhafız, eski kayıtlarla uyumlu)")]
    public string bossId;

    public EnemyHealth Health { get; protected set; }

    // Boss ölüm sahnesi bitince çağrılır
    public event System.Action OnDefeated;

    public abstract void Wake();

    // Oyuncu ölünce: başa dön, uyu, canı fulle
    public abstract void ResetBoss();

    protected void RaiseDefeated()
    {
        if (OnDefeated != null) OnDefeated();
    }
}
