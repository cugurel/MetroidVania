using UnityEngine;

// Oyuncu bu alana girince ekranda bir mesaj gösterir (ipucu, tabela vb.).
public class MessageZone : MonoBehaviour
{
    [TextArea] public string message;
    [Tooltip("Sadece ilk girişte göster")]
    public bool showOnce = true;

    bool shown;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (showOnce && shown) return;
        PlayerHealth player = other.GetComponent<PlayerHealth>();
        if (player == null) return;

        shown = true;
        player.ShowMessage(message);
    }
}
