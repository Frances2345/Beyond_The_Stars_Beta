using System;
using System.Collections;
using UnityEngine;

public class AstroDestructor : MonoBehaviour, IDamageable
{
    private enum State { Approach, Charge, Dash, Laser, Reposition }

    [Header("Referencias del prefab")]
    public Transform[] firePoints = new Transform[4];
    public Transform[] laserPoints = new Transform[3];
    public GameObject bulletPrefab;

    [Header("Combate")]
    public float maxHealth = 1800f;
    public int scoreValue = 900;
    public float movementSpeed = 12f;
    public float preferredDistance = 42f;
    public float dashSpeed = 34f;
    public float dashDuration = 0.65f;
    public int dashComboCount = 3;
    public float dashComboPause = 0.32f;
    public float dashDamage = 100f;
    public float dashKnockback = 240f;
    public float bulletSpeed = 50f;
    public float bulletDamage = 15f;
    public float bulletShieldDamage = 40f;
    [Min(0.1f)] public float bulletSizeMultiplier = 2.3f;
    public float bulletFireInterval = 1.15f;

    [Header("Rayos laser")]
    public float laserRange = 260f;
    public float laserWidth = 0.8f;
    public float laserDuration = 3.2f;
    public float laserCooldown = 5f;
    public float laserDamagePerSecond = 110f;
    public float laserMoveSpeed = 5f;
    public float laserRepositionRadius = 55f;
    public LayerMask laserHitLayers = ~0;
    public Color laserColor = new Color(1f, 0.88f, 0.08f, 1f);

    private Transform player;
    private Rigidbody2D body;
    private float health;
    private float bulletTimer;
    private float stateTimer;
    private float laserCooldownTimer;
    private State state;
    private Vector2 dashDirection;
    private Vector2 repositionTarget;
    private int dashesRemaining;
    private bool hitPlayerThisDash;
    private bool dead;
    private LineRenderer[] laserLines = new LineRenderer[3];
    private static readonly RaycastHit2D[] laserHits = new RaycastHit2D[32];

