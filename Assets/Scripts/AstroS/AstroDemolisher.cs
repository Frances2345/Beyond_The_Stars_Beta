using UnityEngine;
using System;

// Enemigo de amenaza media: mantiene distancia hasta ver al jugador.
// Al verlo reproduce "demolisherFoundYou" y despues carga "demolisherAttack"
// durante 14 segundos antes de disparar su onda expansiva.
public class AstroDemolisher : MonoBehaviour, IDamageable, IDefendable
{
    [Header("Estadisticas")]
    public float maxHealth = 500f;
    public float maxShield = 1000f;
    public int scoreValue = 1500;

    [Header("Escudo")]
    public bool regenerateShield = false;
    public float regenCooldownTime = 8f;

    private float currentHealth;
    private float currentShield;
    private float regenTimer;

    public bool IsAlive => currentHealth > 0f;
    public float MaxShield => maxShield;
    public float CurrentShield => currentShield;
    public bool IsShieldActive => currentShield > 0f;

    public event Action OnDied;
    public event Action OnShieldDepleted;

    [Header("Movimiento (mantiene distancia)")]
    public float moveSpeed = 6f;
    public float minDistance = 20f;
    public float maxDistance = 38f;
    [Range(0f, 1f)] public float strafeFactor = 0.55f;
    public float avoidanceDistance = 12f;
    public float avoidanceRadius = 5f;
    public float initialWaitTime = 2f;

    [Header("Deteccion")]
    [Tooltip("Distancia a la que el Demolisher ve al jugador y comienza la secuencia de ataque.")]
    public float detectionRange = 30f;

    [Header("Ataque: onda expansiva")]
    public float chargeDuration = 14f;
    public float postShotPause = 2f;
    public float waveMaxRadius = 230f;
    public float waveExpandSpeed = 80f;
    public float waveWidth = 2f;
    public Color waveColor = new Color(1f, 0.15f, 0.15f, 1f);
    public int waveSegments = 128;
    public int waveSortingOrder = 20;
    public float waveDamage = 999999f;
    [Tooltip("Knockback al bloquear la onda. 720 = triple del knockback de un AstroStrider (240).")]
    public float blockedKnockbackForce = 720f;
    public bool destroyAsteroids = true;
    public bool killOtherEnemies = true;
    [Tooltip("Evita que las ondas del Demolisher lo maten a el mismo o a otro Demolisher.")]
    public bool immuneToDemolisherWaves = true;

    [Header("Animacion")]
    public SpriteRenderer spriteRenderer;
    public Transform spriteToRotate;
    [Header("Punto de salida de la onda")]
    public Transform firePoint;
    public Sprite[] foundYouFrames;
    public Sprite[] attackFrames;
    public float foundYouFrameRate = 12f;
    public float lookAngleOffset = 90f;
    public bool IsCharging;
    public bool IsShooting;

    [Header("Sonido")]
    public AudioClip attackSound;
    public AudioSource attackAudioSource;
    [Range(0f, 1f)] public float attackSoundVolume = 1f;

    [Header("Efecto rojo al disparar")]
    public Color redFlashColor = new Color(1f, 0f, 0f, 1f);
    public float redFlashDuration = 4f;
    [Range(0f, 1f)] public float redFlashAlpha = 0.55f;

    private enum State
    {
        Arriving,
        FoundYou,
        Charging,
        Cooldown
    }

    private Transform player;
    private Rigidbody2D rb;

    private bool isWaiting = true;
    private float initialTimer;
    private float chargeTimer;
    private float foundYouTimer;
    private float cooldownTimer;

    private State state = State.Arriving;

    private float strafeSign = 1f;
    private float strafeSwitchTimer;
    private bool isDead;
    private readonly Collider2D[] steerBuffer = new Collider2D[32];

