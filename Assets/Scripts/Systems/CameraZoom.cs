using UnityEngine;
using Unity.Cinemachine;

public class CameraZoom : MonoBehaviour
{
    public static bool IsZoomedOutAtLeast(float rangePercent)
    {
        CameraZoom zoom = FindFirstObjectByType<CameraZoom>();
        if (zoom == null || zoom.maxZoom <= zoom.minZoom) return false;
        float progress = Mathf.InverseLerp(zoom.minZoom, zoom.maxZoom, zoom.currentSize);
        return progress >= Mathf.Clamp01(rangePercent);
    }

    [Header("Zoom")]
    [Tooltip("Cuanto cambia el tamano por cada paso de la rueda.")]
    public float zoomStep = 4f;

    [Tooltip("Maximo acercamiento (valor mas chico = mas cerca).")]
    public float minZoom = 10f;

    [Tooltip("Maximo alejamiento (valor mas grande = ves mas mapa).")]
    public float maxZoom = 100f;

    [Tooltip("Que tan suave es el zoom.")]
    public float smoothSpeed = 12f;

    [Tooltip("Sensibilidad de la rueda del mouse.")]
    public float scrollSensitivity = 1f;

    private CinemachineCamera cineCamera;
    private float targetSize;
    private float currentSize;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<CameraZoom>() != null) return;
        GameObject go = new GameObject("CameraZoom");
        go.AddComponent<CameraZoom>();
        DontDestroyOnLoad(go);
    }

    void Update()
    {
        if (cineCamera == null)
        {
            cineCamera = FindFirstObjectByType<CinemachineCamera>();
            if (cineCamera == null) return;
            currentSize = cineCamera.Lens.OrthographicSize;
            targetSize = currentSize;
        }

        if (cineCamera.Follow == null && Player1.Instance != null)
        {
            cineCamera.Follow = Player1.Instance.transform;
        }

        float scroll = Input.mouseScrollDelta.y * scrollSensitivity;
        if (Mathf.Abs(scroll) > 0.01f)
        {
            targetSize -= scroll * zoomStep;
            targetSize = Mathf.Clamp(targetSize, minZoom, maxZoom);
        }

        float t = 1f - Mathf.Exp(-smoothSpeed * Time.unscaledDeltaTime);
        currentSize = Mathf.Lerp(currentSize, targetSize, t);
        cineCamera.Lens.OrthographicSize = currentSize;
    }
}
