using UnityEngine;
using System;

public class AstroTrooper : MonoBehaviour, IDamageable
{
    // ----------------------------
    public Animator TrooperAnimator;





    //----------------------------

    // VIDA Y PUNTUACIÓN
    public float maxHealth = 400f;
    private float currentHealth;
    public int scoreValue = 250;

    public bool IsAlive => currentHealth > 0;
    public event Action OnDied;

    public GameObject bulletPrefab;
    public Transform[] firePoints;
    private GameObject jugador;
    private Rigidbody2D rb;

    [Header("Escudo del jugador (bala)")]
    public float shieldDamage = 5f;

    [Header("Tecnologia encontrada")]
    public GameObject technologyPickupPrefab;
    [Range(0f, 1f)] public float technologyDropChance = 0.25f;

    public float moveSpeed = 2f;
    public float bulletSpeed = 8f;
    public float fireRate = 0.6f;
    [Range(0f, 1f)] public float markedChance = 0.4f;
    private int nextFirePoint;
    public float attackRange = 5f;
    public float WaitTime = 2f;

    private bool isWaiting = true;
    private float fireTimer = 0f;
    private float initialTimer = 0f;
    private bool isSoundActive = false;

    public Transform spriteToRotate;

    // ----------------------------
    // Animación
    // ----------------------------
    public bool IsShooting = false;

    // ----------------------------
    // DASH
    // ----------------------------
    public float dashRange = 3f;
    public float dashSpeed = 14f;
    public float dashDuration = 0.45f;
    public float dashWindup = 0.35f;
    public float dashCooldown = 0.7f;

    private bool isDashing = false;
    private bool canDash = true;

    // ----------------------------
    // DAÑO Y KNOCKBACK DE EMBESTIDA
    // ----------------------------
    public float dashDamage = 60f;
    public float dashKnockbackForce = 200f;
    private bool hitPlayerThisDash = false;
    private Collider2D trooperCollider;

    // ----------------------------
    // DASH ROMPE ASTEROIDES
    // ----------------------------
    public float dashAsteroidDamage = 100f;
    public float dashAsteroidSplitMultiplier = 0.5f;

    // ----------------------------
    // ESQUIVA DE ASTEROIDES
    // ----------------------------
    public float avoidanceDistance = 8f;
    public float avoidanceRadius = 3f;
    public float avoidanceStrength = 2f;

    // ----------------------------
    // DISTANCIA Y KITING
    // ----------------------------
    public float preferredDistance = 4f;
    public float preferredMargin = 0.5f;
    public float approachSpeedPerUnit = 1.5f;
    public float maxApproachSpeed = 8f;
    public float minApproachSpeed = 2f;
    public float fleeSpeedPerUnit = 3f;
    public float minFleeSpeed = 2f;

    // ----------------------------
    // IA - MODO DE COMBATE
    // ----------------------------
    public float shootTime = 6f;
    private float shootTimer = 0f;

    public int maxCharges = 3;
    private int dashCount = 0;
    private float chargeCooldownTimer = 0f;
    public float chargeCooldown = 1.5f;

    // ----------------------------
    // RETROCESO
    // ----------------------------
    public float retreatSpeed = 16f;
    public float retreatDuration = 0.5f;
    public float retreatCooldown = 1f;
    private bool isRetreating = false;
    private Coroutine dashRoutine;
    private Vector2 lastKnownPlayerPosition;
    private Vector2 searchTarget;
    private float nextSearchTargetTime;

    // ----------------------------
    // ESTADO
    // ----------------------------
    private enum CombatMode { Shooting, Charging, Retreating }
    private CombatMode currentMode = CombatMode.Shooting;

    // ----------------------------






    void Start()
    {
        TrooperAnimator = GetComponent<Animator>();
        trooperCollider = GetComponent<Collider2D>();

        //------------------------------

        rb = GetComponent<Rigidbody2D>();

        currentHealth = maxHealth;

        jugador = GameObject.FindGameObjectWithTag("Player");
        if (jugador == null)
        {
            Debug.LogWarning("No se encontró el jugador de tag 'Player'");
            enabled = false;
        }
        if (jugador != null) lastKnownPlayerPosition = jugador.transform.position;

        if (spriteToRotate == null)
        {
            spriteToRotate = transform;
        }
    }

