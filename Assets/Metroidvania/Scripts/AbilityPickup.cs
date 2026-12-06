using UnityEngine;

public enum Ability
{
    Dash,
    WallJump,
    DoubleJump,
    SwordUpgrade,
    MaskShard,
    ShadowDash,
    Charm
}

// Toplanınca oyuncuya yeni bir yetenek açan obje.
public class AbilityPickup : MonoBehaviour
{
    public Ability ability;
    [Tooltip("Ability = Charm ise verilecek tılsım")]
    public Charm charm;
    [Tooltip("Kayıtta bu eşyayı tanıyan ad. Boş = yetenek adı (aynı türden birden çok eşya varsa doldur)")]
    public string saveId;
    public float bobAmplitude = 0.15f;
    public float bobSpeed = 3f;

    Vector3 startPos;

    void Start()
    {
        // Kayıtta zaten alınmışsa bir daha çıkmasın
        if (SaveGame.IsCollected(SaveId))
        {
            Destroy(gameObject);
            return;
        }
        startPos = transform.position;
    }

    string SaveId => !string.IsNullOrEmpty(saveId) ? saveId : ability == Ability.Charm ? "charm_" + charm : ability.ToString();

    void Update()
    {
        transform.position = startPos + Vector3.up * Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        PlayerMovement movement = other.GetComponent<PlayerMovement>();
        if (movement == null) return;

        string message;
        switch (ability)
        {
            case Ability.Dash:
                movement.canDash = true;
                message = "GÖLGE PELERİNİ! K / Shift / C ile ileri atıl. Dikenli çukuru zıplayıp havada atılarak geçebilirsin.";
                break;
            case Ability.WallJump:
                movement.canWallJump = true;
                message = "PENÇE ELDİVENİ! Havada duvara doğru bas ve kay, Boşluk ile duvardan zıpla.";
                break;
            case Ability.MaskShard:
                PlayerHealth owner = other.GetComponent<PlayerHealth>();
                if (owner != null) owner.AddMaxMask();
                message = "MASKE PARÇASI! Canın bir maske arttı.";
                break;
            case Ability.ShadowDash:
                movement.canShadowDash = true;
                message = "GÖLGE ATILIŞI! Dash yaparken gölgeye dönüşürsün: mor gölge perdelerinden ve düşmanların içinden geçersin.";
                break;
            case Ability.Charm:
                PlayerCharms charms = other.GetComponent<PlayerCharms>();
                if (charms != null) charms.Give(charm);
                CharmInfo info = PlayerCharms.Info(charm);
                message = "TILSIM: " + (info != null ? info.name.ToUpper() : charm.ToString()) + "! " +
                          (info != null ? info.description : "") + " Bankta oturunca takabilirsin.";
                break;
            case Ability.SwordUpgrade:
                PlayerCombat combat = other.GetComponent<PlayerCombat>();
                if (combat != null) combat.damage++;
                message = "USTANIN KILICI! Kılıcın artık daha fazla hasar veriyor.";
                break;
            default:
                movement.canDoubleJump = true;
                message = "KANATLAR! Havadayken bir kez daha zıplayabilirsin.";
                break;
        }

        PlayerHealth health = other.GetComponent<PlayerHealth>();
        if (health != null) health.ShowMessage(message);

        SoundFX.Play(Sfx.Pickup, 1f, 0f);
        SaveGame.RecordPickup(other.gameObject, SaveId);
        Destroy(gameObject);
    }
}
