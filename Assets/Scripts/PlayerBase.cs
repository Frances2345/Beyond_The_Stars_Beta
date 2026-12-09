using UnityEngine;
using System;
using System.Collections;
using UnityEngine.InputSystem;

public class Player1 : MonoBehaviour, IDamageable
{


    public Animator PlayerAnimator;
    //-----------------------------------------
    public static Player1 Instance { get; private set; }

    public event Action<float> OnHealthChanged;
    public event Action<int, int> OnMonoliumCountChanged;
    public event Action<int, int> OnHealthPackChanged;
    public event Action OnDied;
    public string LastAttackerName { get; private set; } = "desconocido";

    public InputSystem_Actions inputs;
    private Vector2 moveInput;

    public int MaxMonolium = 10;
    public int MonoliumCount = 0;

    public int MaxMonoliumValue => MaxMonolium;
    public int MonoliumCountValue => MonoliumCount;

    public float maxHealth = 500f;
    [Range(0f, 0.9f)] public float damageReduction = 0.5f;

    private float _currentHealth;
    public float currentHealth
    {
        get => _currentHealth;
        private set
        {
            _currentHealth = value;
            OnHealthChanged?.Invoke(_currentHealth);
        }
    }

    public bool IsAlive => currentHealth > 0;

    [SerializeField] private int maxHealthPacks = 3;
    [SerializeField] private float healthRegenAmount = 150f;
    [SerializeField] private float regenCooldown = 20f;
    private int currentHealthPacks;
    public int MaxHealthPacks => maxHealthPacks;

    [Header("Dash")]
    public float dashForce = 25f;
    public float dashDuration = 0.15f;
    public float dashCooldown = 1f;

    [Header("Dash contra asteroides")]
    public float dashDamage = 100f;
    public float dashSplitForceMultiplier = 0.5f;

    private bool isDashing = false;
    private bool isOnCooldown = false;

    public bool IsDashing => isDashing;

    [Header("Sprint")]
    public float sprintMultiplier = 1.8f;
    public float maxStamina = 100f;
    public float staminaDrainRate = 20f;
    public float staminaRegenRate = 10f;

    private float currentStamina;
    private bool isSprinting = false;

    public GameObject bulletPrefab;
    public float bulletSpeed = 15;
    public Transform[] firePoints;

    [Header("Mejora de balas")]
    public bool bulletsUpgraded = false;
    public float bulletUpgradeSize = 1.25f;
    public float bulletUpgradeDamageMultiplier = 1.5f;
    [SerializeField] private float bulletUpgradeFireInterval = 0.25f;
    private float nextFireTime;
    private int trooperUpgradeLevel;
    public int TrooperUpgradeLevel => trooperUpgradeLevel;
    private float bulletKnockback;
    [SerializeField] private float trooperBulletScale = 1.7f;
    private bool trooperPatternUnlocked;
    private int nextFirePoint;
    [Header("Disparo cargado")]
    [SerializeField] private Transform chargeOrigin;
    [SerializeField] private float chargeDuration = 2.2f;
    [SerializeField] private float chargedDamageMultiplier = 4f;
    [SerializeField] private float chargedKnockback = 240f;
    private bool chargeUnlocked, charging;
    private float chargeTimer;
    private GameObject chargeVisual;

    [Header("Tecnología de invisibilidad")]
    [SerializeField] private float invisibilityCooldown = 30f;
    [SerializeField] private float invisibilityDurationSingle = 10f;
    [SerializeField] private float invisibilityDurationDouble = 25f;
    private int invisibilityUpgradeCount;
    private float invisibilityStartedAt;
    private float invisibilityReadyAt;
    private SpriteRenderer[] playerRenderers;
    private float[] originalSpriteAlpha;
    public bool IsInvisible { get; private set; }

    private Collider2D playerCollider;

    public float speed = 12f;
    public Rigidbody2D rb;

    [Header("Knockback")]
    public float knockbackDuration = 0.15f;
    private Vector2 knockbackDirection = Vector2.zero;
    private float knockbackForce = 0f;
    private float knockbackTimer = 0f;