    private void OnEnable()
    {
        isDashing = false;
        isRetreating = false;
        canDash = true;
        dashRoutine = null;
        currentMode = CombatMode.Shooting;
        dashCount = 0;
        if (rb != null) rb.linearVelocity = Vector2.zero;
        if (trooperCollider != null && jugador != null)
        {
            Collider2D playerCollider = jugador.GetComponent<Collider2D>();
            if (playerCollider != null) Physics2D.IgnoreCollision(trooperCollider, playerCollider, false);
        }
    }

    public void TakeDamage(float amount)
    {
        if (!IsAlive) return;

        currentHealth -= amount;

        if (currentHealth <= 0f)
        {
            Die();
        }
    }

    void Update()
    {
        if (jugador == null || !IsAlive)
            return;

        if (Player1.Instance != null && Player1.Instance.IsInvisible)
        {
            if (isDashing || isRetreating)
            {
                StopAllCoroutines(); dashRoutine = null; isDashing = false; isRetreating = false; canDash = true;
                rb.linearVelocity = Vector2.zero;
                if (trooperCollider != null) { Collider2D pc = jugador.GetComponent<Collider2D>(); if (pc != null) Physics2D.IgnoreCollision(trooperCollider, pc, false); }
            }
            PatrolWhilePlayerInvisible();
            return;
        }
        lastKnownPlayerPosition = jugador.transform.position;

        HandleLookAtPlayer();

        fireTimer += Time.deltaTime;

        if (isWaiting)
        {
            InitialWait();
            return;
        }

        float distanceToPlayer = Vector2.Distance(transform.position, jugador.transform.position);

        // Rango Sonido
        if (distanceToPlayer < attackRange && !isSoundActive)
        {
            isSoundActive = true;
            PlayAstroSound();
        }
        else if (distanceToPlayer >= attackRange && isSoundActive)
        {
            isSoundActive = false;
        }

        // ----------------------------
        // MÁQUINA DE ESTADOS
        // ----------------------------
        switch (currentMode)
        {
            case CombatMode.Shooting:
                HandleShootingMode(distanceToPlayer);
                break;

            case CombatMode.Charging:
                HandleChargingMode(distanceToPlayer);
                break;

            case CombatMode.Retreating:
                if (!isRetreating)
                    StartCoroutine(DoRetreat());
                return;
        }
    }

    // ----------------------------
    // MODO 1: DISPARAR A DISTANCIA
    // ----------------------------
    private void HandleShootingMode(float distanceToPlayer)
    {
        shootTimer += Time.deltaTime;
        chargeCooldownTimer += Time.deltaTime;

        // Mantener distancia preferida
        MoveToPreferredDistance(distanceToPlayer);

        // Disparar
        if (fireTimer >= fireRate && distanceToPlayer <= attackRange)
        {
            PerformShoot();
            fireTimer = 0f;
        }

        // Después de disparar un rato, decide embestir si el jugador está en rango
        if (shootTimer >= shootTime && distanceToPlayer <= dashRange && chargeCooldownTimer >= chargeCooldown)
        {
            shootTimer = 0f;
            chargeCooldownTimer = 0f;
            dashCount = 0;
            currentMode = CombatMode.Charging;
        }
    }

    // ----------------------------
    // MODO 2: EMBESTIR (CHARGING)
    // ----------------------------
    private void HandleChargingMode(float distanceToPlayer)
    {
        // Si ya agotó las embestidas, retroceder
        if (dashCount >= maxCharges)
        {
            currentMode = CombatMode.Retreating;
            return;
        }

        // Durante el dash no hace nada más
        if (isDashing)
            return;

        // El jugador se alejó fuera del rango de dash -> volver a disparar
        if (distanceToPlayer > dashRange)
        {
            AbortCharge();
            return;
        }

        // Dentro del rango -> embestir si puede, si no esperar el cooldown
        if (canDash)
        {
            rb.linearVelocity = Vector2.zero;
            dashRoutine = StartCoroutine(DoDash());
        }
        else
        {
            rb.linearVelocity = Vector2.zero;
        }
    }

    private void PatrolWhilePlayerInvisible()
    {
        if (rb == null) return;
        if (Time.time >= nextSearchTargetTime || Vector2.Distance(transform.position, searchTarget) < 2f)
        {
            Vector2 offset = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(12f, 38f);
            searchTarget = lastKnownPlayerPosition + offset;
            nextSearchTargetTime = Time.time + UnityEngine.Random.Range(1.5f, 3f);
        }
        Vector2 direction = searchTarget - (Vector2)transform.position;
        rb.linearVelocity = direction.sqrMagnitude > 1f ? direction.normalized * Mathf.Max(moveSpeed, 5f) : Vector2.zero;
    }

