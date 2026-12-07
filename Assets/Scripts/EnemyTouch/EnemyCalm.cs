using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

//the peaceful way to deal with an enemy.
//parry it so it's stunned, then walk up and hold interact (e) to calm it.
//it fades into light, the room counts it as gone, and the player gets light instead of losing it.
//letting go, walking away, getting hit or the stun running out cancels it.
//put this on each enemy prefab next to the enemy script
public class EnemyCalm : MonoBehaviour
{
    [Header("References")]
    [Tooltip("the walker / burrower / sky diver script. found on this object if empty")]
    [SerializeField] private EnemyBase enemy;
    [Tooltip("found on this object if empty")]
    [SerializeField] private EnemyHealth health;
    [SerializeField] private InputActionAsset inputActions;
    [Tooltip("optional world-space text above the enemy (copy the one from the lost soul)")]
    [SerializeField] private TMP_Text prompt;
    [Tooltip("optional world-space image (image type filled, radial 360) that fills while you hold")]
    [SerializeField] private Image holdRing;

    [Header("Calm")]
    [Tooltip("how close the player has to be")]
    [SerializeField] private float calmRadius = 1.6f;
    [Tooltip("seconds to hold interact. shorter than a lost soul since the stun doesn't last long")]
    [SerializeField] private float holdTime = 0.8f;
    [Tooltip("player speed while calming (0 = can't move, 1 = normal)")]
    [SerializeField, Range(0f, 1f)] private float moveSpeedWhileCalming = 0.3f;
    [Tooltip("{0} becomes the player's interact key")]
    [SerializeField] private string promptFormat = "hold {0}  calm";

    [Header("Sound (optional)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip calmClip;
    [SerializeField] private AudioClip cancelClip;

    //only one enemy can be calmed at a time
    private static EnemyCalm active;

    private InputAction interact;
    private bool createdAction;
    private bool calming;
    private float holdTimer;
    private float promptAlpha;
    private PlayerStats stats;
    private PlayerMovement movement;
    private float savedSpeed = 1f;

    private void Awake()
    {
        if (enemy == null) enemy = GetComponent<EnemyBase>();
        if (health == null) health = GetComponent<EnemyHealth>();
        if (enemy == null || health == null) Debug.LogError("EnemyCalm: needs the enemy script and EnemyHealth.", this);

        if (inputActions != null)
            interact = inputActions.FindAction("Player/Interact", throwIfNotFound: false);
        if (interact == null)
        {
            interact = new InputAction("Interact", InputActionType.Button);
            interact.AddBinding("<Keyboard>/e");
            interact.AddBinding("<Gamepad>/buttonSouth");
            createdAction = true;
        }
        SetPromptAlpha(0f);
        SetRing(0f);
    }

    private void OnEnable() => interact?.Enable();

    private void OnDisable()
    {
        if (calming) Stop(false);
        Listen(null);
    }

    private void OnDestroy()
    {
        if (createdAction) interact?.Dispose();
    }

    private void Update()
    {
        if (enemy == null) return;
        Listen(enemy.TargetStats); //the spawner can give the target after awake

        bool blocked = PauseMenu.IsPaused || OutcomeScreen.IsShowing || BlessingChoiceUI.IsShowing;
        Transform player = enemy.Target;
        bool inRange = player != null && Vector2.Distance(player.position, transform.position) <= calmRadius;
        bool canCalm = !blocked && inRange && enemy.CanBeCalmed && stats != null && !stats.IsDead
                       && (active == null || active == this);

        float dt = Time.deltaTime;
        promptAlpha = Mathf.MoveTowards(promptAlpha, canCalm || calming ? 1f : 0f, dt * 8f);
        SetPromptAlpha(promptAlpha);
        if (canCalm && prompt != null) prompt.text = string.Format(promptFormat, KeyName());

        if (!calming)
        {
            if (canCalm && interact.WasPressedThisFrame()) Begin();
            return;
        }

        //cancel if you let go, walk away, or it stops being stunned
        if (blocked || !inRange || enemy.IsDead || !enemy.IsStunned || !interact.IsPressed())
        {
            Stop(true);
            return;
        }

        holdTimer += dt;
        SetRing(Mathf.Clamp01(holdTimer / holdTime));
        if (holdTimer >= holdTime) Finish();
    }

    private void Begin()
    {
        calming = true;
        active = this;
        holdTimer = 0f;
        enemy.StunHeld = true; //the stun waits for you
        movement = stats != null ? stats.GetComponent<PlayerMovement>() : null;
        if (movement != null)
        {
            savedSpeed = movement.speedMultiplier;
            movement.speedMultiplier = savedSpeed * moveSpeedWhileCalming;
        }
    }

    private void Stop(bool playSound)
    {
        calming = false;
        if (active == this) active = null;
        if (enemy != null) enemy.StunHeld = false;
        if (movement != null) movement.speedMultiplier = savedSpeed;
        SetRing(0f);
        if (playSound) Play(cancelClip);
    }

    private void Finish()
    {
        Stop(false);
        Play(calmClip);
        SetPromptAlpha(0f);
        health.Calm(); //enemybase gives the light, enemydeathfx plays the light effect
        enabled = false;
    }

    //getting hit cancels it, same as the lost soul
    private void HandlePlayerHit(float amount)
    {
        if (calming) Stop(true);
    }

    private void Listen(PlayerStats newStats)
    {
        if (newStats == stats) return;
        if (stats != null) stats.OnDamaged -= HandlePlayerHit;
        stats = newStats;
        if (stats != null) stats.OnDamaged += HandlePlayerHit;
    }

    private string KeyName()
    {
        string s = KeybindManager.KeyName(interact);
        return string.IsNullOrEmpty(s) ? "E" : s;
    }

    private void SetPromptAlpha(float a)
    {
        if (prompt == null) return;
        Color c = prompt.color;
        c.a = a;
        prompt.color = c;
    }

    private void SetRing(float fill)
    {
        if (holdRing == null) return;
        holdRing.fillAmount = fill;
        holdRing.enabled = fill > 0f;
    }

    private void Play(AudioClip clip)
    {
        //playclipatpoint so the sound isn't cut off when the enemy is removed
        if (clip == null) return;
        if (audioSource != null) audioSource.PlayOneShot(clip);
        else AudioSource.PlayClipAtPoint(clip, transform.position);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.6f, 0.85f, 1f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, calmRadius);
    }
}
