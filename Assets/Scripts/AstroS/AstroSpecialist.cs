using UnityEngine;
using System;
using System.Collections;

public class AstroSpecialist : MonoBehaviour, IDamageable
{
    public enum CombatStyle { Random, LongRangeDasher, Shooter, Flanker }
    [Header("Estilo de combate")]
    public CombatStyle combatStyle = CombatStyle.Random;
    public Transform firePoint;
    [Min(1)] public int burstCount = 4;
    public float burstInterval = 0.16f;
    private bool isBusy;
    //------------------------
    public Animator AstroSpecialistAnimator;

    //----------------
    [SerializeField] private float maxHealth = 1600f;
    private float currentHealth;
    public int scoreValue = 100;

    public bool IsAlive => currentHealth > 0;
    public event Action OnDied;

    private GameObject jugador;
    public Transform player;
    private Rigidbody2D rb;

    [Header("Chase & Orbit")]
    public float moveSpeed = 2f;
    public float initialWaitTime = 2f;
    public float visionRange = 20f;

    public float detectionRadius = 8f;
    public float orbitSpeed = 50f;
    public float orbitDistance = 3f;

    [Header("Dash Settings")]
    public float dashRange = 4f;
    public float dashSpeed = 12f;
    public float dashDuration = 0.25f;
    public float dashCooldown = 1f;
    public float dashForce = 20f;

    [Header("Esquiva de Asteroides")]
    public float avoidanceRadius = 7f;
    public float avoidanceStrength = 10f;

    [Header("Romperse asteroides con el dash")]
    public float dashAsteroidDamage = 100f;
    public float dashAsteroidSplitMultiplier = 0.5f;
    public float dashAsteroidBreakRadius = 1.5f;

    [Header("Disparo (solo activo en el Specialist del LV2)")]
    public bool canShoot = false;
    public GameObject bulletPrefab;
    public float fireRate = 1f;
    public float bulletSpeed = 35f;
    public float shootRange = 60f;
    public float shieldDamage = 150f;
    private float fireTimer = 0f;

    [Header("Tácticas de combate")]
    public float meleeRange = 5f;
    public float comboCooldown = 2f;
    public float comboHitDamage = 45f;
    public float comboHitKnockback = 35f;
    public int comboHits = 4;
    public float flankCooldown = 14f;
    public float invisibilityDuration = 1.5f;
    public float lungeDamage = 100f;
    public float lungeKnockback = 150f;
    public float retreatDistance = 16f;
    [Header("Mejora de invisibilidad para el jugador")]
    public GameObject invisibilityPickupPrefab;
    [Range(0f, 1f)] public float invisibilityDropChance = 0.35f;
    private float nextComboTime, nextFlankTime;
    private SpriteRenderer[] renderers;
    private Vector2 orbitTarget;
    private float nextSpyAlert;
    private TrailRenderer invisibilityTrail;

    private bool isWaiting = true;
    private float initialTimer = 0f;

    private bool isDashing = false;
    private bool canDash = true;
    private bool isSoundActive = false;

    private Vector2 dashDirection;
    private readonly Collider2D[] avoidBuffer = new Collider2D[32];

    public bool IsCharging = false; // ya no se usa realmente

    // ------------------------
    void Start()
    {
        AstroSpecialistAnimator = GetComponent<Animator>();

        rb = GetComponent<Rigidbody2D>();
        renderers = GetComponentsInChildren<SpriteRenderer>(true);
        CreateInvisibilityTrail();
        currentHealth = maxHealth;
        if (combatStyle == CombatStyle.Random)
            combatStyle = (CombatStyle)UnityEngine.Random.Range(1, 4);

        if (Player1.Instance != null)
        {
            player = Player1.Instance.transform;
            jugador = Player1.Instance.gameObject;
        }
        else
        {
            jugador = GameObject.FindGameObjectWithTag("Player");
            if (jugador != null) player = jugador.transform;

            if (jugador == null)
            {
                Debug.LogWarning("No se encontró el jugador con tag Player");
                enabled = false;
            }
        }
    }

    private void OnEnable()
    {
        isDashing = false;
        isBusy = false;
        canDash = true;
        IsCharging = false;
        if (rb != null) rb.linearVelocity = Vector2.zero;
        SetSpriteAlpha(1f);
        if (invisibilityTrail != null) invisibilityTrail.emitting = false;
    }