    // ----------------------------
    // ABANDONAR LA EMBESTIDA
    // ----------------------------
    private void AbortCharge()
    {
        // Restaurar colisiones si estábamos en mitad del dash
        if (trooperCollider != null && jugador != null)
        {
            Collider2D playerCol = jugador.GetComponent<Collider2D>();
            if (playerCol != null)
            {
                Physics2D.IgnoreCollision(trooperCollider, playerCol, false);
            }
        }

        dashCount = 0;
        shootTimer = 0f;
        chargeCooldownTimer = 0f;
        isDashing = false;
        canDash = true;
        rb.linearVelocity = Vector2.zero;
        currentMode = CombatMode.Shooting;
    }

    // ----------------------------
    // MANTENER DISTANCIA PREFERIDA
    // ----------------------------
    private void MoveToPreferredDistance(float distanceToPlayer)
    {
        Vector3 dirAway = (transform.position - jugador.transform.position).normalized;
        Vector3 dirToPlayer = (jugador.transform.position - transform.position).normalized;

        float diff = distanceToPlayer - preferredDistance;

        if (diff > preferredMargin)
        {
            // Muy lejos -> acercarse, MÁS RÁPIDO cuanto más lejos esté el jugador
            float speed = GetApproachSpeed(distanceToPlayer);
            rb.linearVelocity = SteerAroundAsteroids(dirToPlayer) * speed;
        }
        else if (diff < -preferredMargin)
        {
            // Muy cerca -> huir, MÁS RÁPIDO cuanto más cerca esté el jugador
            float speed = Mathf.Clamp(-diff * fleeSpeedPerUnit, minFleeSpeed, retreatSpeed);
            rb.linearVelocity = SteerAroundAsteroids(dirAway) * speed;
        }
        else
        {
            // En distancia ideal -> quedarse quieto y disparar
            rb.linearVelocity = Vector2.zero;
        }
    }

    // Velocidad de aproximación proporcional a la distancia del jugador
    private float GetApproachSpeed(float distanceToPlayer)
    {
        float diff = distanceToPlayer - preferredDistance;
        return Mathf.Clamp(diff * approachSpeedPerUnit, minApproachSpeed, maxApproachSpeed);
    }

    // Esquiva asteroides: desvía la dirección de movimiento para rodearlos
    private Vector2 SteerAroundAsteroids(Vector2 moveDir)
    {
        Vector2 dir = moveDir.normalized;
        if (dir.sqrMagnitude < 0.001f) return moveDir;

        Vector2 steer = Vector2.zero;
        float step = Mathf.Max(avoidanceRadius * 0.5f, 0.5f);

        for (float d = step; d <= avoidanceDistance; d += step)
        {
            Vector2 point = (Vector2)transform.position + dir * d;
            Collider2D[] hits = Physics2D.OverlapCircleAll(point, avoidanceRadius);

            foreach (Collider2D hit in hits)
            {
                if (hit == null || hit.transform == transform) continue;
                if (hit.GetComponent<IDashBreakable>() == null) continue;

                Vector2 toAst = (Vector2)hit.transform.position - (Vector2)transform.position;
                if (toAst.sqrMagnitude < 0.001f) continue;

                Vector2 tangent = new Vector2(-toAst.y, toAst.x).normalized;
                float side = Vector2.Dot(tangent, dir) >= 0f ? 1f : -1f;
                steer += tangent * side;
            }
        }

        if (steer.sqrMagnitude < 0.001f) return dir;

        return (dir + steer.normalized * avoidanceStrength).normalized;
    }

