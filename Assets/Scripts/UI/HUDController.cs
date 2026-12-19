using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Health and Force meters, pickup counters, weapon icons, boost timer and screen vignettes.</summary>
public class HUDController : MonoBehaviour
{
    [Header("Meters")]
    [SerializeField] Image healthFill;
    [SerializeField] Image forceFill;
    [SerializeField] TMP_Text healthText;
    [SerializeField] TMP_Text forceText;
    [SerializeField] float fillSpeed = 2.5f;

    [Header("Counters")]
    [SerializeField] TMP_Text chipText;
    [SerializeField] TMP_Text orbText;
    [SerializeField] TMP_Text enemyText;

    [Header("Boss")]
    [SerializeField] GameObject bossGroup;
    [SerializeField] Image bossFill;

    [Header("Weapons")]
    [SerializeField] Image saberIcon;
    [SerializeField] Image blasterIcon;
    [SerializeField] Color inactiveWeapon = new Color(1f, 1f, 1f, 0.35f);

    [Header("Lightsaber Boost")]
    [SerializeField] GameObject boostGroup;
    [SerializeField] Image boostFill;
    [SerializeField] TMP_Text boostText;

    [Header("Vignettes")]
    [SerializeField] Image damageVignette;
    [SerializeField] Image healVignette;
    [Tooltip("The screen edges stay red at or below this share of full health.")]
    [SerializeField, Range(0f, 1f)] float lowHealth = 0.5f;
    [Tooltip("Strength of the red when it first appears, and when health is nearly gone.")]
    [SerializeField, Range(0f, 1f)] float lowHealthMin = 0.75f;
    [SerializeField, Range(0f, 1f)] float lowHealthMax = 0.95f;
    [Tooltip("Plain red over the whole screen, so the warning also shows on red skies.")]
    [SerializeField] Image lowHealthTint;
    [SerializeField, Range(0f, 1f)] float tintStrength = 0.3f;

    PlayerStats _stats;
    PlayerCombat _combat;
    PlayerController _controller;
    BossVader _boss;
    int _enemies = -1;
    float _pulse;
    int _beat = -1;
    int _health = -1, _force = -1, _chips = -1, _required = -1, _orbs = -1, _boost = -1;

    void Start()
    {
        var stats = FindFirstObjectByType<PlayerStats>();
        if (stats != null) Bind(stats);
        SetAlpha(damageVignette, 0f);
        SetAlpha(healVignette, 0f);
        SetAlpha(lowHealthTint, 0f);
        _boss = FindFirstObjectByType<BossVader>();
        bossGroup.SetActive(false);
    }

    public void Bind(PlayerStats stats)
    {
        Unbind();
        _stats = stats;
        _combat = stats.GetComponent<PlayerCombat>();
        _controller = stats.GetComponent<PlayerController>();
        _stats.Damaged += OnDamaged;
        _stats.Died += OnDied;
        healthFill.fillAmount = stats.Health / stats.MaxHealth;
        forceFill.fillAmount = stats.Force / stats.MaxForce;
    }

    void OnDestroy() => Unbind();

    void Unbind()
    {
        if (_stats == null) return;
        _stats.Damaged -= OnDamaged;
        _stats.Died -= OnDied;
        _stats = null;
    }

    void OnDamaged(DamageInfo _) => SetAlpha(damageVignette, 1f);
    void OnDied() => SetAlpha(damageVignette, 1f);

    void Update()
    {
        if (_stats == null) return;
        float dt = Time.deltaTime;

        healthFill.fillAmount = Mathf.MoveTowards(healthFill.fillAmount, _stats.Health / _stats.MaxHealth, fillSpeed * dt);
        forceFill.fillAmount = Mathf.MoveTowards(forceFill.fillAmount, _stats.Force / _stats.MaxForce, fillSpeed * dt);
        // Round health up so a sliver of life never reads as zero.
        if (Changed(ref _health, Mathf.CeilToInt(_stats.Health))) healthText.SetText("{0}", _health);
        if (Changed(ref _force, Mathf.FloorToInt(_stats.Force))) forceText.SetText("{0}", _force);

        GameManager game = GameManager.Instance;
        bool chipsChanged = Changed(ref _chips, game.MemoryChips);
        chipsChanged |= Changed(ref _required, game.MemoryChipsRequired);
        if (chipsChanged)
        {
            if (_required > 0) chipText.SetText("{0}/{1}", _chips, _required);
            else chipText.SetText("{0}", _chips);
        }
        if (Changed(ref _orbs, game.ForceOrbs)) orbText.SetText("{0}", _orbs);

        if (Changed(ref _enemies, game.EnemiesRemaining))
        {
            enemyText.gameObject.SetActive(_enemies > 0 || game.EnemiesDefeated > 0);
            if (_enemies > 0) enemyText.SetText("ENEMIES {0}", _enemies);
            else enemyText.SetText("AREA CLEAR");
        }
        if (_boss != null)
        {
            bossGroup.SetActive(_boss.FightStarted);
            bossFill.fillAmount = Mathf.MoveTowards(bossFill.fillAmount, _boss.Health01, dt);
        }

        blasterIcon.gameObject.SetActive(game.BlasterUnlocked);
        saberIcon.color = _combat.BlasterEquipped ? inactiveWeapon : Color.white;
        blasterIcon.color = _combat.BlasterEquipped ? Color.white : inactiveWeapon;

        bool boosted = _combat.BoostRemaining > 0f;
        boostGroup.SetActive(boosted);
        if (boosted)
        {
            boostFill.fillAmount = _combat.BoostRemaining / _combat.BoostDuration;
            if (Changed(ref _boost, Mathf.CeilToInt(_combat.BoostRemaining))) boostText.SetText("SABER BOOST {0}s", _boost);
        }

        float glow = LowHealthGlow();
        float damageGoal = _stats.IsDead ? 1f : glow;
        SetAlpha(lowHealthTint, Mathf.MoveTowards(lowHealthTint.color.a, glow * tintStrength, dt));
        SetAlpha(damageVignette, Mathf.MoveTowards(damageVignette.color.a, damageGoal, 2f * dt));
        SetAlpha(healVignette, Mathf.MoveTowards(healVignette.color.a, _controller.IsHealing ? 0.8f : 0f, 3f * dt));
    }

    /// <summary>Red that deepens and beats faster as health runs out.</summary>
    float LowHealthGlow()
    {
        float ratio = _stats.Health / _stats.MaxHealth;
        if (ratio > lowHealth)
        {
            _beat = -1;
            return 0f;
        }
        float danger = 1f - ratio / lowHealth;
        _pulse += Time.deltaTime * Mathf.Lerp(3f, 8f, danger);
        // One heartbeat per pulse, as the red peaks.
        bool wasLow = _beat >= 0;
        if (Changed(ref _beat, Mathf.FloorToInt(_pulse / (2f * Mathf.PI) + 0.75f)) && wasLow && !_stats.IsDead) Sfx.Play(SoundId.LowHealthHeartbeat);
        return Mathf.Clamp01(Mathf.Lerp(lowHealthMin, lowHealthMax, danger) + 0.15f * Mathf.Sin(_pulse));
    }

    static bool Changed(ref int shown, int value)
    {
        if (shown == value) return false;
        shown = value;
        return true;
    }

    static void SetAlpha(Graphic g, float alpha)
    {
        Color c = g.color;
        c.a = alpha;
        g.color = c;
    }
}
