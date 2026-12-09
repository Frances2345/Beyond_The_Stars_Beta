using UnityEngine;
using TMPro;

public class ScoreUI : MonoBehaviour
{
    public TextMeshProUGUI scoreText;

    void Start()
    {
        if(ScoreManager.Instance != null)
        {
            ScoreManager.Instance.OnScoreChanged += UpdateScoreText;
            UpdateScoreText(0);
        }
    }

    private void UpdateScoreText(int newScore)
    {
        scoreText.text = GetThreatLevel(newScore);
    }

    private static string GetThreatLevel(int score)
    {
        if (score >= 1000) return "Máximo";
        if (score >= 700) return "Apocalíptico";
        if (score >= 450) return "Crítico";
        if (score >= 250) return "Extremo";
        if (score >= 150) return "Muy alto";
        if (score >= 100) return "Alto";
        if (score >= 60) return "Medio";
        if (score >= 45) return "Medio alto";
        if (score >= 30) return "Medio bajo";
        if (score >= 15) return "Bajo";
        return "Muy bajo";
    }

    public void OnDestroy()
    {
        if(ScoreManager.Instance != null)
        {
            ScoreManager.Instance.OnScoreChanged -= UpdateScoreText;
        }

    }
}
