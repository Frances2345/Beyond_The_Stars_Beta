using UnityEngine;

public class EnergyTrail : MonoBehaviour
{
    public Color startColor = new Color(0.35f, 0.9f, 1f, 0.85f);
    public Color endColor = new Color(0.35f, 0.9f, 1f, 0f);
    public float trailTime = 0.18f;
    public float startWidth = 0.55f;
    public float endWidth = 0f;
    public int sortingOrder = 0;

    private TrailRenderer trail;
    private Material trailMaterial;

    private void Awake()
    {
        EnsureTrail();
    }

    public void Configure(Color color, float width, float time)
    {
        startColor = new Color(color.r, color.g, color.b, Mathf.Max(color.a, 0.75f));
        endColor = new Color(color.r, color.g, color.b, 0f);
        startWidth = width;
        trailTime = time;
        Apply();
    }

    private void EnsureTrail()
    {
        if (trail == null)
        {
            trail = GetComponent<TrailRenderer>();
        }

        if (trail == null)
        {
            trail = gameObject.AddComponent<TrailRenderer>();
        }

        Apply();
    }

    private void Apply()
    {
        if (trail == null)
        {
            return;
        }

        if (trailMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }

            if (shader != null)
            {
                trailMaterial = new Material(shader);
                trailMaterial.name = "EnergyTrailMaterial";
            }
        }

        if (trailMaterial != null)
        {
            trail.material = trailMaterial;
        }

        trail.time = trailTime;
        trail.startWidth = startWidth;
        trail.endWidth = endWidth;
        trail.startColor = startColor;
        trail.endColor = endColor;
        trail.minVertexDistance = 0.05f;
        trail.numCapVertices = 4;
        trail.numCornerVertices = 4;
        trail.textureMode = LineTextureMode.Stretch;
        trail.sortingOrder = sortingOrder;
        trail.autodestruct = false;
        trail.emitting = true;
    }

    public static void Attach(GameObject target, Color color, float width, float time)
    {
        if (target == null)
        {
            return;
        }

        EnergyTrail energyTrail = target.GetComponent<EnergyTrail>();
        if (energyTrail == null)
        {
            energyTrail = target.AddComponent<EnergyTrail>();
        }

        energyTrail.Configure(color, width, time);
    }

    private void OnDestroy()
    {
        if (trailMaterial != null)
        {
            Destroy(trailMaterial);
        }
    }
}
