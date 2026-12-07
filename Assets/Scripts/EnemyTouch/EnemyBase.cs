using System;
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public abstract class EnemyBase : MonoBehaviour
{
    [Header("References (drag these in)")]
    [SerializeField] protected PlayerStats playerStats;
    [SerializeField] protected Transform player;
    [SerializeField] protected EnemyHealth health;
    [Tooltip("The enemy's main collider. Turned off while it can't be touched (underground, in the sky, dead).")]
    [SerializeField] protected Collider2D bodyCollider;
    [Tooltip("The SpriteRenderer showing the enemy art (used for flashes and blinking).")]
    [SerializeField] protected SpriteRenderer bodyRenderer;
    [Tooltip("Optional: the room's A* grid, so ground enemies walk around obstacles. The spawner fills this in for spawned enemies.")]
    [SerializeField] protected PathGrid pathGrid;

    [Tooltip("ethan's: adds up light for the room. leave empty and it finds one, or with none the light is given right away")]
    [SerializeField] protected GameManager gameManager;

    [Header("Shared")]
    [SerializeField] protected float contactDamage = 1f;
    [Tooltip("Rough radius of the enemy's body, used for touch and attack hits.")]
    [SerializeField] protected float bodyRadius = 0.4f;
    [Tooltip("Rough radius of the player, to hit checks.")]
    [SerializeField] protected float playerRadius = 0.3f;
    [Tooltip("No attack warning is ever shorter than this (fairness).")]
    [SerializeField] protected float minTelegraphTime = 0.6f;
    [Tooltip("Seconds after death before the enemy is removed. 0 = keep the body.")]
    [SerializeField] protected float destroyAfterDeath = 2f;
    [Tooltip("Flash colour when the player parries this enemy.")]
    [SerializeField] protected Color parriedFlashColor = new Color(1f, 0.85f, 0.3f);
    private PlayerParry parry;
    [SerializeField] protected Color hurtFlashColor = new Color(1f, 1f, 1f);
    [SerializeField] protected Color windupColor = new Color(1f, 0.35f, 0.25f);

    [Header("Stun and calm")]
    [Tooltip("ethan's: how long a parried enemy stays stunned (it can be calmed while stunned)")]
    [SerializeField] protected float stunDuration = 1.5f;
    [Tooltip("the stunned enemy pulses this colour so the player knows they can calm it")]
    [SerializeField] protected Color stunnedColor = new Color(0.6f, 0.85f, 1f);
    [Tooltip("seconds a calmed enemy takes to fade away")]
    [SerializeField] protected float calmFadeTime = 1f;
    [SerializeField] protected Color calmedColor = new Color(1f, 0.9f, 0.55f);

    [Header("Player's light changes enemies")]
    [Tooltip("low light = enemies are faster, hit harder and attack sooner. high light = the opposite. half light = normal")]
    [SerializeField] protected bool scaleWithLight = true;
    [Tooltip("how much faster/slower they move at empty/full light (0.25 = 25%)")]
    [SerializeField, Range(0f, 1f)] protected float lightSpeedChange = 0.25f;
    [Tooltip("how much faster/slower their timers run (wind-ups, cooldowns) at empty/full light")]
    [SerializeField, Range(0f, 0.5f)] protected float lightTimingChange = 0.2f;
    [Tooltip("how much more/less damage they do at empty/full light (0.5 = 1 becomes 1.5 or 0.5)")]
    [SerializeField, Range(0f, 1f)] protected float lightDamageChange = 0.5f;
    [Tooltip("tint when the player's light is low (hungry) and high (calm), so players can see the change")]
    [SerializeField] protected Color hungryTint = new Color(1f, 0.55f, 0.5f);
    [SerializeField] protected Color calmTint = new Color(0.8f, 0.9f, 1f);
    [SerializeField, Range(0f, 1f)] protected float lightTintAmount = 0.35f;

    public abstract string AnimKey { get; }
    // all animation names this enemy uses (for the animator's "fill animation names" menu).
    public abstract string[] AnimationKeys { get; }
    public float StateProgress01 => stateDuration > 0f ? Mathf.Clamp01(1f - stateTimer / stateDuration) : 1f;
    public Vector2 Facing { get; protected set; } = Vector2.right;
    public bool FacingLocked { get; protected set; }
    public bool IsDead { get; private set; }

    [SerializeField] public bool IsStunned = false;
    //true while the player is calming it, so the stun doesn't run out halfway
    public bool StunHeld { get; set; }
    //enemycalm checks this so it can't calm things that are underground or in the sky
    public bool CanBeCalmed => IsStunned && !IsDead && (health == null || !health.Invulnerable);
    protected GameObject lastDamageSource;
    private Coroutine stunRoutine;
    private float calmTimer = -1f;

    public event Action<string> OnStateChanged;

    //for enemycalm, since spawned enemies get the player from the spawner
    public Transform Target => player;
    public PlayerStats TargetStats => playerStats;

    protected Rigidbody2D rb;
    protected float stateTimer;
    protected float stateDuration;
    protected bool playerDead;
    // set true during a wind-up to make the enemy blink.
    protected bool blink;
    // alpha of the body sprite (for fading in/out).
    protected float bodyAlpha = 1f;

    private Color flashColor;
    private float flashTimer;
    private const float FlashDuration = 0.15f;

    protected abstract string StateName { get; }
    // true = normal physics (bumps into walls). false = kinematic (ignores walls: burrowing, flying).
    protected virtual bool UsesPhysicsMovement => true;

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = UsesPhysicsMovement ? RigidbodyType2D.Dynamic : RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
    }

    // checked in start (not awake) so a spawner has time to call settarget first.
    protected virtual void Start()
    {
        if (playerStats == null || player == null)
            Debug.LogError($"{GetType().Name} on '{name}': drag in Player Stats and Player (or spawn it with an EnemySpawner).", this);
        if (health == null)
            Debug.LogWarning($"{GetType().Name} on '{name}': no EnemyHealth assigned, so it can't be hurt.", this);
    }

    // gives a spawned enemy its targets. prefabs can't store references to objects in a scene,
    // so enemyspawner calls this right after creating the enemy.
    public void SetTarget(PlayerStats stats, Transform playerTransform, PathGrid grid = null)
    {
        if (playerStats != null && isActiveAndEnabled) playerStats.OnDied -= HandlePlayerDied;
        playerStats = stats;
        player = playerTransform;
        if (grid != null) pathGrid = grid;
        playerDead = playerStats != null && playerStats.IsDead;
        if (playerStats != null && isActiveAndEnabled) playerStats.OnDied += HandlePlayerDied;
    }

    protected virtual void OnEnable()
    {
        if (playerStats != null) playerStats.OnDied += HandlePlayerDied;
        if (health != null)
        {
            health.OnHurt += HandleHurt;
            health.OnDied += HandleDeath;
        }
    }

    protected virtual void OnDisable()
    {
        if (playerStats != null) playerStats.OnDied -= HandlePlayerDied;
        if (health != null)
        {
            health.OnHurt -= HandleHurt;
            health.OnDied -= HandleDeath;
        }
    }

    //1 when the player's light is empty, 0 at half, -1 when full
    public float Hunger
    {
        get
        {
            if (!scaleWithLight || playerStats == null) return 0f;
            return Mathf.Clamp(1f - 2f * playerStats.StateMeter01, -1f, 1f);
        }
    }

    protected virtual void Update()
    {
        stateTimer -= Time.deltaTime * (1f + Hunger * lightTimingChange); //hungry enemies wind up and recover faster
        UpdateColor();
    }

    protected void SetTimer(float seconds)
    {
        stateTimer = seconds;
        stateDuration = seconds;
    }

    // makes sure a warning is never shorter than mintelegraphtime.
    protected float TelegraphTime(float wanted) => Mathf.Max(minTelegraphTime, wanted);

    protected bool CanTarget => player != null && playerStats != null && !playerDead && !IsDead && !IsStunned;

    protected float DistToPlayer => player != null ? Vector2.Distance(player.position, transform.position) : 9999f;

    protected Vector2 DirToPlayer
    {
        get
        {
            if (player == null) return Vector2.zero;
            Vector2 d = (Vector2)player.position - (Vector2)transform.position;
            return d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.zero;
        }
    }

    // is the player within this distance of a point (plus the player's radius)?
    protected bool PlayerWithin(Vector2 point, float radius)
    {
        if (player == null) return false;
        return Vector2.Distance(player.position, point) <= radius + playerRadius;
    }

    // damages the player. returns true if it landed (not blocked by i-frames).
    protected bool DamagePlayer(float amount)
    {
        //low light hits harder, high light softer. rounded to half hearts and never 0
        if (amount > 0f) amount = Mathf.Max(0.5f, Mathf.Round(amount * (1f + Hunger * lightDamageChange) * 2f) / 2f);
        if (!CanTarget || playerStats.IsDead || playerStats.IsInvincible || amount <= 0f) return false;

        //the player can parry the hit
        if (parry == null) parry = playerStats.GetComponent<PlayerParry>();
        if (parry != null && parry.TryParry())
        {
            OnParried();
            return false;
        }

        playerStats.TakeDamage(amount);
        return true;
    }

    // what happens when the player parries this enemy. by default it flashes gold and staggers
    // (each enemy's normal hurt reaction, but with no damage).
    protected virtual void OnParried()
    {
        Flash(parriedFlashColor);
        OnHurt(0f);
        if (stunRoutine != null) StopCoroutine(stunRoutine);
        stunRoutine = StartCoroutine(Stun(stunDuration));
    }

    private IEnumerator Stun(float duration)
    {
        float elapsedTime = 0f;
        IsStunned = true;

        //it waits while the player is calming it
        while (elapsedTime < duration || StunHeld)
        {
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        IsStunned = false;
        stunRoutine = null;
    }

    protected void CheckContactDamage()
    {
        if (contactDamage > 0f && PlayerWithin(transform.position, bodyRadius))
            DamagePlayer(contactDamage);
    }

    protected void FacePlayer()
    {
        if (FacingLocked || player == null) return;
        Vector2 d = DirToPlayer;
        if (Mathf.Abs(d.x) > 0.05f) Facing = d;
    }

    protected void FaceDirection(Vector2 d)
    {
        if (!FacingLocked && Mathf.Abs(d.x) > 0.05f) Facing = d;
    }

    //for dynamic bodies (walker).
    protected void SetVelocity(Vector2 v)
    {
        v *= 1f + Hunger * lightSpeedChange; //hungry enemies are faster
        if (rb == null || rb.bodyType != RigidbodyType2D.Dynamic) return;
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = v;
#else
        rb.velocity = v;
#endif
    }

    //for kinematic bodies (burrower, sky diver): move ignoring walls. call from fixedupdate.
    protected void MoveKinematic(Vector2 velocity)
    {
        if (rb == null) return;
        rb.MovePosition(rb.position + velocity * Time.fixedDeltaTime);
    }

    protected void SetTouchable(bool touchable)
    {
        if (bodyCollider != null) bodyCollider.enabled = touchable;
        if (health != null) health.Invulnerable = !touchable;
    }

    protected void Flash(Color c)
    {
        flashColor = c;
        flashTimer = FlashDuration;
    }

    protected void NotifyStateChanged() => OnStateChanged?.Invoke(StateName);

    //sizes a sprite in world units, whatever size the sprite file is.
    protected static void SizeSprite(SpriteRenderer sr, float width, float height)
    {
        if (sr == null || sr.sprite == null) return;
        Vector2 size = sr.sprite.bounds.size;
        if (size.x <= 0f || size.y <= 0f) return;
        sr.transform.localScale = new Vector3(width / size.x, height / size.y, 1f);
    }

    private void UpdateColor()
    {
        if (bodyRenderer == null) return;

        //red when the player's light is low, pale blue when it's high
        float hunger = Hunger;
        Color c = Color.Lerp(Color.white, hunger > 0f ? hungryTint : calmTint, Mathf.Abs(hunger) * lightTintAmount);
        if (IsStunned && !IsDead) c = Color.Lerp(c, stunnedColor, 0.5f + 0.5f * Mathf.Sin(Time.time * 8f));
        if (blink && Mathf.FloorToInt(Time.time * 12f) % 2 == 0) c = windupColor;
        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            c = flashColor;
        }
        //a calmed enemy turns warm and fades out
        if (calmTimer >= 0f)
        {
            calmTimer += Time.deltaTime;
            float p = calmFadeTime > 0f ? Mathf.Clamp01(calmTimer / calmFadeTime) : 1f;
            c = calmedColor;
            bodyAlpha = 1f - p;
        }
        c.a = bodyAlpha;
        bodyRenderer.color = c;
    }

    private void HandleHurt(float amount, GameObject source)
    {
        if (IsDead) return;
        Flash(hurtFlashColor);
        OnHurt(amount);
        lastDamageSource = source;
    }

    private void HandleDeath()
    {
        if (IsDead) return;
        IsDead = true;
        blink = false;
        SetVelocity(Vector2.zero);
        if (bodyCollider != null) bodyCollider.enabled = false;
        GiveLight();
        if (health != null && health.WasCalmed) calmTimer = 0f;
        OnDeath();
        NotifyStateChanged();
        if (destroyAfterDeath > 0f) Destroy(gameObject, destroyAfterDeath);
    }

    //killed = -5, killed while stunned = +1, calmed = +5, traps = 0
    private void GiveLight()
    {
        GameManager.StateSource src;
        if (health != null && health.WasCalmed)
        {
            src = GameManager.StateSource.Calm;
            RunStats.Calmed++;
        }
        else if (lastDamageSource != null && lastDamageSource.GetComponentInParent<PlayerStats>() != null)
        {
            src = IsStunned ? GameManager.StateSource.Parry : GameManager.StateSource.Player;
            RunStats.Killed++;
        }
        else return; //traps, debug keys and the boss win don't change light

        if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
        if (gameManager != null) gameManager.ChangeState(src); //added up and given when the room is done
        else if (playerStats != null) playerStats.ChangeStateMeter((int)src); //no game manager: right away
    }

    private void HandlePlayerDied()
    {
        playerDead = true;
        blink = false;
        OnPlayerDied();
    }

    // called when the enemy takes damage but doesn't die.
    protected abstract void OnHurt(float amount);
    // called once when the enemy dies.
    protected abstract void OnDeath();
    // called when the player dies (stop attacking).
    protected abstract void OnPlayerDied();

    protected virtual void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 1f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, bodyRadius);