    // ANMACION DEL DASH
    // ----------------------------
    public void FixedUpdate()
    {
        if (TrooperAnimator != null)
        {
            TrooperAnimator.SetBool("IsCharging", isDashing);
            TrooperAnimator.SetBool("IsShooting", IsShooting);
        }

        if (isDashing && rb.linearVelocity.sqrMagnitude > 0.01f)
        {
            Vector2 dir = rb.linearVelocity.normalized;
            float checkRadius = 1.5f;
            Collider2D[] hits = Physics2D.OverlapCircleAll((Vector2)transform.position + dir * 1f, checkRadius);
            foreach (Collider2D hit in hits)
            {
                if (hit == null) continue;

                // Golpear al jugador (solo una vez por dash)
                if (!hitPlayerThisDash && hit.CompareTag("Player"))
                {
                    Player1 playerHit = hit.GetComponent<Player1>();
                    if (playerHit != null)
                    {
                        hitPlayerThisDash = true;
                        TryApplyMarked(playerHit);
                        playerHit.SetLastAttacker("Astro Trooper");
                        playerHit.TakeDamage(dashDamage);
                        playerHit.ApplyKnockback(dir, dashKnockbackForce);
                    }
                }

                // El dash rompe asteroides pequeños a su paso
                IDashBreakable breakable = hit.GetComponent<IDashBreakable>();
                if (breakable != null && breakable.CanBeBrokenByDash)
                {
                    breakable.BreakByDash(dashAsteroidDamage, dashAsteroidSplitMultiplier);
                }
            }
        }
    }

    //  --------------------------   el de las recargas: 


    // Rotación del sprite hacia el jugador
    private void HandleLookAtPlayer()
    {
        if (spriteToRotate == null || jugador == null) return;

        Vector2 dir = jugador.transform.position - spriteToRotate.position;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

        spriteToRotate.rotation = Quaternion.Euler(0, 0, angle + 90f);
    }

    private void PlayAstroSound()
    {
        if (Level1SoundManager.Instance != null && Level1SoundManager.Instance.AstroSound != null)
        {
            Level1SoundManager.Instance.PlayClip(Level1SoundManager.Instance.AstroSound, transform.position);
        }
    }

    private void InitialWait()
    {
        initialTimer += Time.deltaTime;

        if (fireTimer >= fireRate)
        {
            PerformShoot();
            fireTimer = 0f;
        }

        if (initialTimer >= WaitTime)
        {
            isWaiting = false;
        }
    }

    // SHOOT
    private void PerformShoot()
    {
        IsShooting = true;

        if (Level1SoundManager.Instance != null && Level1SoundManager.Instance.AstroShoot != null)
        {
            Level1SoundManager.Instance.PlayClip(Level1SoundManager.Instance.AstroShoot, transform.position);
        }

        if (bulletPrefab == null)
        {
            IsShooting = false;
            return;
        }

        if (firePoints != null && firePoints.Length > 0)
        {
            // Alterna los cañones para que los proyectiles no se crucen al salir.
            for (int i = 0; i < firePoints.Length; i++)
            {
                int index = (nextFirePoint + i) % firePoints.Length;
                if (firePoints[index] != null) { FireBullet(firePoints[index].position); nextFirePoint = (index + 1) % firePoints.Length; break; }
            }
        }
        else
        {
            FireBullet(transform.position);
        }

        IsShooting = false;
    }

    private void FireBullet(Vector3 origin)
    {
        Vector2 direction = ((Vector2)jugador.transform.position - (Vector2)origin).normalized;
        if (direction.sqrMagnitude < 0.001f)
        {
            direction = Vector2.up;
        }

        GameObject bala = Instantiate(bulletPrefab, origin, Quaternion.identity);
        bala.transform.localScale *= 1.3f;
        Rigidbody2D rbBullet = bala.GetComponent<Rigidbody2D>();

        if (rbBullet != null)
        {
            rbBullet.linearVelocity = direction * bulletSpeed;
        }

        BulletEnemy bulletScript = bala.GetComponent<BulletEnemy>();
        if (bulletScript != null)
        {
            bulletScript.attackerDisplayName = "Astro Trooper";
            bulletScript.shieldDamage = shieldDamage;
        }
    }

