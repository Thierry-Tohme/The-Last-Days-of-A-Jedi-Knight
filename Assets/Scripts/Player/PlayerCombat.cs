using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Lightsaber combo, block and deflect, blaster, and the temporary Lightsaber Boost.</summary>
[RequireComponent(typeof(PlayerController), typeof(PlayerStats))]
public class PlayerCombat : MonoBehaviour
{
    [Serializable]
    public class Swing
    {
        public float damage = 20f;
        public float duration = 0.27f;
        [Tooltip("Seconds into the swing when the blade starts and stops hitting.")]
        public float activeFrom = 0.07f;
        public float activeTo = 0.2f;
        public Vector2 hitCenter = new Vector2(0.85f, 0.8f);
        public Vector2 hitSize = new Vector2(1.5f, 1.5f);
        public float knockback = 3f;
        public GameObject slashVfx;
        [Tooltip("Seconds into the swing when the slash effect appears.")]
        public float slashDelay = 0.07f;
    }

    [Header("Lightsaber combo (3 swings)")]
    [SerializeField] Swing[] swings = new Swing[3];
    [SerializeField] float comboWindow = 0.25f;
    [SerializeField] Vector2 slashOffset = new Vector2(0.2f, 0.9f);
    [SerializeField] GameObject hitVfx;

    [Header("Block and deflect")]
    [SerializeField] float blockForcePerSecond = 6f;
    [SerializeField] float blockMeleeForceCost = 10f;
    [SerializeField] float deflectForceCost = 4f;
    [SerializeField] float blockMinForce = 3f;
    [SerializeField] GameObject deflectVfx;
    [SerializeField] GameObject clashVfx;

    [Header("Blaster")]
    [SerializeField] Projectile boltPrefab;
    [SerializeField] GameObject muzzleVfx;
    [SerializeField] Vector2 muzzleOffset = new Vector2(0.85f, 1.12f);
    [SerializeField] float boltDamage = 15f;
    [SerializeField] float shotCooldown = 0.3f;

    [Header("Lightsaber Boost")]
    [SerializeField] float boostMultiplier = 1.75f;
    [SerializeField] float boostDuration = 12f;
    [SerializeField] Color boostSlashColor = new Color(1f, 0.6f, 0.2f);
    [SerializeField] ParticleSystem boostTrail;

    static readonly int[] AttackTriggers = { AnimParams.Attack1, AnimParams.Attack2, AnimParams.Attack3 };

    public bool IsAttacking { get; private set; }
    public bool IsBlocking { get; private set; }
    public bool BlasterEquipped { get; private set; }
    public float BoostDuration => boostDuration;
    public float BoostRemaining { get; private set; }

    PlayerController _controller;
    PlayerStats _stats;
    InputAction _attackInput, _blockInput, _shootInput, _toggleInput, _saberInput, _blasterInput;
    readonly HashSet<IDamageable> _alreadyHit = new HashSet<IDamageable>();
    Coroutine _combo;
    int _nextSwing;
    bool _attackQueued, _blockBroken;
    float _comboExpires, _nextShot, _shotLock;

    void Awake()
    {
        _controller = GetComponent<PlayerController>();
        _stats = GetComponent<PlayerStats>();
        InputActionMap map = InputSystem.actions.FindActionMap("Player", true);
        _attackInput = map.FindAction("Attack", true);
        _blockInput = map.FindAction("Block", true);
        _shootInput = map.FindAction("Shoot", true);
        _toggleInput = map.FindAction("ToggleWeapon", true);
        _saberInput = map.FindAction("SelectSaber", true);
        _blasterInput = map.FindAction("SelectBlaster", true);
    }

    void Update()
    {
        if (Time.timeScale <= 0f) return;
        _shotLock -= Time.deltaTime;
        UpdateBoost();

        if (!_controller.CanAct)
        {
            IsBlocking = false;
            return;
        }

        UpdateWeaponChoice();
        if (_shootInput.WasPressedThisFrame()) TryShoot();
        if (_attackInput.WasPressedThisFrame())
        {
            if (BlasterEquipped) TryShoot();
            else if (IsAttacking) _attackQueued = true;
            else _combo = StartCoroutine(Combo());
        }
        UpdateBlock();
    }

    // ---- Weapons

    void UpdateWeaponChoice()
    {
        bool unlocked = GameManager.Instance.BlasterUnlocked;
        if (!unlocked || _saberInput.WasPressedThisFrame()) BlasterEquipped = false;
        else if (_blasterInput.WasPressedThisFrame()) BlasterEquipped = true;
        else if (_toggleInput.WasPressedThisFrame()) BlasterEquipped = !BlasterEquipped;
    }

    void TryShoot()
    {
        if (!GameManager.Instance.BlasterUnlocked || IsAttacking || Time.time < _nextShot) return;
        _nextShot = Time.time + shotCooldown;
        _shotLock = 0.2f;
        IsBlocking = false;
        _controller.Animator.SetTrigger(AnimParams.Shoot);
        Sfx.Play(SoundId.PlayerShoot);

        var direction = new Vector2(_controller.Facing, 0f);
        Vector2 muzzle = FromBody(muzzleOffset);
        Projectile bolt = Instantiate(boltPrefab, muzzle, Quaternion.identity);
        bolt.Launch(direction, boltDamage, GameLayers.Enemy, gameObject);
        Spawn(muzzleVfx, muzzle);
    }