#if UNITY_EDITOR
        if (Application.isPlaying)
            UnityEditor.Handles.Label(transform.position + Vector3.up * 1.2f, StateName);
#endif
    }
}

























/*using System;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public abstract class EnemyBase : MonoBehaviour
{
    [Header("References (drag these in)")]
    [SerializeField] protected PlayerStats playerStats;
    [SerializeField] protected Transform player;
    [SerializeField] protected EnemyHealth health;
    [Tooltip("The enemy's main collider. Turned off while it can't be touched (underground, in the sky, dead).")]
    [SerializeField] protected Collider2D bodyCollider;
    [Tooltip("The SpriteRenderer showing the enemy art (used for flashes and blinking).")]
    [SerializeField] protected SpriteRenderer bodyRenderer;
    [Tooltip("Optional: the room's A* grid, so ground enemies walk around obstacles. The spawner fills this in for spawned enemies.")]
    [SerializeField] protected PathGrid pathGrid;

    [Header("Shared")]
    [SerializeField] protected float contactDamage = 1f;
    [Tooltip("Rough radius of the enemy's body, used for touch and attack hits.")]
    [SerializeField] protected float bodyRadius = 0.4f;
    [Tooltip("Rough radius of the player,  to hit checks.")]
    [SerializeField] protected float playerRadius = 0.3f;
    [Tooltip("No attack warning is ever shorter than this (fairness).")]
    [SerializeField] protected float minTelegraphTime = 0.6f;
    [Tooltip("Seconds after death before the enemy is removed. 0 = keep the body.")]
    [SerializeField] protected float destroyAfterDeath = 2f;
    [SerializeField] protected Color hurtFlashColor = new Color(1f, 1f, 1f);
    [SerializeField] protected Color windupColor = new Color(1f, 0.35f, 0.25f);

    public abstract string AnimKey { get; }
    //All animation names this enemy uses (for the animator's "Fill Animation Names" menu)
    public abstract string[] AnimationKeys { get; }
    public float StateProgress01 => stateDuration > 0f ? Mathf.Clamp01(1f - stateTimer / stateDuration) : 1f;
    public Vector2 Facing { get; protected set; } = Vector2.right;
    public bool FacingLocked { get; protected set; }
    public bool IsDead { get; private set; }

    public event Action<string> OnStateChanged;
    protected Rigidbody2D rb;
    protected float stateTimer;
    protected float stateDuration;
    protected bool playerDead;
    //Set true during a wind-up to make the enemy blink
    protected bool blink;
    //Alpha of the body sprite (for fading in/out)
    protected float bodyAlpha = 1f;

    private Color flashColor;
    private float flashTimer;
    private const float FlashDuration = 0.15f;

    protected abstract string StateName { get; }
    //True = normal physics (bumps into walls). False = kinematic (ignores walls: burrowing, flying)
    protected virtual bool UsesPhysicsMovement => true;

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = UsesPhysicsMovement ? RigidbodyType2D.Dynamic : RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
    }

    //Checked in Start (not Awake) so a spawner has time to call SetTarget first
    protected virtual void Start()
    {
        if (playerStats == null || player == null)
            Debug.LogError($"{GetType().Name} on '{name}': drag in Player Stats and Player (or spawn it with an EnemySpawner).", this);
        if (health == null)
            Debug.LogWarning($"{GetType().Name} on '{name}': no EnemyHealth assigned, so it can't be hurt.", this);
    }

    //Gives a spawned enemy its targets. Prefabs can't store references to objects in a scene,
    //so EnemySpawner calls this right after creating the enemy.
    public void SetTarget(PlayerStats stats, Transform playerTransform, PathGrid grid = null)
    {
        if (playerStats != null && isActiveAndEnabled) playerStats.OnDied -= HandlePlayerDied;
        playerStats = stats;
        player = playerTransform;
        if (grid != null) pathGrid = grid;
        playerDead = playerStats != null && playerStats.IsDead;
        if (playerStats != null && isActiveAndEnabled) playerStats.OnDied += HandlePlayerDied;
    }

    protected virtual void OnEnable()
    {
        if (playerStats != null) playerStats.OnDied += HandlePlayerDied;
        if (health != null)
        {
            health.OnHurt += HandleHurt;
            health.OnDied += HandleDeath;
        }
    }

    protected virtual void OnDisable()
    {
        if (playerStats != null) playerStats.OnDied -= HandlePlayerDied;
        if (health != null)
        {
            health.OnHurt -= HandleHurt;
            health.OnDied -= HandleDeath;
        }
    }

    protected virtual void Update()
    {
        stateTimer -= Time.deltaTime;
        UpdateColor();
    }

    protected void SetTimer(float seconds)
    {
        stateTimer = seconds;
        stateDuration = seconds;
    }

    //Makes sure a warning is never shorter than minTelegraphTime
    protected float TelegraphTime(float wanted) => Mathf.Max(minTelegraphTime, wanted);

    protected bool CanTarget => player != null && playerStats != null && !playerDead && !IsDead;

    protected float DistToPlayer => player != null ? Vector2.Distance(player.position, transform.position) : 9999f;

    protected Vector2 DirToPlayer
    {
        get
        {
            if (player == null) return Vector2.zero;
            Vector2 d = (Vector2)player.position - (Vector2)transform.position;
            return d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.zero;
        }
    }

    //is the player within this distance of a point
    protected bool PlayerWithin(Vector2 point, float radius)
    {
        if (player == null) return false;
        return Vector2.Distance(player.position, point) <= radius + playerRadius;
    }

    //Damages the player. Returns true if it landed (not blocked by i-frames)
    protected bool DamagePlayer(float amount)
    {
        if (!CanTarget || playerStats.IsDead || playerStats.IsInvincible || amount <= 0f) return false;
        playerStats.TakeDamage(amount);
        return true;
    }

    protected void CheckContactDamage()
    {
        if (contactDamage > 0f && PlayerWithin(transform.position, bodyRadius))
            DamagePlayer(contactDamage);
    }

    protected void FacePlayer()
    {
        if (FacingLocked || player == null) return;
        Vector2 d = DirToPlayer;
        if (Mathf.Abs(d.x) > 0.05f) Facing = d;
    }

    protected void FaceDirection(Vector2 d)
    {
        if (!FacingLocked && Mathf.Abs(d.x) > 0.05f) Facing = d;
    }

    //For Dynamic bodies (Walker)
    protected void SetVelocity(Vector2 v)
    {
        if (rb == null || rb.bodyType != RigidbodyType2D.Dynamic) return;
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = v;
#else
        rb.velocity = v;
#endif
    }

    //for Kinematic bodies (Burrower, Sky Diver): move ignoring walls. Call from FixedUpdate
    protected void MoveKinematic(Vector2 velocity)
    {
        if (rb == null) return;
        rb.MovePosition(rb.position + velocity * Time.fixedDeltaTime);
    }

    protected void SetTouchable(bool touchable)
    {
        if (bodyCollider != null) bodyCollider.enabled = touchable;
        if (health != null) health.Invulnerable = !touchable;
    }

    protected void Flash(Color c)
    {
        flashColor = c;
        flashTimer = FlashDuration;
    }

    protected void NotifyStateChanged() => OnStateChanged?.Invoke(StateName);

    //sizes a sprite in world units, whatever size the sprite file is
    protected static void SizeSprite(SpriteRenderer sr, float width, float height)
    {
        if (sr == null || sr.sprite == null) return;
        Vector2 size = sr.sprite.bounds.size;
        if (size.x <= 0f || size.y <= 0f) return;
        sr.transform.localScale = new Vector3(width / size.x, height / size.y, 1f);
    }

    private void UpdateColor()
    {
        if (bodyRenderer == null) return;

        Color c = Color.white;
        if (blink && Mathf.FloorToInt(Time.time * 12f) % 2 == 0) c = windupColor;
        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            c = flashColor;
        }
        c.a = bodyAlpha;
        bodyRenderer.color = c;
    }

    private void HandleHurt(float amount)
    {
        if (IsDead) return;
        Flash(hurtFlashColor);
        OnHurt(amount);
    }

    private void HandleDeath()
    {
        if (IsDead) return;
        IsDead = true;
        blink = false;
        SetVelocity(Vector2.zero);
        if (bodyCollider != null) bodyCollider.enabled = false;
        OnDeath();
        NotifyStateChanged();
        if (destroyAfterDeath > 0f) Destroy(gameObject, destroyAfterDeath);
    }

    private void HandlePlayerDied()
    {
        playerDead = true;
        blink = false;
        OnPlayerDied();
    }

    //Called when the enemy takes damage but doesn't die
    protected abstract void OnHurt(float amount);
    //called once when the enemy dies
    protected abstract void OnDeath();
    //Called when the player dies (stop attacking)
    protected abstract void OnPlayerDied();

    protected virtual void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 1f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, bodyRadius);
#if UNITY_EDITOR
        if (Application.isPlaying)
            UnityEditor.Handles.Label(transform.position + Vector3.up * 1.2f, StateName);
#endif
    }
}
*/





