    public event Action OnDied;
    public bool IsAlive => health > 0f && !dead;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        health = maxHealth;
        PrepareLaserLines();
    }

    private void Start()
    {
        FindPlayer();
        state = State.Approach;
        stateTimer = UnityEngine.Random.Range(0.6f, 1.4f);
    }

    private void OnEnable()
    {
        health = maxHealth;
        dead = false;
        if (body != null) body.linearVelocity = Vector2.zero;
        HideLaserLines();
    }

    private void Update()
    {
        if (!IsAlive) return;
        if (player == null) FindPlayer();
        if (player == null || body == null) return;

        float distance = Vector2.Distance(transform.position, player.position);
        FacePlayer();
        bulletTimer += Time.deltaTime;
        if (bulletTimer >= bulletFireInterval)
        {
            bulletTimer = 0f;
            FireFourBullets();
        }

        if (laserCooldownTimer > 0f) laserCooldownTimer -= Time.deltaTime;
        stateTimer -= Time.deltaTime;

        switch (state)
        {
            case State.Approach:
                if (distance > preferredDistance + 8f)
                    body.linearVelocity = ((Vector2)player.position - (Vector2)transform.position).normalized * movementSpeed;
                else if (distance < preferredDistance - 8f)
                    body.linearVelocity = ((Vector2)transform.position - (Vector2)player.position).normalized * movementSpeed;
                else
                    body.linearVelocity = Vector2.zero;

                if (distance < preferredDistance * 0.75f && stateTimer <= 0f)
                    BeginDashCombo();
                else if (laserCooldownTimer <= 0f && distance > 24f && stateTimer <= 0f)
                    BeginLaserAttack();
                else if (stateTimer <= 0f)
                    stateTimer = UnityEngine.Random.Range(0.7f, 1.6f);
                break;
            case State.Charge:
                body.linearVelocity = Vector2.zero;
                if (stateTimer <= 0f) StartDash();
                break;
            case State.Dash:
                body.linearVelocity = dashDirection * dashSpeed;
                TryDashHitPlayer();
                if (stateTimer <= 0f) FinishDash();
                break;
            case State.Laser:
                body.linearVelocity = ComputeLaserMovement();
                UpdateLasers();
                if (stateTimer <= 0f) FinishLaserAttack();
                break;
            case State.Reposition:
                Vector2 delta = repositionTarget - (Vector2)transform.position;
                if (delta.magnitude < 3f || stateTimer <= 0f)
                {
                    body.linearVelocity = Vector2.zero;
                    state = State.Approach;
                    stateTimer = UnityEngine.Random.Range(0.6f, 1.5f);
                }
                else body.linearVelocity = delta.normalized * movementSpeed * 1.3f;
                break;
        }
    }

    private void FindPlayer()
    {
        if (Player1.Instance != null) player = Player1.Instance.transform;
        else
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null) player = playerObject.transform;
        }
    }

    private void FacePlayer()
    {
        if (player == null) return;
        Vector2 dir = (Vector2)player.position - (Vector2)transform.position;
        if (dir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
    }

    private void FireFourBullets()
    {
        if (bulletPrefab == null || player == null) return;
        for (int i = 0; i < 4; i++)
        {
            Transform muzzle = firePoints != null && i < firePoints.Length ? firePoints[i] : null;
            Vector3 origin = muzzle != null ? muzzle.position : transform.position;
            Vector2 direction = ((Vector2)player.position - (Vector2)origin).normalized;
            GameObject bullet = Instantiate(bulletPrefab, origin, Quaternion.identity);
            bullet.transform.localScale *= bulletSizeMultiplier;
            Rigidbody2D bulletBody = bullet.GetComponent<Rigidbody2D>();
            if (bulletBody != null) bulletBody.linearVelocity = direction * bulletSpeed;
            BulletEnemy enemyBullet = bullet.GetComponent<BulletEnemy>();
            if (enemyBullet != null)
            {
                enemyBullet.attackerDisplayName = "Astro Destructor";
                enemyBullet.SetDamageAmount(bulletDamage);
                enemyBullet.knockbackForce = 8f;
                enemyBullet.shieldDamage = bulletShieldDamage;
            }
        }
    }

    private void BeginDashCombo()
    {
        state = State.Charge;
        stateTimer = 0.4f;
        dashesRemaining = Mathf.Max(1, dashComboCount);
        body.linearVelocity = Vector2.zero;
    }

    private void StartDash()
    {
        if (player == null) return;
        dashDirection = ((Vector2)player.position - (Vector2)transform.position).normalized;
        if (dashDirection.sqrMagnitude < 0.001f) dashDirection = Vector2.right;
        hitPlayerThisDash = false;
        state = State.Dash;
        stateTimer = dashDuration;
    }

    private void FinishDash()
    {
        body.linearVelocity = Vector2.zero;
        dashesRemaining--;
        if (dashesRemaining > 0)
        {
            state = State.Charge;
            stateTimer = dashComboPause;
        }
        else
        {
            PickRepositionTarget();
            state = State.Reposition;
            stateTimer = 2f;
        }
    }

    private void TryDashHitPlayer()
    {
        if (player == null || hitPlayerThisDash) return;
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, 16f);
        foreach (Collider2D hit in hits)
        {
            if (hit == null || !hit.CompareTag("Player")) continue;
            Player1 target = hit.GetComponent<Player1>();
            if (target == null) continue;
            hitPlayerThisDash = true;
            target.SetLastAttacker("Astro Destructor");
            target.TakeDamage(dashDamage);
            target.ApplyKnockback(dashDirection, dashKnockback);
            break;
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (state != State.Dash || hitPlayerThisDash || !collision.gameObject.CompareTag("Player")) return;
        Player1 target = collision.gameObject.GetComponent<Player1>();
        if (target == null) return;
        hitPlayerThisDash = true;
        target.SetLastAttacker("Astro Destructor");
        target.TakeDamage(dashDamage);
        target.ApplyKnockback(dashDirection, dashKnockback);
    }

    private void BeginLaserAttack()
    {
        state = State.Laser;
        stateTimer = laserDuration;
        laserCooldownTimer = laserCooldown + laserDuration;
        PrepareLaserLines();
    }

    private void PrepareLaserLines()
    {
        if (laserPoints == null) laserPoints = new Transform[3];
        if (laserLines == null || laserLines.Length != 3) laserLines = new LineRenderer[3];
        for (int i = 0; i < laserLines.Length; i++)
        {
            if (laserLines[i] != null) continue;
            GameObject lineObject = new GameObject("DestructorLaser_" + i);
            lineObject.transform.SetParent(transform, false);
            LineRenderer line = lineObject.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.startWidth = laserWidth;
            line.endWidth = laserWidth;
            line.material = new Material(Shader.Find("Sprites/Default"));
            line.startColor = laserColor;
            line.endColor = laserColor;
            line.sortingOrder = 15;
            line.enabled = false;
            laserLines[i] = line;
        }
    }

    private void UpdateLasers()
    {
        if (player == null) return;
        for (int i = 0; i < 3; i++)
        {
            Transform muzzle = laserPoints != null && i < laserPoints.Length ? laserPoints[i] : null;
            Vector2 origin = muzzle != null ? muzzle.position : transform.position;
            Vector2 target = player.position;
            Vector2 direction = (target - origin).normalized;
            Vector2 end = origin + direction * laserRange;
            int hitCount = Physics2D.RaycastNonAlloc(origin, direction, laserHits, laserRange, laserHitLayers);
            float closestDistance = laserRange;
            Collider2D closestCollider = null;
            Vector2 closestPoint = end;
            for (int h = 0; h < hitCount; h++)
            {
                Collider2D candidate = laserHits[h].collider;
                if (candidate == null || candidate.transform.IsChildOf(transform)) continue;
                if (laserHits[h].distance >= closestDistance) continue;
                closestDistance = laserHits[h].distance;
                closestCollider = candidate;
                closestPoint = laserHits[h].point;
            }
            if (closestCollider != null)
            {
                end = closestPoint;
                if (closestCollider.CompareTag("Player"))
                {
                    Player1 targetPlayer = closestCollider.GetComponent<Player1>();
                    if (targetPlayer != null)
                    {
                        targetPlayer.SetLastAttacker("Astro Destructor");
                        targetPlayer.TakeDamage(laserDamagePerSecond * Time.deltaTime);
                    }
                }
            }
            LineRenderer line = laserLines[i];
            if (line == null) continue;
            line.startWidth = laserWidth;
            line.endWidth = laserWidth;
            line.startColor = laserColor;
            line.endColor = laserColor;
            line.SetPosition(0, origin);
            line.SetPosition(1, end);
            line.enabled = true;
        }
    }

    private Vector2 ComputeLaserMovement()
    {
        if (player == null) return Vector2.zero;
        Vector2 away = ((Vector2)transform.position - (Vector2)player.position).normalized;
        Vector2 around = Vector2.Perpendicular(away) * (Mathf.Sin(Time.time * 1.4f) >= 0f ? 1f : -1f);
        return (away * 0.45f + around).normalized * laserMoveSpeed;
    }

    private void FinishLaserAttack()
    {
        HideLaserLines();
        body.linearVelocity = Vector2.zero;
        PickRepositionTarget();
        state = State.Reposition;
        stateTimer = 2.3f;
    }

    private void HideLaserLines()
    {
        if (laserLines == null) return;
        foreach (LineRenderer line in laserLines) if (line != null) line.enabled = false;
    }

    private void PickRepositionTarget()
    {
        if (player == null) return;
        float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        repositionTarget = (Vector2)player.position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * laserRepositionRadius;
    }

    public void TakeDamage(float amount)
    {
        if (!IsAlive) return;
        health -= amount;
        if (health <= 0f) Die();
    }

    public void Die()
    {
        if (dead) return;
        dead = true;
        health = 0f;
        HideLaserLines();
        OnDied?.Invoke();
        if (ScoreManager.Instance != null) ScoreManager.Instance.AddScore(scoreValue);
        Destroy(gameObject);
    }
}