    void Update()
    {
        if (player == null || !IsAlive) return;

        if (isWaiting)
        {
            HandleInitialWait();
            return;
        }

        float dist = Vector2.Distance(transform.position, player.position);

        HandleLookAtPlayer();

        if (dist <= visionRange && !isSoundActive)
        {
            isSoundActive = true;
            PlaySpecialSound();
        }
        else if (dist > visionRange && isSoundActive)
        {
            isSoundActive = false;
        }

        fireTimer += Time.deltaTime;
        if (dist > visionRange)
        {
            StopMovement();
            return;
        }
        if (isDashing || isBusy) return;
        if (renderers != null && renderers.Length > 0 && !renderers[0].enabled && dist < visionRange && Time.time >= nextSpyAlert && CameraZoom.IsZoomedOutAtLeast(0.7f))
        { nextSpyAlert = Time.time + 3f; AstroAlerts.SpyDetected(); }

        if (dist <= meleeRange && Time.time >= nextComboTime)
        {
            StartCoroutine(ComboCoroutine());
            return;
        }
        if (combatStyle == CombatStyle.LongRangeDasher && dist > meleeRange && dist <= dashRange && canDash)
        {
            StartCoroutine(DashCoroutine()); return;
        }
        if (combatStyle == CombatStyle.Shooter)
        {
            if (canShoot && dist <= shootRange && fireTimer >= fireRate) { StartCoroutine(FireBurst()); fireTimer=0f; return; }
            ApproachPlayer(meleeRange * 0.8f); return;
        }
        if (combatStyle == CombatStyle.Flanker && Time.time >= nextFlankTime && dist < visionRange * 0.8f) { StartCoroutine(FlankCoroutine()); return; }
        OrbitAroundPlayer();
    }

    public void TakeDamage(float amount)
    {
        if (!IsAlive) return;

        currentHealth -= amount;
        if (currentHealth <= 0) Die();
    }

    public void Die()
    {
        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.AddScore(scoreValue);
        }

        if (Level1SoundManager.Instance != null && Level1SoundManager.Instance.SpecialDeath != null)
        {
            Level1SoundManager.Instance.PlayClip(Level1SoundManager.Instance.SpecialDeath, transform.position);
        }

        if (invisibilityPickupPrefab != null && UnityEngine.Random.value < invisibilityDropChance)
        {
            GameObject pickup = Instantiate(invisibilityPickupPrefab, transform.position, Quaternion.identity);
            TechnologyPickup technology = pickup.GetComponent<TechnologyPickup>();
            if (technology != null)
            {
                technology.upgradeKind = TechnologyPickup.UpgradeKind.Invisibility;
                technology.message = "Tecnología de invisibilidad";
            }
        }

