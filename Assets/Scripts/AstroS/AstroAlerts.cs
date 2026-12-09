using UnityEngine;
using TMPro;
using System.Collections;
using UnityEngine.UI;
using System;

/// <summary>Small runtime HUD for temporary Astro threat warnings.</summary>
public class AstroAlerts : MonoBehaviour
{
    private static AstroAlerts instance;
    private TextMeshProUGUI label;
    private RectTransform panel;
    private Coroutine activeNotice;
    private float markedUntil;
    public static event Action OnPlayerMarked;

    public static void SpyDetected() => EnsureInstance()?.Show("ESPIA DETECTADO", new Color(0.25f, 0.9f, 1f, 0.85f), 1.5f, true);
    public static void PositionCompromised()
    {
        var ui = EnsureInstance();
        if (ui == null) return;
        ui.markedUntil = Time.time + 3f;
        ui.Show("TU POSICION HA SIDO COMPROMETIDA", new Color(1f, 0.3f, 0.3f, 0.72f), 3f, false);
        OnPlayerMarked?.Invoke();
    }
    public static bool IsPlayerMarked => instance != null && Time.time < instance.markedUntil;

    private static AstroAlerts EnsureInstance()
    {
        if (instance != null) return instance;
        var go = new GameObject("Astro Alerts HUD");
        instance = go.AddComponent<AstroAlerts>();
        return instance;
    }

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this; DontDestroyOnLoad(gameObject);
        var canvasGo = new GameObject("Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 100;
        var box = new GameObject("Aviso", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        box.transform.SetParent(canvasGo.transform, false); panel = box.GetComponent<RectTransform>();
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.78f); panel.sizeDelta = new Vector2(620, 96);
        var image = box.GetComponent<UnityEngine.UI.Image>(); image.color = new Color(0.06f, 0.03f, 0.13f, 0.68f);
        var textObject = new GameObject("Texto", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(box.transform, false);
        var textRect = textObject.GetComponent<RectTransform>(); textRect.anchorMin = Vector2.zero; textRect.anchorMax = Vector2.one; textRect.offsetMin = new Vector2(12, 8); textRect.offsetMax = new Vector2(-12, -8);
        label = textObject.GetComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null) label.font = TMP_Settings.defaultFontAsset;
        label.alignment = TextAlignmentOptions.Center; label.fontSize = 24; label.textWrappingMode = TextWrappingModes.Normal;
        label.text = "";
    }

    private void Show(string text, Color color, float duration, bool hologram)
    {
        if (label == null) return;
        if (activeNotice != null) StopCoroutine(activeNotice);
        activeNotice = StartCoroutine(ShowRoutine(text, color, duration, hologram));
    }

    private IEnumerator ShowRoutine(string text, Color color, float duration, bool hologram)
    {
        label.text = text; label.color = color; panel.gameObject.SetActive(true);
        var image = panel.GetComponent<UnityEngine.UI.Image>();
        float elapsed = 0;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float pulse = hologram ? (0.55f + 0.45f * Mathf.PingPong(Time.unscaledTime * 5f, 1f)) : 1f;
            label.text = hologram ? "ESPIA DETECTADO" : "TU UBICACION HA SIDO COMPROMETIDA\nRETIRATE INMEDIATAMENTE...";
            label.color = color; label.alpha = pulse; image.color = new Color(color.r * 0.12f, color.g * 0.12f, color.b * 0.12f, color.a * pulse * 0.6f);
            yield return null;
        }
        label.text = ""; panel.gameObject.SetActive(false); activeNotice = null;
    }
}