    private void Start()
    {
        rb = GetComponent<Rigidbody2D>();

        currentHealth = maxHealth;
        currentShield = maxShield;

        if (spriteRenderer == null)
        {
            SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i].enabled)
                {
                    spriteRenderer = renderers[i];
                    break;
                }
            }
        }

        if (Player1.Instance != null)
        {
            player = Player1.Instance.transform;
        }
        else
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null) player = playerObject.transform;
        }

        if (player == null)
        {
            Debug.LogWarning("AstroDemolisher: no se encontro el jugador con tag 'Player'.");
            enabled = false;
            return;
        }

        ShowFoundYouFrame(0);
        chargeTimer = 0f;
    }

    public void TakeDamage(float amount, bool isCritical)
    {
        TakeDamage(isCritical ? amount * 2f : amount);
    }

    public void TakeDamage(float amount)
    {
        if (!IsAlive || isDead) return;

        regenTimer = 0f;
        float remainingDamage = amount;

        if (IsShieldActive)
        {
            if (currentShield >= remainingDamage)
            {
                currentShield -= remainingDamage;
                remainingDamage = 0f;
            }
            else
            {
                remainingDamage -= currentShield;
                currentShield = 0f;
                OnShieldDepleted?.Invoke();
            }
        }

        if (remainingDamage > 0f)
        {
            currentHealth -= remainingDamage;
        }

        if (currentHealth <= 0f)
        {
            Die();
        }
    }

    private void Update()
    {
        if (player == null || !IsAlive) return;

        UpdateShield();

        if (isWaiting)
        {
            rb.linearVelocity = Vector2.zero;
            initialTimer += Time.deltaTime;

            if (initialTimer >= initialWaitTime) isWaiting = false;
            return;
        }

        float distanceToExplosionRange = Vector2.Distance(
            firePoint != null ? firePoint.position : transform.position,
            player.position);
        if (distanceToExplosionRange > waveMaxRadius)
        {
            state = State.Arriving;
            IsCharging = false;
            IsShooting = false;
            FacePlayer();
            MaintainDistance();
            return;
        }

        switch (state)
        {
            case State.Arriving:
                UpdateArriving();
                break;
            case State.FoundYou:
                UpdateFoundYou();
                break;
            case State.Charging:
                UpdateCharging();
                break;
            case State.Cooldown:
                UpdateCooldown();
                break;
        }
    }

    private void UpdateArriving()
    {
        FacePlayer();
        ShowFoundYouFrame(0);

        Vector2 toPlayer = (Vector2)player.position - (Vector2)transform.position;
        if (toPlayer.sqrMagnitude <= detectionRange * detectionRange)
        {
            EnterFoundYou();
            return;
        }

        MaintainDistance();
    }

    private void EnterFoundYou()
    {
        state = State.FoundYou;
        foundYouTimer = 0f;
        rb.linearVelocity = Vector2.zero;
        IsCharging = false;
        IsShooting = false;
        ShowFoundYouFrame(0);
    }

    private void UpdateFoundYou()
    {
        rb.linearVelocity = Vector2.zero;
        FacePlayer();

        if (foundYouFrames == null || foundYouFrames.Length == 0)
        {
            EnterCharging();
            return;
        }

        foundYouTimer += Time.deltaTime;
        int frame = Mathf.FloorToInt(foundYouTimer * foundYouFrameRate);

        if (frame >= foundYouFrames.Length)
        {
            EnterCharging();
            return;
        }

        ShowFoundYouFrame(frame);
    }

    private void EnterCharging()
    {
        state = State.Charging;
        chargeTimer = 0f;
        IsCharging = true;
        IsShooting = false;
        ShowAttackFrame(0f);
    }

    private void UpdateCharging()
    {
        rb.linearVelocity = Vector2.zero;
        FacePlayer();

        IsCharging = true;
        IsShooting = false;
        chargeTimer += Time.deltaTime;

        float progress = Mathf.Clamp01(chargeTimer / Mathf.Max(0.01f, chargeDuration));
        ShowAttackFrame(progress);

        if (chargeTimer < chargeDuration) return;

        chargeTimer = 0f;
        state = State.Cooldown;
        cooldownTimer = postShotPause;
        IsCharging = false;

        PlayAttackSound();
        TriggerRedFlash();
        FireWave();
    }

    private void UpdateCooldown()
    {
        rb.linearVelocity = Vector2.zero;
        FacePlayer();

        IsCharging = false;
        IsShooting = false;
        cooldownTimer -= Time.deltaTime;

        if (cooldownTimer <= 0f)
        {
            EnterCharging();
        }
    }

    private void FacePlayer()
    {
        if (player == null) return;

        Vector2 dir = (Vector2)player.position - (Vector2)transform.position;
        if (dir.sqrMagnitude < 0.0001f) return;

        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Transform visual = spriteToRotate != null ? spriteToRotate : transform;
        visual.rotation = Quaternion.Euler(0f, 0f, angle + lookAngleOffset);
    }

    private void ShowFoundYouFrame(int index)
    {
        if (spriteRenderer == null || foundYouFrames == null || foundYouFrames.Length == 0) return;

        int clamped = Mathf.Clamp(index, 0, foundYouFrames.Length - 1);
        spriteRenderer.sprite = foundYouFrames[clamped];
    }

    private void ShowAttackFrame(float progress)
    {
        if (spriteRenderer == null || attackFrames == null || attackFrames.Length == 0) return;

        int lastIndex = attackFrames.Length - 1;
        int index = Mathf.Clamp(Mathf.FloorToInt(progress * lastIndex), 0, lastIndex);
        spriteRenderer.sprite = attackFrames[index];
    }

    private void PlayAttackSound()
    {
        if (attackSound == null) return;

        if (attackAudioSource != null)
        {
            attackAudioSource.PlayOneShot(attackSound, attackSoundVolume);
            attackAudioSource.PlayOneShot(attackSound, attackSoundVolume);
            return;
        }

        AudioSource.PlayClipAtPoint(attackSound, transform.position, attackSoundVolume);
        AudioSource.PlayClipAtPoint(attackSound, transform.position, attackSoundVolume);
    }

    private void TriggerRedFlash()
    {
        AstroDemolisherRedFlash.Play(redFlashColor, redFlashDuration, redFlashAlpha);
    }

    private void UpdateShield()
    {
        if (IsShieldActive || !regenerateShield) return;

        regenTimer += Time.deltaTime;
        if (regenTimer >= regenCooldownTime)
        {
            currentShield = maxShield;
            regenTimer = 0f;
        }
    }

    private void MaintainDistance()
    {
        Vector2 toPlayer = (Vector2)player.position - (Vector2)transform.position;
        float distance = toPlayer.magnitude;
        Vector2 dir = distance > 0.001f ? toPlayer / distance : Vector2.right;

        Vector2 moveDir;
        float speed = moveSpeed;

        if (distance > maxDistance)
        {
            // Demasiado lejos: acercarse.
            moveDir = dir;
        }
        else if (distance < minDistance)
        {
            // Demasiado cerca: alejarse, nunca se acerca al jugador.
            moveDir = -dir;
        }
        else
        {
            // En rango: orbitar lateralmente.
            strafeSwitchTimer += Time.deltaTime;
            if (strafeSwitchTimer >= 3f)
            {
                strafeSwitchTimer = 0f;
                strafeSign = -strafeSign;
            }

            moveDir = new Vector2(-dir.y, dir.x) * strafeSign;
            speed = moveSpeed * strafeFactor;
        }

        if (moveDir.sqrMagnitude < 0.001f) moveDir = Vector2.right;

        rb.linearVelocity = SteerVelocity(moveDir.normalized) * speed;
    }

    // Evita asteroides desviando la direccion (sin allocations por frame).
    private Vector2 SteerVelocity(Vector2 moveDir)
    {
        if (moveDir.sqrMagnitude < 0.001f) return moveDir;

        float step = Mathf.Max(avoidanceRadius, 0.5f);

        for (float d = step; d <= avoidanceDistance; d += step)
        {
            Vector2 point = (Vector2)transform.position + moveDir * d;
            int count = Physics2D.OverlapCircle(point, avoidanceRadius, ContactFilter2D.noFilter, steerBuffer);

            for (int i = 0; i < count; i++)
            {
                Collider2D hit = steerBuffer[i];
                if (hit == null || !hit.CompareTag("Asteroid")) continue;

                Vector2 toAsteroid = (Vector2)hit.transform.position - (Vector2)transform.position;
                if (toAsteroid.sqrMagnitude < 0.001f) continue;

                Vector2 tangent = new Vector2(-toAsteroid.y, toAsteroid.x).normalized;
                float side = Vector2.Dot(tangent, moveDir) >= 0f ? 1f : -1f;

                moveDir = (moveDir * 0.4f + tangent * side * 1.2f).normalized;
                break;
            }
        }

        return moveDir;
    }

    private void FireWave()
    {
        IsShooting = true;

        GameObject waveObject = new GameObject("AstroDemolisherShockwave");
        waveObject.transform.position = firePoint != null ? firePoint.position : transform.position;

        AstroDemolisherWave wave = waveObject.AddComponent<AstroDemolisherWave>();
        wave.Initialize(
            gameObject,
            waveMaxRadius,
            waveExpandSpeed,
            waveWidth,
            waveColor,
            waveSegments,
            waveSortingOrder,
            waveDamage,
            blockedKnockbackForce,
            destroyAsteroids,
            killOtherEnemies);

        IsShooting = false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, minDistance);
        Gizmos.DrawWireSphere(transform.position, maxDistance);

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);

        Gizmos.color = new Color(1f, 0.15f, 0.15f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, waveMaxRadius);
    }

    public void Die()
    {
        if (isDead) return;

        isDead = true;
        currentHealth = 0f;
        OnDied?.Invoke();

        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.AddScore(scoreValue);
        }

        if (Level1SoundManager.Instance != null && Level1SoundManager.Instance.StriderDeath != null)
        {
            Level1SoundManager.Instance.PlayClip(Level1SoundManager.Instance.StriderDeath, transform.position);
        }

        Destroy(gameObject);
    }
}