    // ----------------------------
    // DASH (COROUTINE)
    // ----------------------------
    private System.Collections.IEnumerator DoDash()
    {
        isDashing = true;
        canDash = false;
        hitPlayerThisDash = false;

        // FASE 1: viento / preparación (animación de embestida, sin moverse)
        rb.linearVelocity = Vector2.zero;

        yield return new WaitForSeconds(dashWindup);

        // Si el jugador se alejó durante el viento -> abandonar la embestida
        if (Vector2.Distance(transform.position, jugador.transform.position) > dashRange)
        {
            rb.linearVelocity = Vector2.zero;
            AbortCharge();
            yield break;
        }

        // FASE 2: dash hacia un punto MÁS ALLÁ del jugador (lo atraviesa)
        Vector2 trooperPos = transform.position;
        Vector2 playerPos = jugador.transform.position;

        Vector2 toPlayer = playerPos - trooperPos;
        Vector2 dashDir = toPlayer.normalized;

        // Caso degenerado: si el jugador está justo encima, usar dirección por defecto
        if (dashDir.sqrMagnitude < 0.001f)
        {
            dashDir = Vector2.up;
        }

        // Desactivar colisiones con el jugador durante el dash para asegurar que atraviesa (evita bloqueo)
        if (trooperCollider != null && jugador != null)
        {
            Collider2D playerCol = jugador.GetComponent<Collider2D>();
            if (playerCol != null)
            {
                Physics2D.IgnoreCollision(trooperCollider, playerCol, true);
            }
        }

        // La dirección queda fija: atraviesa al jugador y pasa de largo
        rb.linearVelocity = dashDir * dashSpeed;

        yield return new WaitForSeconds(dashDuration);

        rb.linearVelocity = Vector2.zero;

        isDashing = false;
        dashRoutine = null;

        // Restaurar colisiones con el jugador
        if (trooperCollider != null && jugador != null)
        {
            Collider2D playerCol = jugador.GetComponent<Collider2D>();
            if (playerCol != null)
            {
                Physics2D.IgnoreCollision(trooperCollider, playerCol, false);
            }
        }

        dashCount++;

        if (dashCount >= maxCharges)
        {
            currentMode = CombatMode.Retreating;
            yield break;
        }

        yield return new WaitForSeconds(dashCooldown);

        canDash = true;
    }

    // ----------------------------
    // COLISIÓN DEL DASH (daño + empujón)
    // ----------------------------
    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (!isDashing || hitPlayerThisDash) return;

        if (!collision.gameObject.CompareTag("Player")) return;

        Player1 player = collision.gameObject.GetComponent<Player1>();
        if (player == null) return;

        TryApplyMarked(player);

        hitPlayerThisDash = true;

        player.SetLastAttacker("Astro Trooper");
        player.TakeDamage(dashDamage);

        Vector2 dashDirection = rb.linearVelocity.normalized;
        if (dashDirection.sqrMagnitude < 0.001f)
        {
            dashDirection = ((Vector2)player.transform.position - (Vector2)transform.position).normalized;
        }

        player.ApplyKnockback(dashDirection, dashKnockbackForce);

        // Restaurar colisión inmediatamente tras golpear
        if (trooperCollider != null)
        {
            Collider2D playerCol = collision.collider;
            if (playerCol != null)
            {
                Physics2D.IgnoreCollision(trooperCollider, playerCol, false);
            }
        }
    }

    private void TryApplyMarked(Player1 player)
    {
        if (player == null) return;
        float threatScore = ScoreManager.Instance != null ? ScoreManager.Instance.CurrentScore : 0f;
        float threatBonus = Mathf.Clamp01(threatScore / 1000f) * 0.5f;
        if (UnityEngine.Random.value < Mathf.Clamp01(markedChance + threatBonus))
            AstroAlerts.PositionCompromised();
    }

    // ----------------------------
    // RETREAT (COROUTINE)
    // ----------------------------
    private System.Collections.IEnumerator DoRetreat()
    {
        isRetreating = true;
        canDash = false;

        Vector2 retreatDir = (transform.position - jugador.transform.position).normalized;

        rb.linearVelocity = retreatDir * retreatSpeed;

        yield return new WaitForSeconds(retreatDuration);

        rb.linearVelocity = Vector2.zero;

        yield return new WaitForSeconds(retreatCooldown);

        // Reset para volver al modo de disparo
        dashCount = 0;
        shootTimer = 0f;
        canDash = true;
        isRetreating = false;
        currentMode = CombatMode.Shooting;
    }


    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, attackRange);

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, preferredDistance);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, dashRange);
    }

    public void Die()
    {
        currentHealth = 0;
        OnDied?.Invoke();

        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.AddScore(scoreValue);
        }

        if (Level1SoundManager.Instance != null && Level1SoundManager.Instance.AstroDeath != null)
        {
            Level1SoundManager.Instance.PlayClip(Level1SoundManager.Instance.AstroDeath, transform.position);
        }

        if (technologyPickupPrefab != null && UnityEngine.Random.value <= technologyDropChance)
        {
            Instantiate(technologyPickupPrefab, transform.position, Quaternion.identity);
        }

        Debug.Log(gameObject.name + " ha sido eliminado.");
        Destroy(gameObject);
    }



  
}

