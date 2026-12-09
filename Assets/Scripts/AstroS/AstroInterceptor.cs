using System;
using UnityEngine;

public class AstroInterceptor : MonoBehaviour, IDamageable
{
    public enum AttackPattern { Random, MovingPass, HoldAndBurst }
    private enum State { Approach, FireBurst, CrossTarget, Reposition }

    [Header("Patron de ataque")]
    public AttackPattern attackPattern = AttackPattern.Random;
    public Transform[] firePoints;
    [Min(1)] public int shotsPerBurst = 6;
    public float movingShotInterval = 0.13f;
    public float stationaryShotInterval = 0.28f;
    public float bulletKnockback = 3f;

    [Header("Movimiento y puntería")]
    public float maxHealth = 550f;
    public int scoreValue = 35;
    public float approachSpeed = 96f;
    public float passSpeed = 140f;
    public float repositionSpeed = 84f;
    public float preferredDistance = 72f;
    public float distanceTolerance = 8f;
    public float passDistance = 90f;
    public float repositionMinDistance = 70f;
    public float repositionMaxDistance = 105f;
    [Range(0f, 1f)] public float playerLead = 0.55f;
    public GameObject bulletPrefab;
    public float bulletSpeed = 110f;
    public float shieldDamage = 35f;

    private Transform player;
    private Rigidbody2D body;
    private float health;
    private float shotTimer;
    private int shotsFired;
    private int nextFirePoint;
    private State state;
    private Vector2 movementTarget;
    private float nextMoveBurstDistance;
    public event Action OnDied;
    public bool IsAlive => health > 0f;