    private AudioSource movementAudio;
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this.gameObject);
            return;
        }
        Instance = this;

        if (rb == null)
        {
            rb = GetComponent<Rigidbody2D>();
        }
        inputs = new InputSystem_Actions();

        movementAudio = GetComponent<AudioSource>();
        if (movementAudio == null)
        {
            Debug.LogError("Player1 necesita un componente AudioSource para el sonido de movimiento.");
        }
        movementAudio.loop = true;

        playerCollider = GetComponent<Collider2D>();
        playerRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        originalSpriteAlpha = new float[playerRenderers.Length];
        for (int i = 0; i < playerRenderers.Length; i++) originalSpriteAlpha[i] = playerRenderers[i].color.a;
        if (playerCollider == null)
        {
            Debug.Log("Se necesita un collider en el mismo objeto");
        }
    }

    private void Start()
    {
        PlayerAnimator = GetComponent<Animator>();

        //---------------------------------------

        currentHealth = maxHealth;
        currentStamina = maxStamina;
        currentHealthPacks = maxHealthPacks;
        OnHealthPackChanged?.Invoke(currentHealthPacks, maxHealthPacks);
        StartCoroutine(RegenerateHealthPack());
    }

    public void TakeDamage(float amount)
    {
        if (!IsAlive)
        {
            return;
        }

        CancelInvisibility();
        float finalDamage = Mathf.Max(0f, amount) * (1f - damageReduction);
        currentHealth -= finalDamage;
        Debug.Log("Fuiste herido. Vida restante " + currentHealth + " .");

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    public void SetLastAttacker(string attackerName)
    {
        if (!string.IsNullOrWhiteSpace(attackerName)) LastAttackerName = attackerName;
    }

    private void OnEnable()
    {
        inputs.Enable();
        inputs.Player.Move.started += OnMove;
        inputs.Player.Move.started += OnMoveStart;

        inputs.Player.Move.performed += OnMove;

        inputs.Player.Move.canceled += OnMove;
        inputs.Player.Move.canceled += OnMoveStop;

        inputs.Player.Sprint.started += OnSprintStarted;
        inputs.Player.Sprint.canceled += OnSprintCanceled;

        inputs.Player.Dash.performed += OnDash;

        inputs.Player.Fire.performed += OnFire;
        inputs.Player.Fire.canceled += OnFireReleased;
    }

    private void OnMoveStart(InputAction.CallbackContext context)
    {
        //----------------------
        PlayerAnimator.SetBool("IsMoving", true); //<--- animacion
        //-------------------------

        if (movementAudio != null && !movementAudio.isPlaying)
        {
            movementAudio.Play();
        }

    }

    private void OnMoveStop(InputAction.CallbackContext context)
    {
        //----------------------
        PlayerAnimator.SetBool("IsMoving", false);
        //-------------------------
        if (movementAudio != null)
        {
            movementAudio.Stop();
        }
    }

    private void OnMove(InputAction.CallbackContext context)
    {
        moveInput = context.ReadValue<Vector2>();
    }

    private void OnSprintStarted(InputAction.CallbackContext context)
    {
        if (currentStamina > 0f)
        {
            isSprinting = true;
        }
    }

    private void OnSprintCanceled(InputAction.CallbackContext context)
    {
        isSprinting = false;
    }

    private void OnDash(InputAction.CallbackContext context)
    {
        CancelInvisibility();
        Debug.LogWarning("Esta dasheando");

        if (!isDashing && !isOnCooldown)
        {
            Vector2 dashDirection = moveInput.normalized;

            if (dashDirection.magnitude == 0)
            {
                Debug.Log("El Dash no esta permitido si el jugador no esta en movimiento");
                return;
            }
            StartCoroutine(PerformDash(dashDirection));
        }
    }

    private IEnumerator PerformDash(Vector2 direction)
    {
        isDashing = true;
        isOnCooldown = true;

        rb.linearVelocity = direction * dashForce;

        yield return new WaitForSeconds(dashDuration);
        isDashing = false;

        yield return new WaitForSeconds(dashCooldown);
        isOnCooldown = false;
    }




    private void FixedUpdate()
    {
        if (knockbackTimer > 0f)
        {
            rb.linearVelocity = knockbackDirection * knockbackForce;
            knockbackTimer -= Time.fixedDeltaTime;
            return;
        }

        if (!isDashing)
        {
            MovementController();
        }
    }

    public void ApplyKnockback(Vector2 direction, float force)
    {
        if (!IsAlive || force <= 0f) return;

        knockbackDirection = direction.normalized;
        knockbackForce = force;
        knockbackTimer = knockbackDuration;
    }
    public void MovementController()
    {
        if (rb == null)
        {
            return;
        }
        float currentSpeed = isSprinting ? speed * sprintMultiplier : speed;
        Vector2 targetVelocity = moveInput * currentSpeed;
        rb.linearVelocity = targetVelocity;
    }

    private void OnDisable()
    {
        if (inputs == null) return;

        inputs.Player.Move.started -= OnMove;
        inputs.Player.Move.started -= OnMoveStart;

        inputs.Player.Move.performed -= OnMove;

        inputs.Player.Move.canceled -= OnMove;
        inputs.Player.Move.canceled -= OnMoveStop;

        inputs.Player.Sprint.started -= OnSprintStarted;
        inputs.Player.Sprint.canceled -= OnSprintCanceled;

        inputs.Player.Dash.performed -= OnDash;
        inputs.Player.Fire.performed -= OnFire;

        inputs.Disable();

        if (movementAudio != null)
        {
            movementAudio.Stop();
        }
    }

    private void OnFire(InputAction.CallbackContext context)
    {
        Shoot();
    }

    private void Shoot()
    {
        CancelInvisibility();
        if (bulletPrefab == null || Time.time < nextFireTime)
        {
            return;
        }
        nextFireTime = Time.time + bulletUpgradeFireInterval;

        Vector3 mousePos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        mousePos.z = 0f;

        if (firePoints != null && firePoints.Length > 0)
        {
            if (bulletsUpgraded && trooperPatternUnlocked)
            {
                for (int i = 0; i < firePoints.Length; i++)
                {
                    int index = (nextFirePoint + i) % firePoints.Length;
                    if (firePoints[index] != null) { FireBullet(firePoints[index].position, mousePos); nextFirePoint = (index + 1) % firePoints.Length; break; }
                }
            }
            else foreach (Transform firePoint in firePoints) if (firePoint != null) FireBullet(firePoint.position, mousePos);
        }
        else
        {
            FireBullet(transform.position, mousePos);
        }
    }

    private void FireBullet(Vector3 origin, Vector3 target)
    {
        Vector3 direction = (target - origin).normalized;
        if (direction.sqrMagnitude < 0.001f)
        {
            direction = transform.right;
        }

        GameObject bullet = Instantiate(bulletPrefab, origin, Quaternion.identity);

        if (bulletsUpgraded)
        {
            bullet.transform.localScale *= bulletUpgradeSize * (trooperPatternUnlocked ? trooperBulletScale : 1f);
            BulletPlayer bulletPlayer = bullet.GetComponent<BulletPlayer>();
            if (bulletPlayer != null)
            {
                bulletPlayer.SetDamage(bulletPlayer.DamageAmount * bulletUpgradeDamageMultiplier);
                bulletPlayer.SetKnockback(bulletKnockback);
            }
        }

        Rigidbody2D rbBullet = bullet.GetComponent<Rigidbody2D>();
        if (rbBullet != null)
        {
            rbBullet.linearVelocity = direction * bulletSpeed;
        }

        Collider2D bulletCollider = bullet.GetComponent<Collider2D>();
        if (bulletCollider != null && playerCollider != null)
        {
            Physics2D.IgnoreCollision(playerCollider, bulletCollider);
        }
    }

    public void UpgradeBullets()
    {
        trooperUpgradeLevel = Mathf.Min(3, trooperUpgradeLevel + 1);
        bulletsUpgraded = true;
        trooperPatternUnlocked = true;
        if (trooperUpgradeLevel == 1) { bulletUpgradeDamageMultiplier = 1.5f; bulletKnockback = 0f; }
        else if (trooperUpgradeLevel == 2) { bulletUpgradeDamageMultiplier = 1.7f; bulletUpgradeFireInterval = 0.22f; bulletKnockback = 2f; }
        else { bulletUpgradeDamageMultiplier = 2.5f; bulletUpgradeFireInterval = 0.20f; bulletKnockback = 3f; }
    }

    public void UnlockChargedShot() => chargeUnlocked = true;

    public void UnlockInvisibility()
    {
        invisibilityUpgradeCount = Mathf.Min(2, invisibilityUpgradeCount + 1);
        Debug.Log("Mejora de invisibilidad: " + invisibilityUpgradeCount + "/2");
    }

    private void UpdateInvisibility()
    {
        if (Keyboard.current == null) return;
        bool holdingX = Keyboard.current.xKey.isPressed;
        if (!holdingX)
        {
            if (IsInvisible) CancelInvisibility();
            return;
        }
        if (invisibilityUpgradeCount <= 0 || Time.time < invisibilityReadyAt) return;
        if (!IsInvisible)
        {
            IsInvisible = true;
            invisibilityStartedAt = Time.time;
            SetPlayerAlpha(0.18f);
        }
        float duration = invisibilityUpgradeCount >= 2 ? invisibilityDurationDouble : invisibilityDurationSingle;
        if (Time.time - invisibilityStartedAt >= duration) CancelInvisibility();
    }

    public void CancelInvisibility()
    {
        if (!IsInvisible) return;
        IsInvisible = false;
        invisibilityReadyAt = Time.time + invisibilityCooldown;
        if (playerRenderers == null) return;
        for (int i = 0; i < playerRenderers.Length; i++)
            if (playerRenderers[i] != null) { Color c = playerRenderers[i].color; c.a = originalSpriteAlpha[i]; playerRenderers[i].color = c; }
    }

    private void SetPlayerAlpha(float multiplier)
    {
        if (playerRenderers == null) return;
        for (int i = 0; i < playerRenderers.Length; i++)
            if (playerRenderers[i] != null) { Color c = playerRenderers[i].color; c.a = originalSpriteAlpha[i] * multiplier; playerRenderers[i].color = c; }
    }

    private void OnFireReleased(InputAction.CallbackContext context)
    {
        if (!chargeUnlocked || !charging) return;
        charging = false;
        FireChargedShot(Mathf.Clamp01(chargeTimer / chargeDuration));
        chargeTimer = 0f;
        if (chargeVisual != null) Destroy(chargeVisual);
    }

    private void FireChargedShot(float charge)
    {
        if (bulletPrefab == null) return;
        Vector3 origin = chargeOrigin != null ? chargeOrigin.position : transform.position + transform.up * 0.6f;
        Vector3 target = Camera.main != null ? Camera.main.ScreenToWorldPoint(Input.mousePosition) : origin + transform.up;
        target.z = 0;
        GameObject bullet = Instantiate(bulletPrefab, origin, Quaternion.identity);
        bullet.transform.localScale = Vector3.Scale(bullet.transform.localScale, Vector3.Lerp(Vector3.one, new Vector3(5.6140466f, 6.2042823f, 1f), charge));
        BulletPlayer script = bullet.GetComponent<BulletPlayer>();
        if (script != null) { script.SetDamage(script.DamageAmount * Mathf.Lerp(1f, chargedDamageMultiplier, charge)); script.SetKnockback(chargedKnockback * charge); }
        Rigidbody2D body = bullet.GetComponent<Rigidbody2D>();
        if (body != null) body.linearVelocity = ((target-origin).normalized) * bulletSpeed;
    }

    private void Update()
    {
        UpdateInvisibility();
        if (chargeUnlocked && Mouse.current != null && Mouse.current.leftButton.isPressed)
        {
            charging = true;
            chargeTimer = Mathf.Min(chargeDuration, chargeTimer + Time.deltaTime);
            if (chargeVisual == null) { chargeVisual = GameObject.CreatePrimitive(PrimitiveType.Sphere); chargeVisual.name = "Carga de disparo"; Destroy(chargeVisual.GetComponent<Collider>()); }
            Vector3 origin = GetChargePosition();
            chargeVisual.transform.position = origin;
            float t = chargeTimer / chargeDuration;
            chargeVisual.transform.localScale = Vector3.Lerp(Vector3.one * 0.2f, new Vector3(5.6140466f, 6.2042823f, 1f), t);
        }
        if(Input.GetKeyDown(KeyCode.E))
        {
            UseHealthPack();
        }

        HandleStamina();
    }

    private Vector3 GetChargePosition()
    {
        if (chargeOrigin != null) return chargeOrigin.position;
        if (firePoints != null && firePoints.Length >= 2 && firePoints[0] != null && firePoints[1] != null)
            return (firePoints[0].position + firePoints[1].position) * 0.5f;
        return transform.position + transform.up * 0.6f;
    }

    private void HandleStamina()
    {
        if (isSprinting && moveInput.magnitude > 0f)
        {
            currentStamina -= staminaDrainRate * Time.deltaTime;
            if (currentStamina <= 0f)
            {
                currentStamina = 0f;
                isSprinting = false;
            }
        }
        else
        {
            if (currentStamina < maxStamina)
            {
                currentStamina += staminaRegenRate * Time.deltaTime;
                if (currentStamina > maxStamina)
                {
                    currentStamina = maxStamina;
                }
            }
        }
    }

    public void UseHealthPack()
    {
        if (!IsAlive) return;

        if (currentHealth > 350f)
        {
            Debug.Log("Vida alta. No se necesita Health Pack, ya que la curación se desperdiciaría.");
            return;
        }

        if (currentHealthPacks > 0)
        {
            currentHealthPacks--;

            float newHealth = currentHealth + healthRegenAmount;
            currentHealth = Mathf.Min(newHealth, maxHealth);
            OnHealthPackChanged?.Invoke(currentHealthPacks, maxHealthPacks);

            Debug.Log("Health Pack usado (E). Curación: " + healthRegenAmount + ". Stacks restantes: " + currentHealthPacks);
        }
        else
        {
            Debug.Log("No quedan Health Packs disponibles.");
        }
    }

    private IEnumerator RegenerateHealthPack()
    {
        while (true)
        {
            yield return new WaitForSeconds(regenCooldown);

            if (currentHealthPacks < maxHealthPacks)
            {
                currentHealthPacks++;
                OnHealthPackChanged?.Invoke(currentHealthPacks, maxHealthPacks);
                Debug.Log("Health Pack recargado automáticamente. Total: " + currentHealthPacks);
            }
        }
    }

    public void CollectMonolium(Monolium monoliumObject)
    {
        if (MonoliumCount < MaxMonolium)
        {
            if (Level1SoundManager.Instance != null && Level1SoundManager.Instance.MonoliumCollectClip != null)
            {
                Level1SoundManager.Instance.PlayClip(Level1SoundManager.Instance.MonoliumCollectClip, transform.position);
            }

            MonoliumCount++;
            OnMonoliumCountChanged?.Invoke(MonoliumCount, MaxMonolium);
            Debug.Log("Monolium Recolectado. " + MonoliumCount + " de " + MaxMonolium + " .");

            if (MonoliumCount == MaxMonolium)
            {
                Debug.Log("Recolectaste los Monolium, Ahora sal de este campo de guerra");
                monoliumObject.DestroyWall();
            }

            Destroy(monoliumObject.gameObject);
        }
    }

    public void Die()
    {
        currentHealth = 0;
        OnDied?.Invoke();

        Debug.Log("Has muerto.");
        Destroy(gameObject);
    }

    public Vector2 MoveInput => moveInput;
}
