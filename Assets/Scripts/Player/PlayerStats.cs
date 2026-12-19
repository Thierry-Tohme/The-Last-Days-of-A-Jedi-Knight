using System;
using UnityEngine;

/// <summary>Azur's Health and Force meters, and the entry point for all incoming damage.</summary>
public class PlayerStats : MonoBehaviour, IDamageable
{
    [Header("Health")]
    [SerializeField] float maxHealth = 100f;
    [SerializeField] float invulnerableTime = 0.6f;

    [Header("Force")]
    [SerializeField] float maxForce = 100f;
    [SerializeField] float forceRegenPerSecond = 2f;

    public float MaxHealth => maxHealth;
    public float MaxForce => maxForce;
    public float Health { get; private set; }
    public float Force { get; private set; }
    public bool IsDead { get; private set; }

    /// <summary>When set, damage can't take the last point of health. For the scripted finale.</summary>
    public bool CannotDie { get; set; }

    public event Action<DamageInfo> Damaged;
    public event Action Died;
    public event Action Revived;

    PlayerController _controller;
    PlayerCombat _combat;
    float _invulnerableUntil;

    public bool IsInvulnerable => Time.time < _invulnerableUntil;

    void Awake()
    {
        _controller = GetComponent<PlayerController>();
        _combat = GetComponent<PlayerCombat>();
        Health = maxHealth;
        Force = maxForce;
    }

    void Update()
    {
        if (!IsDead && !_combat.IsBlocking && !_controller.IsHealing) RestoreForce(forceRegenPerSecond * Time.deltaTime);
    }

    public HitResult TakeDamage(DamageInfo info)
    {
        if (IsDead || Health <= 0f) return HitResult.Ignored;
        if (_combat.TryBlock(info)) return HitResult.Blocked;
        if (IsInvulnerable) return HitResult.Ignored;

        Health = Mathf.Max(CannotDie ? 1f : 0f, Health - info.Amount);
        _invulnerableUntil = Time.time + invulnerableTime;
        if (Health <= 0f)
        {
            IsDead = true;
            Died?.Invoke();
        }
        else Damaged?.Invoke(info);
        return HitResult.Hit;
    }

    /// <summary>Health loss that ignores blocking and invulnerability, for falling into a pit.</summary>
    public void LoseHealth(float amount)
    {
        if (IsDead || Health <= 0f) return;
        Health = Mathf.Max(CannotDie ? 1f : 0f, Health - amount);
        if (Health > 0f) return;
        IsDead = true;
        Died?.Invoke();
    }

    /// <summary>Lowers health as far as 0 without causing a Game Over. Only for the scripted finale.</summary>
    public void DrainHealthTo(float value) => Health = Mathf.Clamp(value, 0f, Health);

    public void MakeInvulnerable(float seconds) => _invulnerableUntil = Mathf.Max(_invulnerableUntil, Time.time + seconds);

    /// <summary>Pays a flat cost, or does nothing and returns false if there isn't enough Force.</summary>
    public bool TrySpendForce(float amount)
    {
        if (Force < amount) return false;
        Force -= amount;
        return true;
    }

    /// <summary>Drains up to the given amount and returns how much was actually taken.</summary>
    public float DrainForce(float amount)
    {
        float taken = Mathf.Min(Force, amount);
        Force -= taken;
        return taken;
    }

    public void RestoreForce(float amount) => Force = Mathf.Min(maxForce, Force + amount);

    public void RestoreHealth(float amount)
    {
        if (!IsDead) Health = Mathf.Min(maxHealth, Health + amount);
    }

    /// <summary>Back to full meters with brief invulnerability.</summary>
    public void Revive()
    {
        IsDead = false;
        Health = maxHealth;
        Force = maxForce;
        _invulnerableUntil = Time.time + invulnerableTime;
        Revived?.Invoke();
    }
}
