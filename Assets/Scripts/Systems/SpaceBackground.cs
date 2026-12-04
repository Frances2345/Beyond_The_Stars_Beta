using UnityEngine;
using Unity.Cinemachine;

[DefaultExecutionOrder(1000)]
public class SpaceBackground : MonoBehaviour
{
    public float sizeMargin = 1.22f;
    public float depth = 50f;
    public int sortingOrder = -32000;

    private Camera targetCamera;
    private GameObject bgObject;
    private SpriteRenderer bgRenderer;
    private Material bgMaterial;
    private Sprite whiteSprite;
    private Texture2D whiteTexture;
    private bool oldDisabled;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<SpaceBackground>() != null) return;

        GameObject go = new GameObject("SpaceBackgroundManager");
        go.AddComponent<SpaceBackground>();
        DontDestroyOnLoad(go);
    }

    void Start()
    {
        CreateResources();
    }

    void CreateResources()
    {
        if (whiteTexture == null)
        {
            whiteTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            whiteTexture.SetPixel(0, 0, Color.white);
            whiteTexture.Apply();
            whiteTexture.wrapMode = TextureWrapMode.Clamp;
            whiteTexture.filterMode = FilterMode.Point;
            whiteSprite = Sprite.Create(whiteTexture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            whiteSprite.name = "SpaceBackgroundWhite";
        }

        if (bgMaterial == null)
        {
            Shader shader = Resources.Load<Shader>("SpaceBackground");
            if (shader == null) shader = Shader.Find("BeyondStars/SpaceBackground");
            if (shader == null)
            {
                Debug.LogError("SpaceBackground: no se encontro el shader BeyondStars/SpaceBackground.");
                return;
            }

            bgMaterial = new Material(shader);
            bgMaterial.name = "AnimatedSpaceBackground";
        }
    }

    void LateUpdate()
    {
        Camera cam = Camera.main;
        CinemachineCamera cine = FindFirstObjectByType<CinemachineCamera>();

        if (cam == null || cine == null)
        {
            if (bgObject != null) bgObject.SetActive(false);
            targetCamera = null;
            return;
        }

        if (bgMaterial == null)
        {
            CreateResources();
            if (bgMaterial == null) return;
        }

        if (bgObject == null || targetCamera != cam)
        {
            AttachTo(cam);
        }

        if (!oldDisabled)
        {
            DisableOldBackgrounds();
        }

        UpdateView(cam);
    }

    void AttachTo(Camera cam)
    {
        if (bgObject == null)
        {
            bgObject = new GameObject("AnimatedSpaceBackground");
            bgObject.layer = cam.gameObject.layer;
            bgRenderer = bgObject.AddComponent<SpriteRenderer>();
            bgRenderer.sprite = whiteSprite;
            bgRenderer.sharedMaterial = bgMaterial;
            bgRenderer.sortingLayerName = "Default";
            bgRenderer.sortingOrder = sortingOrder;
        }

        bgObject.transform.SetParent(cam.transform, false);
        bgObject.transform.localPosition = new Vector3(0f, 0f, depth);
        bgObject.transform.localRotation = Quaternion.identity;
        bgObject.transform.localScale = Vector3.one;
        bgObject.SetActive(true);

        targetCamera = cam;
        oldDisabled = false;
    }

    void UpdateView(Camera cam)
    {
        float height = cam.orthographicSize * 2f * sizeMargin;
        float width = height * cam.aspect;
        bgObject.transform.localScale = new Vector3(width, height, 1f);

        Vector3 p = cam.transform.position;
        bgMaterial.SetVector("_CamPos", new Vector4(p.x, p.y, 0f, 0f));
    }

    void DisableOldBackgrounds()
    {
        Transform[] all = FindObjectsByType<Transform>(FindObjectsSortMode.None);
        foreach (Transform t in all)
        {
            if (t == null) continue;
            if (t.name == "MundoAbierto" || t.name == "Calsoski")
            {
                t.gameObject.SetActive(false);
            }
        }

        oldDisabled = true;
    }

    void OnDestroy()
    {
        if (bgMaterial != null) Destroy(bgMaterial);
        if (whiteSprite != null) Destroy(whiteSprite);
        if (whiteTexture != null) Destroy(whiteTexture);
    }
}
