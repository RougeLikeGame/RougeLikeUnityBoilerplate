using UnityEngine;

//a heart that heals the player when they walk over it.
//needs a collider2d set to is trigger on the same object
public class HealthPickup : MonoBehaviour
{
    [Tooltip("how much it heals (1 = one heart)")]
    [SerializeField] private float healAmount = 1f;
    [Tooltip("if on, it stays on the ground when the player is already at full health")]
    [SerializeField] private bool leaveIfFull = true;
    [Tooltip("seconds before it can be picked up, so it doesn't vanish the same frame it drops")]
    [SerializeField] private float pickupDelay = 0.3f;

    [Header("look")]
    [Tooltip("the sprite to bob up and down. leave empty to skip the bob")]
    [SerializeField] private Transform visual;
    [SerializeField] private float bobHeight = 0.08f;
    [SerializeField] private float bobSpeed = 3f;

    [Header("sound")]
    [Tooltip("played at the pickup spot, so it still plays after this is destroyed")]
    [SerializeField] private AudioClip pickupClip;
    [SerializeField] private float volume = 0.8f;

    private float timer;
    private Vector3 visualStart;

    private void Awake()
    {
        if (visual != null) visualStart = visual.localPosition;
    }

    private void Update()
    {
        timer += Time.deltaTime;
        if (visual != null)
            visual.localPosition = visualStart + Vector3.up * (Mathf.Sin(timer * bobSpeed) * bobHeight);
    }

    //enter covers walking onto it, stay covers standing on it when the delay ends or after taking damage
    private void OnTriggerEnter2D(Collider2D other) => TryPickup(other);
    private void OnTriggerStay2D(Collider2D other) => TryPickup(other);

    private void TryPickup(Collider2D other)
    {
        if (timer < pickupDelay) return;

        PlayerStats stats = other.GetComponentInParent<PlayerStats>();
        if (stats == null || stats.IsDead) return;
        if (leaveIfFull && stats.CurrentHealth >= stats.MaxHealth) return;

        stats.Heal(healAmount);
        if (pickupClip != null) AudioSource.PlayClipAtPoint(pickupClip, transform.position, volume);
        Destroy(gameObject);
    }
}