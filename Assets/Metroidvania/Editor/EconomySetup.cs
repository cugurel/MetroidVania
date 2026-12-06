using System.Linq;
using UnityEditor;
using UnityEngine;

// Tüccarı sahneye koyar: başlangıçtaki bankın solundaki köşeye (bankın W alanıyla çakışmasın diye).
public static class EconomySetup
{
    // Tüccar yoksa ekler. Eklediyse true döner.
    public static bool EnsureMerchant()
    {
        if (Object.FindAnyObjectByType<Merchant>() != null) return false;

        Bench firstBench = Object.FindObjectsByType<Bench>().OrderBy(b => b.transform.position.x).FirstOrDefault();
        Vector3 position = firstBench != null
            ? firstBench.transform.position + new Vector3(-5.2f, -0.5f, 0f)
            : new Vector3(1.8f, 3f, 0f);

        var go = new GameObject("Merchant");
        go.transform.position = position;
        GameObject objects = GameObject.Find("Objects");
        if (objects != null) go.transform.SetParent(objects.transform, true);
        go.AddComponent<SpriteRenderer>().sprite = null; // görüntüsü oyun başında kodla çizilir
        go.AddComponent<BoxCollider2D>();
        go.AddComponent<Merchant>();
        Undo.RegisterCreatedObjectUndo(go, "Merchant");
        return true;
    }
}
