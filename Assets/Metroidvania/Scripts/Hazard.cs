using UnityEngine;

// Dikenler: değen oyuncu 1 can kaybeder ve son güvenli noktaya döner.
// Aşağı vuruşla üzerinden sekilebilir (PlayerCombat bunu kontrol eder).
public class Hazard : MonoBehaviour
{
    void OnTriggerEnter2D(Collider2D other)
    {
        PlayerHealth player = other.GetComponent<PlayerHealth>();
        if (player != null) player.HazardHit();
    }
}
