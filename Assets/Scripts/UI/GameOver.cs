using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class GameOver : MonoBehaviour
{
    public GameObject gameOverPanel;
    [SerializeField] private TMP_Text causeOfDeathText;
    private bool isGameOver = false;


    void Start()
    {
        if(gameOverPanel != null)
        {
            gameOverPanel.SetActive(false);
        }
        if (causeOfDeathText == null && gameOverPanel != null)
        {
            var textObject = new GameObject("DeathCause", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(gameOverPanel.transform, false);
            var rect = textObject.GetComponent<RectTransform>(); rect.anchorMin = new Vector2(0.5f, 0.28f); rect.anchorMax = new Vector2(0.5f, 0.28f); rect.sizeDelta = new Vector2(650f, 70f);
            causeOfDeathText = textObject.GetComponent<TMP_Text>();
            if (TMP_Settings.defaultFontAsset != null) causeOfDeathText.font = TMP_Settings.defaultFontAsset;
            causeOfDeathText.alignment = TextAlignmentOptions.Center; causeOfDeathText.fontSize = 28f; causeOfDeathText.color = Color.white;
        }

        if (Player1.Instance != null)
        {
            Player1.Instance.OnDied += ShowGameOver;
        }
    }

    private void ShowGameOver()
    {
        if (isGameOver) return;
        {
            isGameOver = true;
            Time.timeScale = 0f;
        }

        if (gameOverPanel != null)
        {
            if (causeOfDeathText != null && Player1.Instance != null)
                causeOfDeathText.text = "CAUSA DE MUERTE: " + Player1.Instance.LastAttackerName;
            gameOverPanel.SetActive(true);
        }
    }


    public void RestartLevel()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void GoMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("Menu");
    }

    private void OnDestroy()
    {
        if (Player1.Instance != null)
        {
            Player1.Instance.OnDied -= ShowGameOver;
        }
    }

    void Update()
    {
        
    }
}