        currentHealth = 0;
        OnDied?.Invoke();
        Destroy(gameObject);
    }

    // ----------------------------------------------------
    // ------------------- DASH ARREGLADO -----------------
    // ----------------------------------------------------
    private IEnumerator DashCoroutine()
    {
        if (player == null || rb == null) { canDash = true; yield break; }
        isBusy = true;
        isDashing = false;
        canDash = false;

        // ACTIVAR PREPARACION
        SetAnimatorBool("EstaPreparandose", true);
        IsCharging = true;

        // Pequeño delay opcional
        yield return new WaitForSeconds(0.25f);
        // El jugador puede morir durante la preparación y destruir su Transform.
        if (player == null || !IsAlive) { IsCharging = false; isBusy = false; canDash = true; yield break; }

        // ACTIVAR EMBISTE
        SetAnimatorBool("EstaPreparandose", false);
        SetAnimatorBool("Estaembistiendo", true);

        isDashing = true;

        dashDirection = (player.position - transform.position).normalized;

        float timer = 0f; bool hitPlayer = false;
        while (timer < dashDuration)
        {
            if (player == null || !IsAlive) break;
            rb.linearVelocity = dashDirection * dashSpeed;
            if (!hitPlayer && Vector2.Distance(transform.position, player.position) < 2f)
            { hitPlayer = true; Player1.Instance?.SetLastAttacker("Astro Specialist"); player.GetComponent<IDamageable>()?.TakeDamage(lungeDamage); Player1.Instance?.ApplyKnockback(dashDirection, lungeKnockback); }
            BreakSmallAsteroidsInPath();
            timer += Time.deltaTime;
            yield return null;
        }

        // FIN DEL DASH
        rb.linearVelocity = Vector2.zero;
        isDashing = false;

        SetAnimatorBool("Estaembistiendo", false);
        IsCharging = false;
        isBusy = false;

        yield return new WaitForSeconds(dashCooldown);
        canDash = true;
    }

    private IEnumerator ComboCoroutine()
    {
        if (player == null || rb == null) yield break;
        isBusy = true; IsCharging = true; rb.linearVelocity = Vector2.zero;
        int hits = Mathf.Max(1, comboHits);
        for (int i=0;i<hits;i++) { yield return new WaitForSeconds(0.22f); if (player == null || !IsAlive) break; if (Vector2.Distance(transform.position,player.position)<meleeRange+1f) { Player1.Instance?.SetLastAttacker("Astro Specialist"); player.GetComponent<IDamageable>()?.TakeDamage(comboHitDamage); Player1.Instance?.ApplyKnockback(((Vector2)player.position-(Vector2)transform.position).normalized,comboHitKnockback); } }
        IsCharging=false; isBusy=false; nextComboTime=Time.time+comboCooldown;
        if (player == null || !IsAlive) yield break;
        // Vary the follow-up after each four-hit combo: create space, shoot, flank, or dash.
        switch (UnityEngine.Random.Range(0,4))
        {
            case 0: RetreatFromPlayer(); if (canShoot) StartCoroutine(FireBurst()); break;
            case 1: if (canShoot) StartCoroutine(FireBurst()); else RetreatFromPlayer(); break;
            case 2: StartCoroutine(FlankCoroutine()); break;
            case 3: StartCoroutine(DashCoroutine()); break;
        }
    }

    private IEnumerator FireBurst()
    {
        if (player == null || !canShoot || bulletPrefab == null) yield break;
        isBusy=true;
        for(int i=0;i<burstCount;i++)
        {
            if(player==null || !IsAlive) break;
            ShootAtPlayer();
            if(i<burstCount-1) yield return new WaitForSeconds(burstInterval);
        }
        isBusy=false;
    }

    private void ApproachPlayer(float stopDistance)
    {
        if (player == null || rb == null) return;
        Vector2 offset=(Vector2)player.position-(Vector2)transform.position;
        if(offset.magnitude > stopDistance) rb.linearVelocity=offset.normalized*moveSpeed;
        else rb.linearVelocity=Vector2.zero;
    }

    private void RetreatFromPlayer()
    {
        if(player==null) return;
        Vector2 away=((Vector2)transform.position-(Vector2)player.position).normalized;
        transform.position=(Vector2)player.position+away*retreatDistance;
    }

    private IEnumerator FlankCoroutine()
    {
        isBusy=true;
        nextFlankTime=Time.time+flankCooldown;
        Vector2 offset=UnityEngine.Random.insideUnitCircle.normalized*orbitDistance*1.4f;
        Vector2 destination=(Vector2)player.position+offset;
        if (invisibilityTrail != null) invisibilityTrail.emitting=true;
        float fadeTime=0.3f, elapsed=0f;
        while (elapsed < fadeTime)
        {
            if (player == null || !IsAlive) { SetSpriteAlpha(1f); if(invisibilityTrail != null) invisibilityTrail.emitting=false; isBusy=false; yield break; }
            elapsed += Time.deltaTime; SetSpriteAlpha(1f - Mathf.Clamp01(elapsed/fadeTime)); yield return null;
        }
        float moveDuration=Mathf.Clamp(invisibilityDuration,0.4f,1.5f); elapsed=0f;
        while (elapsed < moveDuration)
        {
            if (player == null || !IsAlive) { SetSpriteAlpha(1f); if(invisibilityTrail != null) invisibilityTrail.emitting=false; isBusy=false; yield break; }
            elapsed += Time.deltaTime; transform.position=Vector2.Lerp(transform.position,destination,Time.deltaTime*4f); yield return null;
        }
        transform.position=destination;
        if (invisibilityTrail != null) invisibilityTrail.emitting=false;
        elapsed=0f;
        while (elapsed < fadeTime)
        {
            if (player == null || !IsAlive) break;
            elapsed += Time.deltaTime; SetSpriteAlpha(Mathf.Clamp01(elapsed/fadeTime)); yield return null;
        }
        SetSpriteAlpha(1f);
        isBusy=false;
        if (player == null || !IsAlive) yield break;
        if(Vector2.Distance(transform.position,player.position)<=dashRange) StartCoroutine(DashCoroutine());
    }

    private void SetSpriteAlpha(float alpha)
    {
        if (renderers == null) return;
        foreach (var sprite in renderers) if (sprite != null) { Color c=sprite.color; c.a=alpha; sprite.color=c; }
    }

    private void CreateInvisibilityTrail()
    {
        invisibilityTrail=GetComponent<TrailRenderer>();
        if (invisibilityTrail == null) invisibilityTrail=gameObject.AddComponent<TrailRenderer>();
        invisibilityTrail.enabled=true; invisibilityTrail.emitting=false; invisibilityTrail.time=0.65f;
        invisibilityTrail.startWidth=1.2f; invisibilityTrail.endWidth=0.05f;
        invisibilityTrail.startColor=new Color(1f,0.85f,0.05f,0.7f); invisibilityTrail.endColor=new Color(1f,0.75f,0.05f,0f);
        if (invisibilityTrail.sharedMaterial == null && Shader.Find("Sprites/Default") != null) invisibilityTrail.sharedMaterial=new Material(Shader.Find("Sprites/Default"));
        invisibilityTrail.sortingOrder=20;
    }

    // Rompe asteroides pequeños que atraviesa durante el dash
    private void BreakSmallAsteroidsInPath()
    {
        if (dashAsteroidBreakRadius <= 0f) return;

        int count = Physics2D.OverlapCircle(transform.position, dashAsteroidBreakRadius, ContactFilter2D.noFilter, avoidBuffer);
        for (int i = 0; i < count; i++)
        {
            Collider2D hit = avoidBuffer[i];
            if (hit == null) continue;

            IDashBreakable breakable = hit.GetComponent<IDashBreakable>();
            if (breakable == null || !breakable.CanBeBrokenByDash) continue;

            breakable.BreakByDash(dashAsteroidDamage, dashAsteroidSplitMultiplier);
        }
    }

    private void HandleLookAtPlayer()
    {
        if (player == null) return;

        Vector2 dir = player.position - transform.position;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

        transform.rotation = Quaternion.Euler(0, 0, angle + 180f);
    }

    private void SetAnimatorBool(string parameter, bool value)
    {
        if (AstroSpecialistAnimator != null)
        {
            AstroSpecialistAnimator.SetBool(parameter, value);
        }
    }

    private void PlaySpecialSound()
    {
        if (Level1SoundManager.Instance != null && Level1SoundManager.Instance.SpecialSound != null)
        {
            Level1SoundManager.Instance.PlayClip(Level1SoundManager.Instance.SpecialSound, transform.position);
        }
    }

    private void ShootAtPlayer()
    {
        if (player == null || bulletPrefab == null) return;

        if (Level1SoundManager.Instance != null && Level1SoundManager.Instance.AstroShoot != null)
        {
            Level1SoundManager.Instance.PlayClip(Level1SoundManager.Instance.AstroShoot, transform.position);
        }

        Vector3 origin = firePoint != null ? firePoint.position : transform.position;
        Vector3 direction = (player.position - origin).normalized;
        GameObject bala = Instantiate(bulletPrefab, origin, Quaternion.identity);
        Rigidbody2D rbBullet = bala.GetComponent<Rigidbody2D>();

        if (rbBullet != null)
        {
            rbBullet.linearVelocity = direction * bulletSpeed;
        }

        BulletEnemy bulletScript = bala.GetComponent<BulletEnemy>();
        if (bulletScript != null)
        {
            bulletScript.attackerDisplayName = "Astro Specialist";
            bulletScript.shieldDamage = shieldDamage;
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            IDamageable playerDamageable = collision.gameObject.GetComponent<IDamageable>();
            if (playerDamageable != null)
            {
                Player1.Instance?.SetLastAttacker("Astro Specialist");
                playerDamageable.TakeDamage(70f);
            }
            TakeDamage(20f);
        }
    }

    private void HandleInitialWait()
    {
        initialTimer += Time.deltaTime;
        if (initialTimer >= initialWaitTime) isWaiting = false;
    }


    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.blue;
        Gizmos.DrawWireSphere(transform.position, visionRange);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, dashRange);

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, avoidanceRadius);
    }
    private void OrbitAroundPlayer()
    {
        Vector2 dir = (transform.position - player.position).normalized;
        Vector2 desiredPos = (Vector2)player.position + dir * orbitDistance;

        transform.position = Vector2.MoveTowards(transform.position, desiredPos, Time.deltaTime * 6f);

        transform.RotateAround(player.position, Vector3.forward, orbitSpeed * Time.deltaTime);

        // Esquiva de asteroides: empuja al specialist fuera de asteroides cercanos
        Vector2 avoid = ObstacleAvoidanceOffset();
        transform.position += (Vector3)avoid * Time.deltaTime;
    }

    // Repulsión reactiva desde los asteroides cercanos
    private Vector2 ObstacleAvoidanceOffset()
    {
        Vector2 offset = Vector2.zero;
        int count = 0;

        int hitsCount = Physics2D.OverlapCircle(transform.position, avoidanceRadius, ContactFilter2D.noFilter, avoidBuffer);
        for (int i = 0; i < hitsCount; i++)
        {
            Collider2D hit = avoidBuffer[i];
            if (hit == null || !hit.CompareTag("Asteroid")) continue;

            Vector2 away = (Vector2)transform.position - (Vector2)hit.transform.position;
            if (away.sqrMagnitude < 0.001f) continue;

            // Mientras más cerca está el asteroide, más fuerte el empuje
            float influence = 1f - Mathf.Clamp01(away.magnitude / avoidanceRadius);
            offset += away.normalized * influence * avoidanceStrength;
            count++;
        }

        return count > 0 ? offset / count : Vector2.zero;
    }

    private void StopMovement()
    {
        rb.linearVelocity = Vector2.zero;
    }

}