    IEnumerator Combo()
    {
        IsAttacking = true;
        IsBlocking = false;
        if (Time.time > _comboExpires) _nextSwing = 0;

        do
        {
            _attackQueued = false;
            int index = _nextSwing;
            Swing swing = swings[index];
            _nextSwing = (index + 1) % swings.Length;
            _alreadyHit.Clear();
            _controller.FaceInput();
            _controller.Animator.SetTrigger(AttackTriggers[index]);
            Sfx.Play(SoundId.SaberSwing);

            bool slashShown = false;
            for (float t = 0f; t < swing.duration; t += Time.deltaTime)
            {
                if (!slashShown && t >= swing.slashDelay)
                {
                    slashShown = true;
                    ShowSlash(swing);
                }
                if (t >= swing.activeFrom && t <= swing.activeTo) HitEnemies(swing);
                yield return null;
            }
        }
        while (_attackQueued && _nextSwing != 0); // the third swing ends the chain

        _comboExpires = Time.time + comboWindow;
        IsAttacking = false;
    }

    void HitEnemies(Swing swing)
    {
        foreach (Collider2D hit in Physics2D.OverlapBoxAll(FromBody(swing.hitCenter), swing.hitSize, 0f, GameLayers.EnemyMask))
        {
            var victim = hit.GetComponentInParent<IDamageable>();
            if (victim == null || !_alreadyHit.Add(victim)) continue;
            HitResult result = victim.TakeDamage(new DamageInfo
            {
                Amount = swing.damage * (BoostRemaining > 0f ? boostMultiplier : 1f),
                Direction = new Vector2(_controller.Facing, 0f),
                Knockback = swing.knockback,
                Source = gameObject
            });
            if (result == HitResult.Ignored) continue;
            bool clash = result == HitResult.Blocked;
            Spawn(clash ? clashVfx : hitVfx, hit.ClosestPoint(FromBody(swing.hitCenter)));
            Sfx.Play(clash ? SoundId.SaberClash : SoundId.SaberHit);
        }
    }

    void ShowSlash(Swing swing)
    {
        if (swing.slashVfx == null) return;
        GameObject slash = Instantiate(swing.slashVfx, _controller.Visual);
        slash.transform.localPosition = slashOffset;
        if (BoostRemaining > 0f) slash.GetComponent<SpriteRenderer>().color = boostSlashColor;
    }

    // ---- Block

    /// <summary>Only the lightsaber can block; with the blaster drawn the button does nothing.</summary>
    void UpdateBlock()
    {
        bool held = _blockInput.IsPressed();
        if (!held) _blockBroken = false;

        bool was = IsBlocking;
        IsBlocking = held && !BlasterEquipped && !_blockBroken && !IsAttacking && _shotLock <= 0f && _stats.Force > (was ? 0f : blockMinForce);
        if (IsBlocking) _stats.DrainForce(blockForcePerSecond * Time.deltaTime);
        BreakBlockIfDrained();
    }

    void BreakBlockIfDrained()
    {
        if (!IsBlocking || _stats.Force > 0f) return;
        IsBlocking = false;
        _blockBroken = true; // needs a fresh press
    }

    /// <summary>Called by PlayerStats for every hit. Only stops attacks coming from the side Azur is facing.</summary>
    public bool TryBlock(DamageInfo info)
    {
        if (!IsBlocking || info.Unblockable || info.Direction.x * _controller.Facing > 0f) return false;
        _stats.DrainForce((info.IsProjectile ? deflectForceCost : blockMeleeForceCost) + info.ExtraBlockCost);
        _controller.Animator.SetTrigger(AnimParams.Deflect);
        Spawn(deflectVfx, FromBody(new Vector2(0.5f, 0.9f)));
        if (!info.IsProjectile)
        {
            Spawn(clashVfx, FromBody(new Vector2(0.6f, 1.1f)));
            Sfx.Play(SoundId.SaberClash);
        }
        BreakBlockIfDrained();
        return true;
    }

    // ---- Boost

    public void ActivateSaberBoost()
    {
        BoostRemaining = boostDuration;
        if (boostTrail != null) boostTrail.Play();
    }

    void UpdateBoost()
    {
        if (BoostRemaining <= 0f) return;
        BoostRemaining = Mathf.Max(0f, BoostRemaining - Time.deltaTime);
        if (BoostRemaining <= 0f && boostTrail != null) boostTrail.Stop();
    }

    // ---- Shared

    /// <summary>Cancels any action in progress. Called when Azur is hurt or dies.</summary>
    public void Interrupt()
    {
        if (_combo != null) StopCoroutine(_combo);
        _combo = null;
        IsAttacking = IsBlocking = _attackQueued = false;
        _nextSwing = 0;
        // Unconsumed triggers would otherwise fire after the hurt animation.
        Animator a = _controller.Animator;
        foreach (int trigger in AttackTriggers) a.ResetTrigger(trigger);
        a.ResetTrigger(AnimParams.Deflect);
        a.ResetTrigger(AnimParams.Shoot);
        a.ResetTrigger(AnimParams.DoubleJump);
    }

    Vector2 FromBody(Vector2 offset) => (Vector2)transform.position + new Vector2(offset.x * _controller.Facing, offset.y);

    void Spawn(GameObject prefab, Vector2 position)
    {
        if (prefab == null) return;
        GameObject vfx = Instantiate(prefab, position, Quaternion.identity);
        vfx.transform.localScale = new Vector3(_controller.Facing, 1f, 1f);
    }

    void OnDrawGizmosSelected()
    {
        if (swings == null) return;
        int facing = _controller != null ? _controller.Facing : 1;
        Gizmos.color = Color.red;
        foreach (Swing s in swings)
            if (s != null) Gizmos.DrawWireCube((Vector2)transform.position + new Vector2(s.hitCenter.x * facing, s.hitCenter.y), s.hitSize);
    }
}
