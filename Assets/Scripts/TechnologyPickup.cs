using UnityEngine;
using TMPro;

public class TechnologyPickup : MonoBehaviour
{
    public enum UpgradeKind { TrooperBullets, ChargedShot, Invisibility }
    public UpgradeKind upgradeKind = UpgradeKind.TrooperBullets;
    public string message = "Tecnología encontrada";
    public float lifetime = 20f;
    public float bobAmplitude = 0.4f;
    public float bobSpeed = 2f;
    public float rotationSpeed = 45f;
    public float textHeight = 2.2f;
    public float textScale = 0.3f;
    public float textFontSize = 5f;
    public Transform visualRoot;

    private Vector3 startPosition;
    private bool collected;

    private void Start()
    {
        startPosition = transform.position;

        if (visualRoot == null)
        {
            visualRoot = transform.Find("Visual");
        }

        CreateLabel();
        Destroy(gameObject, lifetime);
    }

    private void Update()
    {
        if (collected)
        {
            return;
        }

        transform.position = startPosition + Vector3.up * (Mathf.Sin(Time.time * bobSpeed) * bobAmplitude);

        if (visualRoot != null)
        {
            visualRoot.Rotate(0f, 0f, rotationSpeed * Time.deltaTime);
        }
    }

    private void CreateLabel()
    {
        GameObject labelObject = new GameObject("Texto");
        labelObject.transform.SetParent(transform, false);
        labelObject.transform.localPosition = Vector3.up * textHeight;
        labelObject.transform.localScale = Vector3.one * textScale;

        TextMeshPro label = labelObject.AddComponent<TextMeshPro>();
        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        if (font == null)
        {
            font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        }

        if (font != null)
        {
            label.font = font;
        }

        label.text = message;
        label.fontSize = textFontSize;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(0.55f, 1f, 1f);
        label.outlineWidth = 0.2f;
        label.outlineColor = Color.black;

        MeshRenderer labelRenderer = labelObject.GetComponent<MeshRenderer>();
        if (labelRenderer != null)
        {
            labelRenderer.sortingOrder = 30;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (collected)
        {
            return;
        }

        if (!other.CompareTag("Player"))
        {
            return;
        }

        Player1 player = other.GetComponent<Player1>();
        if (player == null)
        {
            player = other.GetComponentInParent<Player1>();
        }

        if (player == null)
        {
            player = Player1.Instance;
        }

        if (player == null)
        {
            return;
        }

        collected = true;
        if (upgradeKind == UpgradeKind.TrooperBullets) player.UpgradeBullets();
        else if (upgradeKind == UpgradeKind.ChargedShot) player.UnlockChargedShot();
        else player.UnlockInvisibility();

        if (Level1SoundManager.Instance != null && Level1SoundManager.Instance.MonoliumCollectClip != null)
        {
            Level1SoundManager.Instance.PlayClip(Level1SoundManager.Instance.MonoliumCollectClip, transform.position);
        }

        Destroy(gameObject);
    }
}
