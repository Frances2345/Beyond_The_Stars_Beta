using UnityEngine;
using UnityEngine.UI;

// Destello rojo a pantalla completa que se desvanece gradualmente.
public class AstroDemolisherRedFlash : MonoBehaviour
{
    private static AstroDemolisherRedFlash instance;

    private Image overlay;
    private Color flashColor;
    private float duration;
    private float elapsed;
    private float peakAlpha;

    public static void Play(Color color, float duration, float peakAlpha)
    {
        if (instance == null)
        {
            CreateInstance();
        }

        instance.Begin(color, duration, peakAlpha);
    }

    private static void CreateInstance()
    {
        GameObject canvasObject = new GameObject("AstroDemolisherRedFlash");
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32760;
        canvasObject.AddComponent<CanvasScaler>();

        GameObject imageObject = new GameObject("Overlay");
        imageObject.transform.SetParent(canvasObject.transform, false);

        Image image = imageObject.AddComponent<Image>();
        image.raycastTarget = false;

        RectTransform rect = image.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        instance = canvasObject.AddComponent<AstroDemolisherRedFlash>();
        instance.overlay = image;
    }

    private void Begin(Color color, float durationValue, float peakAlphaValue)
    {
        flashColor = color;
        duration = Mathf.Max(0.01f, durationValue);
        peakAlpha = Mathf.Clamp01(peakAlphaValue);
        elapsed = 0f;

        overlay.color = new Color(flashColor.r, flashColor.g, flashColor.b, peakAlpha);
        overlay.enabled = true;
    }

    private void Update()
    {
        if (overlay == null) return;

        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
        float alpha = Mathf.Lerp(peakAlpha, 0f, t);

        overlay.color = new Color(flashColor.r, flashColor.g, flashColor.b, alpha);

        if (t >= 1f)
        {
            overlay.enabled = false;
        }
    }
}