/*using System;
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public abstract class EnemyBase : MonoBehaviour
{
    [Header("References (drag these in)")]
    [SerializeField] protected PlayerStats playerStats;
    [SerializeField] protected Transform player;
    [SerializeField] protected EnemyHealth health;
    [Tooltip("The enemy's main collider. Turned off while it can't be touched (underground, in the sky, dead).")]
    [SerializeField] protected Collider2D bodyCollider;
    [Tooltip("The SpriteRenderer showing the enemy art (used for flashes and blinking).")]
    [SerializeField] protected SpriteRenderer bodyRenderer;
    [Tooltip("Optional: the room's A* grid, so ground enemies walk around obstacles. The spawner fills this in for spawned enemies.")]
    [SerializeField] protected PathGrid pathGrid;

    [SerializeField] protected GameManager gameManager;

    [Header("Shared")]
    [SerializeField] protected float contactDamage = 1f;
    [Tooltip("Rough radius of the enemy's body, used for touch and attack hits.")]
    [SerializeField] protected float bodyRadius = 0.4f;
    [Tooltip("Rough radius of the player, to hit checks.")]
    [SerializeField] protected float playerRadius = 0.3f;
    [Tooltip("No attack warning is ever shorter than this (fairness).")]
    [SerializeField] protected float minTelegraphTime = 0.6f;
    [Tooltip("Seconds after death before the enemy is removed. 0 = keep the body.")]
    [SerializeField] protected float destroyAfterDeath = 2f;
    [Tooltip("Flash colour when the player parries this enemy.")]
    [SerializeField] protected Color parriedFlashColor = new Color(1f, 0.85f, 0.3f);
    private PlayerParry parry;
    [SerializeField] protected Color hurtFlashColor = new Color(1f, 1f, 1f);
    [SerializeField] protected Color windupColor = new Color(1f, 0.35f, 0.25f);

    [SerializeField] protected float stunDuration = 1.5f;

    // ---------------- for the animator / other scripts ----------------
    public abstract string AnimKey { get; }
    // all animation names this enemy uses (for the animator's "fill animation names" menu).
    public abstract string[] AnimationKeys { get; }
    public float StateProgress01 => stateDuration > 0f ? Mathf.Clamp01(1f - stateTimer / stateDuration) : 1f;
    public Vector2 Facing { get; protected set; } = Vector2.right;
    public bool FacingLocked { get; protected set; }
    public bool IsDead { get; private set; }

    [SerializeField] public bool IsStunned = false;
    protected GameObject lastDamageSource;

    public event Action<string> OnStateChanged;

    // ---------------- for subclasses ----------------
    protected Rigidbody2D rb;
    protected float stateTimer;
    protected float stateDuration;
    protected bool playerDead;
    // set true during a wind-up to make the enemy blink.
    protected bool blink;
    // alpha of the body sprite (for fading in/out).
    protected float bodyAlpha = 1f;

    private Color flashColor;
    private float flashTimer;
    private const float FlashDuration = 0.15f;

    protected abstract string StateName { get; }
    // true = normal physics (bumps into walls). false = kinematic (ignores walls: burrowing, flying).
    protected virtual bool UsesPhysicsMovement => true;

    // ======================================================================

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = UsesPhysicsMovement ? RigidbodyType2D.Dynamic : RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
    }

    // checked in start (not awake) so a spawner has time to call settarget first.
    protected virtual void Start()
    {
        if (playerStats == null || player == null)
            Debug.LogError($"{GetType().Name} on '{name}': drag in Player Stats and Player (or spawn it with an EnemySpawner).", this);
        if (health == null)
            Debug.LogWarning($"{GetType().Name} on '{name}': no EnemyHealth assigned, so it can't be hurt.", this);
    }

    // gives a spawned enemy its targets. prefabs can't store references to objects in a scene,
    // so enemyspawner calls this right after creating the enemy.
    public void SetTarget(PlayerStats stats, Transform playerTransform, PathGrid grid = null)
    {
        if (playerStats != null && isActiveAndEnabled) playerStats.OnDied -= HandlePlayerDied;
        playerStats = stats;
        player = playerTransform;
        if (grid != null) pathGrid = grid;
        playerDead = playerStats != null && playerStats.IsDead;
        if (playerStats != null && isActiveAndEnabled) playerStats.OnDied += HandlePlayerDied;
    }

    protected virtual void OnEnable()
    {
        if (playerStats != null) playerStats.OnDied += HandlePlayerDied;
        if (health != null)
        {
            health.OnHurt += HandleHurt;
            health.OnDied += HandleDeath;
        }
    }

    protected virtual void OnDisable()
    {
        if (playerStats != null) playerStats.OnDied -= HandlePlayerDied;
        if (health != null)
        {
            health.OnHurt -= HandleHurt;
            health.OnDied -= HandleDeath;
        }
    }

    protected virtual void Update()
    {
        stateTimer -= Time.deltaTime;
        UpdateColor();
    }

    // ---------------- helpers ----------------

    protected void SetTimer(float seconds)
    {
        stateTimer = seconds;
        stateDuration = seconds;
    }

    // makes sure a warning is never shorter than mintelegraphtime.
    protected float TelegraphTime(float wanted) => Mathf.Max(minTelegraphTime, wanted);

    protected bool CanTarget => player != null && playerStats != null && !playerDead && !IsDead && !IsStunned;

    protected float DistToPlayer => player != null ? Vector2.Distance(player.position, transform.position) : 9999f;

    protected Vector2 DirToPlayer
    {
        get
        {
            if (player == null) return Vector2.zero;
            Vector2 d = (Vector2)player.position - (Vector2)transform.position;
            return d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.zero;
        }
    }

    // is the player within this distance of a point (plus the player's radius)?
    protected bool PlayerWithin(Vector2 point, float radius)
    {
        if (player == null) return false;
        return Vector2.Distance(player.position, point) <= radius + playerRadius;
    }

    // damages the player. returns true if it landed (not blocked by i-frames).
    protected bool DamagePlayer(float amount)
    {
        if (!CanTarget || playerStats.IsDead || playerStats.IsInvincible || amount <= 0f) return false;

        //the player can parry the hit
        if (parry == null) parry = playerStats.GetComponent<PlayerParry>();
        if (parry != null && parry.TryParry())
        {
            OnParried();
            return false;
        }

        playerStats.TakeDamage(amount);
        return true;
    }

    // what happens when the player parries this enemy. by default it flashes gold and staggers
    // (each enemy's normal hurt reaction, but with no damage).
    protected virtual void OnParried()
    {
        Flash(parriedFlashColor);
        OnHurt(0f);
        StartCoroutine(Stun(stunDuration));
    }

    private IEnumerator Stun(float duration) 
    {
        float elapsedTime = 0f;
        IsStunned = true;

        while (elapsedTime < duration) 
        {
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        IsStunned = false;
    }

    protected void CheckContactDamage()
    {
        if (contactDamage > 0f && PlayerWithin(transform.position, bodyRadius))
            DamagePlayer(contactDamage);
    }

    protected void FacePlayer()
    {
        if (FacingLocked || player == null) return;
        Vector2 d = DirToPlayer;
        if (Mathf.Abs(d.x) > 0.05f) Facing = d;
    }

    protected void FaceDirection(Vector2 d)
    {
        if (!FacingLocked && Mathf.Abs(d.x) > 0.05f) Facing = d;
    }

    // for dynamic bodies (walker).
    protected void SetVelocity(Vector2 v)
    {
        if (rb == null || rb.bodyType != RigidbodyType2D.Dynamic) return;
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = v;
#else
        rb.velocity = v;
#endif
    }

    // for kinematic bodies (burrower, sky diver): move ignoring walls. call from fixedupdate.
    protected void MoveKinematic(Vector2 velocity)
    {
        if (rb == null) return;
        rb.MovePosition(rb.position + velocity * Time.fixedDeltaTime);
    }

    protected void SetTouchable(bool touchable)
    {
        if (bodyCollider != null) bodyCollider.enabled = touchable;
        if (health != null) health.Invulnerable = !touchable;
    }

    protected void Flash(Color c)
    {
        flashColor = c;
        flashTimer = FlashDuration;
    }

    protected void NotifyStateChanged() => OnStateChanged?.Invoke(StateName);

    // sizes a sprite in world units, whatever size the sprite file is.
    protected static void SizeSprite(SpriteRenderer sr, float width, float height)
    {
        if (sr == null || sr.sprite == null) return;
        Vector2 size = sr.sprite.bounds.size;
        if (size.x <= 0f || size.y <= 0f) return;
        sr.transform.localScale = new Vector3(width / size.x, height / size.y, 1f);
    }

    private void UpdateColor()
    {
        if (bodyRenderer == null) return;

        Color c = Color.white;
        if (blink && Mathf.FloorToInt(Time.time * 12f) % 2 == 0) c = windupColor;
        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            c = flashColor;
        }
        c.a = bodyAlpha;
        bodyRenderer.color = c;
    }

    private void HandleHurt(float amount, GameObject source)
    {
        if (IsDead) return;
        Flash(hurtFlashColor);
        OnHurt(amount);
        lastDamageSource = source;
    }

    private void HandleDeath()
    {
        if (IsDead) return;
        IsDead = true;
        blink = false;
        SetVelocity(Vector2.zero);
        if (bodyCollider != null) bodyCollider.enabled = false;
        if (lastDamageSource.CompareTag("Player")) 
        {
            if (IsStunned)
            {
                gameManager.ChangeState(GameManager.StateSource.Parry);
            }
            else 
            {
                gameManager.ChangeState(GameManager.StateSource.Player);
            }

        
        }else if (lastDamageSource.CompareTag("Trap"))
        {
                
                gameManager.ChangeState(GameManager.StateSource.Trap);


        }


        OnDeath();
        NotifyStateChanged();
        if (destroyAfterDeath > 0f) Destroy(gameObject, destroyAfterDeath);
    }

    private void HandlePlayerDied()
    {
        playerDead = true;
        blink = false;
        OnPlayerDied();
    }

    // called when the enemy takes damage but doesn't die.
    protected abstract void OnHurt(float amount);
    // called once when the enemy dies.
    protected abstract void OnDeath();
    // called when the player dies (stop attacking).
    protected abstract void OnPlayerDied();

    protected virtual void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 1f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, bodyRadius);
#if UNITY_EDITOR
        if (Application.isPlaying)
            UnityEditor.Handles.Label(transform.position + Vector3.up * 1.2f, StateName);
#endif
    }
}




*/

















