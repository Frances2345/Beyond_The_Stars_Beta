using UnityEngine;
using System.Collections.Generic;

// Onda expansiva circular (solo contorno, sin relleno) del AstroDemolisher.
// Destruye asteroides y enemigos a su paso. El jugador puede bloquearla con el escudo.
public class AstroDemolisherWave : MonoBehaviour
{
    private float maxRadius;
    private float expandSpeed;
    private float ringWidth;
    private float damage;
    private float blockedKnockbackForce;
    private Color ringColor;
    private int segments;
    private int sortingOrder;
    private bool destroyAsteroids;
    private bool killOtherEnemies;
    private GameObject owner;

    private Vector2 center;
    private float radius;
    private LineRenderer line;
    private Material ringMaterial;

    private readonly HashSet<int> alreadyHit = new HashSet<int>();
    private Collider2D[] overlapBuffer = new Collider2D[256];

    public void Initialize(
        GameObject waveOwner,
        float maxRadiusValue,
        float expandSpeedValue,
        float ringWidthValue,
        Color colorValue,
        int segmentCount,
        int sortOrder,
        float damageValue,
        float knockbackValue,
        bool damageAsteroids,
        bool damageEnemies)
    {
        owner = waveOwner;
        maxRadius = Mathf.Max(0.01f, maxRadiusValue);
        expandSpeed = Mathf.Max(0.01f, expandSpeedValue);
        ringWidth = Mathf.Max(0.01f, ringWidthValue);
        ringColor = colorValue;
        segments = Mathf.Max(8, segmentCount);
        sortingOrder = sortOrder;
        damage = damageValue;
        blockedKnockbackForce = knockbackValue;
        destroyAsteroids = damageAsteroids;
        killOtherEnemies = damageEnemies;

        center = transform.position;
        radius = 0f;

        BuildRing();
        UpdateRingPositions();
    }

    private void BuildRing()
    {
        line = gameObject.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.loop = true;
        line.positionCount = segments;
        line.startWidth = ringWidth;
        line.endWidth = ringWidth;
        line.numCornerVertices = 0;
        line.numCapVertices = 0;
        line.textureMode = LineTextureMode.Stretch;
        line.startColor = ringColor;
        line.endColor = ringColor;
        line.sortingOrder = sortingOrder;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");

        if (shader != null)
        {
            ringMaterial = new Material(shader);
            ringMaterial.color = ringColor;
            line.material = ringMaterial;
        }
    }

    private void Update()
    {
        radius += expandSpeed * Time.deltaTime;
        UpdateRingPositions();
        DamageObjectsInRadius();

        if (radius >= maxRadius)
        {
            Destroy(gameObject);
        }
    }

    private void UpdateRingPositions()
    {
        if (line == null) return;

        float effectiveRadius = Mathf.Min(radius, maxRadius);

        for (int i = 0; i < segments; i++)
        {
            float angle = (i / (float)segments) * Mathf.PI * 2f;
            Vector3 point = new Vector3(
                center.x + Mathf.Cos(angle) * effectiveRadius,
                center.y + Mathf.Sin(angle) * effectiveRadius,
                0f);

            line.SetPosition(i, point);
        }
    }

    private void DamageObjectsInRadius()
    {
        int count = Physics2D.OverlapCircle(center, Mathf.Min(radius, maxRadius), ContactFilter2D.noFilter, overlapBuffer);

        for (int i = 0; i < count; i++)
        {
            Collider2D col = overlapBuffer[i];
            if (col == null || col.isTrigger) continue;

            if (owner != null && (col.gameObject == owner || col.transform.IsChildOf(owner.transform))) continue;

            int id = col.attachedRigidbody != null
                ? col.attachedRigidbody.GetInstanceID()
                : col.gameObject.GetInstanceID();

            if (!alreadyHit.Add(id)) continue;

            if (col.CompareTag("Player"))
            {
                HitPlayer(col);
            }
            else if (col.CompareTag("Asteroid") && destroyAsteroids)
            {
                HitAsteroid(col);
            }
            else if (col.CompareTag("Enemy") && killOtherEnemies)
            {
                HitEnemy(col);
            }
        }
    }

    private void HitPlayer(Collider2D col)
    {
        Player1 player = col.GetComponentInParent<Player1>();
        if (player == null) return;

        PlayerShield shield = player.GetComponent<PlayerShield>();

        // El escudo bloquea la onda: se rompe y aplica el triple de knockback de un AstroStrider.
        if (shield != null && shield.IsBlocking)
        {
            shield.BreakInstantly();

            Vector2 dir = (Vector2)player.transform.position - center;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;

            player.ApplyKnockback(dir.normalized, blockedKnockbackForce);
            return;
        }

        // Sin escudo: la onda elimina al jugador.
        player.TakeDamage(damage);
    }

    private void HitAsteroid(Collider2D col)
    {
        ISplitForceDamageable split = col.GetComponentInParent<ISplitForceDamageable>();
        if (split != null)
        {
            split.TakeDamage(damage, 0.05f);
            return;
        }

        IDamageable target = col.GetComponentInParent<IDamageable>();
        if (target != null) target.TakeDamage(damage);
    }

    private void HitEnemy(Collider2D col)
    {
        AstroDemolisher demolisher = col.GetComponentInParent<AstroDemolisher>();
        if (demolisher != null && demolisher.immuneToDemolisherWaves) return;

        IDamageable target = col.GetComponentInParent<IDamageable>();
        if (target != null) target.TakeDamage(damage);
    }

    private void OnDestroy()
    {
        if (ringMaterial != null) Destroy(ringMaterial);
    }
}