/*
 * 
 * ⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⢀⣀⣀⣀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀
⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⢀⡤⠤⠤⠤⠴⠶⠶⠒⠚⠋⠉⠉⠉⠉⣷⢀⣀⡤⠤⠶⠶⠒⠛⢶⡄⠀⠀⠀
⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⣼⠁⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⣠⡀⠀⣿⠉⠀⠀⠀⠀⠀⠀⠀⠀⢿⡀⠀⠀
⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠰⣇⣾⠀⠀⠀⠀⣴⡄⢠⣿⣄⡀⣰⠏⠙⠛⠁⠀⠀⠀⠀⠀⠀⠀⠀⠀⠘⣧⠀⠀
⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⣀⠤⠶⠚⠉⠉⠙⢦⣄⣀⣀⡟⠙⠋⠁⠈⠉⠁⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⢻⡀⠀
⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⢸⠇⠀⠀⠀⠀⠀⠀⠀⠈⠉⠁⠀⠀⠀⠀⠀   ⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠘⣇⠀
⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⢸⡇⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀      ⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⣿⠀
⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠘⣇⠀⠀⠀⠀⠀⠀⠀⠀           ⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⢻⡀
⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⣿⠀⠀⠀⠀⠀⠀⠀⠀⠀              ⠀⠀⠀⠀⠀⠀⠀⠀⠀⢸⡇
⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⢻⡀⠀⠀⠀⠀⠀⠀⠀⠀APRUEBENOS PROFE :D⠀⠀⠀⠀⠸⡇
⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⣿⡇⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀    XF  :"v ⠀⠀⠀⠀⠀⠀⠀⠀⣧
⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⢰⠇⣿⠀⠀⠀⠀⠀⠀             ⠀⠀⠀ ⠀⠀⠀ ⠀⠀⠀⠀⠀⡿
⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⡿⠀⢿⡀⠀⠀                         ⠀⠀⠀⠀⡇
⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⢸⠇⠀⢸⡇⠀⠀⠀              ⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⢸⡇
⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⡟⠀⠀⠘⡇⠀⠀⠀⠀  ⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀   ⠀⠀⠀⠀⠀⢸⠇
⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⢸⠇⠀⠀⠀⣿⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⣼⠀
⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⡾⠀⠀⠀⠀⢸⡄⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⢀⡠⠞⠁⠀
⠀⠀⠀⠀⠀⠀⠀⠀⠀⣰⠾⣦⠀⢸⡇⠀⠀⠀⠀⢸⡇⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⢀⣀⣠⡤⠔⠚⠉⠀⠀⠀⠀
⠀⠀⣴⢦⣄⠀⠀⢀⣰⠏⠀⠘⣧⣿⠀⠀⠀⠀⢠⢾⡇⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⢀⣀⣀⡤⠴⠶⠒⠋⠉⠉⠀⠀⠀⠀⠀⠀⠀⠀⠀
⠀⠀⡏⠀⠈⠛⠋⠉⢀⣴⣿⣟⢿⡏⠀⠀⢀⡴⠋⠀⣧⠀⠀⢀⣀⣠⣤⣤⠤⠴⠒⠚⠛⠉⠉⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀
⠀⠀⣧⢀⣴⣶⣶⡄⢾⣿⣿⡿⣸⠃⠀⢠⠞⠁⠀⠀⠈⠉⠉⠉⠁⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀
⠀⠀⢿⣿⣿⣿⣿⣿⠘⢿⣭⡵⠋⠀⣰⠋⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀
⠀⠀⠈⠳⣬⣿⣭⠯⠖⠚⠁⠀⢀⡞⠁⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀
⠀⠀⠀⠀⢠⠇⠀⠀⠀⠀⠀⠀⣿⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀
⠀⠀⠀⣰⠏⠀⣀⠀⠀⠀⠀⠀⢸⡄⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀
⠀⠀⡼⢃⡴⠚⡿⠀⠀⠀⣤⠀⠈⣷⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀
⢀⣾⠗⠋⠀⢠⡏⠀⠀⣸⠋⢷⡀⢹⡆⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀
⠋⠁⣄⠀⢠⡿⡇⠀⢰⡏⠀⠀⠻⣮⣧⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀
⠀⠀⠙⠛⠋⠀⡇⢠⡟⠀⠀⠀⠀⠈⠛⠁⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀
⠀⠀⠀⠀⠀⠀⣧⡟⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀
⠀⠀⠀⠀⠀⠀⡿⠁⠀
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 * 
 */