/*using System;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public abstract class EnemyBase : MonoBehaviour
{
    [Header("References (drag these in)")]
    [SerializeField] protected PlayerStats playerStats;
    [SerializeField] protected Transform player;
    [SerializeField] protected EnemyHealth health;
    [Tooltip("The enemy's main collider. Turned off while it can't be touched (underground, in the sky, dead).")]
    [SerializeField] protected Collider2D bodyCollider;
    [Tooltip("The SpriteRenderer showing the enemy art (used for flashes and blinking).")]
    [SerializeField] protected SpriteRenderer bodyRenderer;
    [Tooltip("Optional: the room's A* grid, so ground enemies walk around obstacles. The spawner fills this in for spawned enemies.")]
    [SerializeField] protected PathGrid pathGrid;

    [Header("Shared")]
    [SerializeField] protected float contactDamage = 1f;
    [Tooltip("Rough radius of the enemy's body, used for touch and attack hits.")]
    [SerializeField] protected float bodyRadius = 0.4f;
    [Tooltip("Rough radius of the player,  to hit checks.")]
    [SerializeField] protected float playerRadius = 0.3f;
    [Tooltip("No attack warning is ever shorter than this (fairness).")]
    [SerializeField] protected float minTelegraphTime = 0.6f;
    [Tooltip("Seconds after death before the enemy is removed. 0 = keep the body.")]
    [SerializeField] protected float destroyAfterDeath = 2f;
    [SerializeField] protected Color hurtFlashColor = new Color(1f, 1f, 1f);
    [SerializeField] protected Color windupColor = new Color(1f, 0.35f, 0.25f);

    public abstract string AnimKey { get; }
    //All animation names this enemy uses (for the animator's "Fill Animation Names" menu)
    public abstract string[] AnimationKeys { get; }
    public float StateProgress01 => stateDuration > 0f ? Mathf.Clamp01(1f - stateTimer / stateDuration) : 1f;
    public Vector2 Facing { get; protected set; } = Vector2.right;
    public bool FacingLocked { get; protected set; }
    public bool IsDead { get; private set; }

    public event Action<string> OnStateChanged;
    protected Rigidbody2D rb;
    protected float stateTimer;
    protected float stateDuration;
    protected bool playerDead;
    //Set true during a wind-up to make the enemy blink
    protected bool blink;
    //Alpha of the body sprite (for fading in/out)
    protected float bodyAlpha = 1f;

    private Color flashColor;
    private float flashTimer;
    private const float FlashDuration = 0.15f;

    protected abstract string StateName { get; }
    //True = normal physics (bumps into walls). False = kinematic (ignores walls: burrowing, flying)
    protected virtual bool UsesPhysicsMovement => true;

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = UsesPhysicsMovement ? RigidbodyType2D.Dynamic : RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
    }

    //Checked in Start (not Awake) so a spawner has time to call SetTarget first
    protected virtual void Start()
    {
        if (playerStats == null || player == null)
            Debug.LogError($"{GetType().Name} on '{name}': drag in Player Stats and Player (or spawn it with an EnemySpawner).", this);
        if (health == null)
            Debug.LogWarning($"{GetType().Name} on '{name}': no EnemyHealth assigned, so it can't be hurt.", this);
    }

    //Gives a spawned enemy its targets. Prefabs can't store references to objects in a scene,
    //so EnemySpawner calls this right after creating the enemy.
    public void SetTarget(PlayerStats stats, Transform playerTransform, PathGrid grid = null)
    {
        if (playerStats != null && isActiveAndEnabled) playerStats.OnDied -= HandlePlayerDied;
        playerStats = stats;
        player = playerTransform;
        if (grid != null) pathGrid = grid;
        playerDead = playerStats != null && playerStats.IsDead;
        if (playerStats != null && isActiveAndEnabled) playerStats.OnDied += HandlePlayerDied;
    }

    protected virtual void OnEnable()
    {
        if (playerStats != null) playerStats.OnDied += HandlePlayerDied;
        if (health != null)
        {
            health.OnHurt += HandleHurt;
            health.OnDied += HandleDeath;
        }
    }

    protected virtual void OnDisable()
    {
        if (playerStats != null) playerStats.OnDied -= HandlePlayerDied;
        if (health != null)
        {
            health.OnHurt -= HandleHurt;
            health.OnDied -= HandleDeath;
        }
    }

    protected virtual void Update()
    {
        stateTimer -= Time.deltaTime;
        UpdateColor();
    }

    protected void SetTimer(float seconds)
    {
        stateTimer = seconds;
        stateDuration = seconds;
    }

    //Makes sure a warning is never shorter than minTelegraphTime
    protected float TelegraphTime(float wanted) => Mathf.Max(minTelegraphTime, wanted);

    protected bool CanTarget => player != null && playerStats != null && !playerDead && !IsDead;

    protected float DistToPlayer => player != null ? Vector2.Distance(player.position, transform.position) : 9999f;

    protected Vector2 DirToPlayer
    {
        get
        {
            if (player == null) return Vector2.zero;
            Vector2 d = (Vector2)player.position - (Vector2)transform.position;
            return d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.zero;
        }
    }

    //is the player within this distance of a point
    protected bool PlayerWithin(Vector2 point, float radius)
    {
        if (player == null) return false;
        return Vector2.Distance(player.position, point) <= radius + playerRadius;
    }

    //Damages the player. Returns true if it landed (not blocked by i-frames)
    protected bool DamagePlayer(float amount)
    {
        if (!CanTarget || playerStats.IsDead || playerStats.IsInvincible || amount <= 0f) return false;
        playerStats.TakeDamage(amount);
        return true;
    }

    protected void CheckContactDamage()
    {
        if (contactDamage > 0f && PlayerWithin(transform.position, bodyRadius))
            DamagePlayer(contactDamage);
    }

    protected void FacePlayer()
    {
        if (FacingLocked || player == null) return;
        Vector2 d = DirToPlayer;
        if (Mathf.Abs(d.x) > 0.05f) Facing = d;
    }

    protected void FaceDirection(Vector2 d)
    {
        if (!FacingLocked && Mathf.Abs(d.x) > 0.05f) Facing = d;
    }

    //For Dynamic bodies (Walker)
    protected void SetVelocity(Vector2 v)
    {
        if (rb == null || rb.bodyType != RigidbodyType2D.Dynamic) return;
#if UNITY_6000_0_OR_NEWER
        rb.linearVelocity = v;
#else
        rb.velocity = v;
#endif
    }

    //for Kinematic bodies (Burrower, Sky Diver): move ignoring walls. Call from FixedUpdate
    protected void MoveKinematic(Vector2 velocity)
    {
        if (rb == null) return;
        rb.MovePosition(rb.position + velocity * Time.fixedDeltaTime);
    }

    protected void SetTouchable(bool touchable)
    {
        if (bodyCollider != null) bodyCollider.enabled = touchable;
        if (health != null) health.Invulnerable = !touchable;
    }

    protected void Flash(Color c)
    {
        flashColor = c;
        flashTimer = FlashDuration;
    }

    protected void NotifyStateChanged() => OnStateChanged?.Invoke(StateName);

    //sizes a sprite in world units, whatever size the sprite file is
    protected static void SizeSprite(SpriteRenderer sr, float width, float height)
    {
        if (sr == null || sr.sprite == null) return;
        Vector2 size = sr.sprite.bounds.size;
        if (size.x <= 0f || size.y <= 0f) return;
        sr.transform.localScale = new Vector3(width / size.x, height / size.y, 1f);
    }

    private void UpdateColor()
    {
        if (bodyRenderer == null) return;

        Color c = Color.white;
        if (blink && Mathf.FloorToInt(Time.time * 12f) % 2 == 0) c = windupColor;
        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            c = flashColor;
        }
        c.a = bodyAlpha;
        bodyRenderer.color = c;
    }

    private void HandleHurt(float amount)
    {
        if (IsDead) return;
        Flash(hurtFlashColor);
        OnHurt(amount);
    }

    private void HandleDeath()
    {
        if (IsDead) return;
        IsDead = true;
        blink = false;
        SetVelocity(Vector2.zero);
        if (bodyCollider != null) bodyCollider.enabled = false;
        OnDeath();
        NotifyStateChanged();
        if (destroyAfterDeath > 0f) Destroy(gameObject, destroyAfterDeath);
    }

    private void HandlePlayerDied()
    {
        playerDead = true;
        blink = false;
        OnPlayerDied();
    }

    //Called when the enemy takes damage but doesn't die
    protected abstract void OnHurt(float amount);
    //called once when the enemy dies
    protected abstract void OnDeath();
    //Called when the player dies (stop attacking)
    protected abstract void OnPlayerDied();

    protected virtual void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 1f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, bodyRadius);
#if UNITY_EDITOR
        if (Application.isPlaying)
            UnityEditor.Handles.Label(transform.position + Vector3.up * 1.2f, StateName);
#endif
    }
}
*/