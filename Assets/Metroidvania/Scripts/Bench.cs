using UnityEngine;

// Bank: yanındayken W / ↑ ile otur. Canın dolar ve öldüğünde burada doğarsın.
public class Bench : MonoBehaviour
{
    [Tooltip("Oturunca karakterin duracağı nokta (banka göre)")]
    public Vector3 sitOffset = new Vector3(0f, 0.3f, 0f);

    PlayerHealth playerInside;

    void OnTriggerEnter2D(Collider2D other)
    {
        PlayerHealth player = other.GetComponent<PlayerHealth>();
        if (player == null) return;
        playerInside = player;
        PlayerCharms charms = player.GetComponent<PlayerCharms>();
        player.ShowMessage(charms != null && charms.HasAnyCharm
            ? "Banka oturmak ve tılsımlarını değiştirmek için W / ↑"
            : "Banka oturmak için W / ↑");
    }

    void OnTriggerExit2D(Collider2D other)
    {
        if (playerInside != null && other.gameObject == playerInside.gameObject)
            playerInside = null;
    }

    void Update()
    {
        if (playerInside == null) return;
        PlayerMovement movement = playerInside.GetComponent<PlayerMovement>();
        if (movement != null && movement.IsGrounded && HKInput.InteractPressed)
        {
            playerInside.RestAtBench(transform.position + sitOffset);
            // Tılsım varsa takıp çıkarma menüsü açılır
            PlayerCharms charms = playerInside.GetComponent<PlayerCharms>();
            if (charms != null && charms.HasAnyCharm) charms.OpenCharmMenu();
        }
    }
}
