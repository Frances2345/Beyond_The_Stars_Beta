using UnityEngine;
using System;

public class BulletPlayer : MonoBehaviour, IAttackable
{
    [SerializeField] private float damageAmount = 15;

    // Cuánto empujan los fragmentos al romper un asteroide (más bajo = menos vuelo).
    [SerializeField] private float splitForceMultiplier = 0.7f;
    [SerializeField] private float knockbackForce;

    public string IgnoreTag = "Player";

    public float DamageAmount => damageAmount;
    public float TimeDestroy = 5f;

    [Header("Estela de energia")]
    public Color trailColor = new Color(0.35f, 0.9f, 1f, 0.85f);
    public float trailWidth = 0.55f;
    public float trailTime = 0.18f;

    public void SetDamage(float value)
    {
        damageAmount = Mathf.Max(0f, value);
    }

    public void SetKnockback(float value) { knockbackForce = Mathf.Max(0f, value); }

    [SerializeField] private AudioClip shootSoundClip;
    private AudioSource audioSource;

    private void Awake()
    {
        EnergyTrail.Attach(gameObject, trailColor, trailWidth, trailTime);

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }

        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.clip = shootSoundClip;

        if (shootSoundClip != null)
        {
            audioSource.Play();
        }
    }

    public void AttackTarget(IDamageable target)
    {

    }

    private void Start()
    {
        Destroy(gameObject, TimeDestroy);

        if (shootSoundClip != null && shootSoundClip.length > TimeDestroy)
        {
            Destroy(gameObject, shootSoundClip.length);
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag(IgnoreTag))
        {
            return;
        }

        // La bala del jugador atraviesa su propio escudo.
        if (collision.GetComponentInParent<PlayerShield>() != null)
        {
            return;
        }

        IDamageable target = collision.GetComponent<IDamageable>();

        if (target != null)
        {
            if (knockbackForce > 0f)
            {
                Player1.Instance?.ApplyKnockback(((Vector2)collision.transform.position - (Vector2)transform.position).normalized, knockbackForce);
            }
            ISplitForceDamageable splitTarget = collision.GetComponent<ISplitForceDamageable>();
            if (splitTarget != null)
            {
                splitTarget.TakeDamage(DamageAmount, splitForceMultiplier);
            }
            else
            {
                target.TakeDamage(DamageAmount);
            }

            Destroy(gameObject);
            return;
        }

        Destroy(gameObject);
    }
}
