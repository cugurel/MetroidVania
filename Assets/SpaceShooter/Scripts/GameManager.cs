using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Skor, can göstergesi, oyun sonu ve yeniden başlatma.
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Arayüz")]
    public Text scoreText;
    public Text healthText;
    public Text gameOverText;

    public bool IsGameOver { get; private set; }
    int score;

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        if (gameOverText != null) gameOverText.gameObject.SetActive(false);
        UpdateScoreText();
    }

    void Update()
    {
        // Oyun bittiyse R tuşuyla yeniden başlat
        Keyboard kb = Keyboard.current;
        if (IsGameOver && kb != null && kb.rKey.wasPressedThisFrame)
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void AddScore(int amount)
    {
        if (IsGameOver) return;
        score += amount;
        UpdateScoreText();
    }

    public void UpdateHealth(int health)
    {
        if (healthText != null) healthText.text = "Can: " + health;
    }

    public void GameOver()
    {
        if (IsGameOver) return;
        IsGameOver = true;
        if (gameOverText != null)
        {
            gameOverText.text = "OYUN BİTTİ\nSkor: " + score + "\n\nYeniden başlamak için R";
            gameOverText.gameObject.SetActive(true);
        }
    }

    void UpdateScoreText()
    {
        if (scoreText != null) scoreText.text = "Skor: " + score;
    }
}