    private void Start()
    {
        CacheComponents();
        if (Player1.Instance != null) player = Player1.Instance.transform;
        else
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null) player = playerObject.transform;
        }
        if (attackPattern == AttackPattern.Random)
            attackPattern = UnityEngine.Random.value < 0.5f ? AttackPattern.MovingPass : AttackPattern.HoldAndBurst;
        state = State.Approach;
        nextMoveBurstDistance = UnityEngine.Random.Range(preferredDistance - distanceTolerance, preferredDistance + distanceTolerance);
    }

    private void CacheComponents()
    {
        if (body == null) body = GetComponent<Rigidbody2D>();
    }

    private void OnEnable()
    {
        CacheComponents();
        health = maxHealth;
        if (body != null) body.linearVelocity = Vector2.zero;
        state = State.Approach;
        shotsFired = 0;
    }

    private void Update()
    {
        if (player == null)
        {
            if (Player1.Instance != null) player = Player1.Instance.transform;
            else
            {
                GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
                if (playerObject != null) player = playerObject.transform;
            }
        }
        if (player == null || !IsAlive || body == null) return;
        Vector2 toPlayer = (Vector2)player.position - (Vector2)transform.position;
        float distance = toPlayer.magnitude;
        FacePlayer(toPlayer);
        if (attackPattern == AttackPattern.MovingPass && state == State.Approach && distance <= nextMoveBurstDistance)
            BeginBurst();

        switch (state)
        {
            case State.Approach: UpdateApproach(toPlayer, distance); break;
            case State.FireBurst: UpdateBurst(toPlayer); break;
            case State.CrossTarget:
                MoveTo(movementTarget, passSpeed, State.Reposition);
                if (state == State.Reposition) PickNewPositionAroundPlayer();
                break;
            case State.Reposition: MoveTo(movementTarget, repositionSpeed, State.Approach); break;
        }
    }

    private void UpdateApproach(Vector2 toPlayer, float distance)
    {
        if (attackPattern == AttackPattern.MovingPass)
        {
            if (distance <= nextMoveBurstDistance) BeginBurst();
            else body.linearVelocity = toPlayer.normalized * approachSpeed;
            return;
        }

        float delta = distance - preferredDistance;
        if (Mathf.Abs(delta) <= distanceTolerance)
        {
            body.linearVelocity = Vector2.zero;
            BeginBurst();
        }
        else
        {
            body.linearVelocity = (delta > 0f ? toPlayer : -toPlayer).normalized * approachSpeed;
        }
    }

    private void BeginBurst()
    {
        state = State.FireBurst;
        shotsFired = 0;
        shotTimer = 0f;
        if (attackPattern == AttackPattern.HoldAndBurst) body.linearVelocity = Vector2.zero;
    }

    private void UpdateBurst(Vector2 toPlayer)
    {
        if (attackPattern == AttackPattern.MovingPass)
            body.linearVelocity = toPlayer.normalized * approachSpeed;
        else
            body.linearVelocity = Vector2.zero;

        shotTimer += Time.deltaTime;
        float interval = attackPattern == AttackPattern.MovingPass ? movingShotInterval : stationaryShotInterval;
        if (shotTimer < interval) return;
        shotTimer = 0f;
        FireOneShot();
        shotsFired++;
        if (shotsFired < shotsPerBurst) return;

        Vector2 directionToPlayer = ((Vector2)player.position - (Vector2)transform.position).normalized;
        if (attackPattern == AttackPattern.MovingPass)
        {
            movementTarget = (Vector2)player.position + directionToPlayer * passDistance;
            state = State.CrossTarget;
        }
        else
        {
            PickNewPositionAroundPlayer();
            state = State.Reposition;
        }
    }

    private void FireOneShot()
    {
        if (bulletPrefab == null || player == null) return;
        Transform muzzle = GetNextFirePoint();
        Vector3 origin = muzzle != null ? muzzle.position : transform.position;
        Rigidbody2D playerBody = player.GetComponent<Rigidbody2D>();
        float travelTime = Vector2.Distance(origin, player.position) / Mathf.Max(1f, bulletSpeed);
        Vector2 aim = (Vector2)player.position;
        if (playerBody != null) aim += playerBody.linearVelocity * travelTime * playerLead;
        Vector2 direction = (aim - (Vector2)origin).normalized;

        GameObject bullet = Instantiate(bulletPrefab, origin, Quaternion.identity);
        Rigidbody2D bulletBody = bullet.GetComponent<Rigidbody2D>();
        if (bulletBody != null) bulletBody.linearVelocity = direction * bulletSpeed;
        BulletEnemy enemyBullet = bullet.GetComponent<BulletEnemy>();
        if (enemyBullet != null)
        {
            enemyBullet.attackerDisplayName = "Astro Interceptor";
            enemyBullet.knockbackForce = bulletKnockback;
            enemyBullet.shieldDamage = shieldDamage;
        }
    }

    private Transform GetNextFirePoint()
    {
        if (firePoints == null || firePoints.Length == 0) return null;
        for (int i = 0; i < firePoints.Length; i++)
        {
            int index = (nextFirePoint + i) % firePoints.Length;
            if (firePoints[index] == null) continue;
            nextFirePoint = (index + 1) % firePoints.Length;
            return firePoints[index];
        }
        return null;
    }

    private void PickNewPositionAroundPlayer()
    {
        float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        float radius = UnityEngine.Random.Range(repositionMinDistance, repositionMaxDistance);
        movementTarget = (Vector2)player.position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
    }

    private void MoveTo(Vector2 target, float speed, State nextState)
    {
        Vector2 delta = target - (Vector2)transform.position;
        if (delta.magnitude <= distanceTolerance)
        {
            body.linearVelocity = Vector2.zero;
            state = nextState;
            if (nextState == State.Approach)
                nextMoveBurstDistance = UnityEngine.Random.Range(preferredDistance - distanceTolerance, preferredDistance + distanceTolerance);
            return;
        }
        body.linearVelocity = delta.normalized * speed;
    }

    private void FacePlayer(Vector2 direction)
    {
        if (direction.sqrMagnitude < 0.001f) return;
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
    }

    public void TakeDamage(float amount)
    {
        if (!IsAlive) return;
        health -= amount;
        if (health <= 0f) Die();
    }

    public void Die()
    {
        if (!IsAlive) return;
        health = 0f;
        OnDied?.Invoke();
        if (ScoreManager.Instance != null) ScoreManager.Instance.AddScore(scoreValue);
        if (Level1SoundManager.Instance != null && Level1SoundManager.Instance.StriderDeath != null)
            Level1SoundManager.Instance.PlayClip(Level1SoundManager.Instance.StriderDeath, transform.position);
        Destroy(gameObject);
    }
}
