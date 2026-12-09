using System.Collections;
using UnityEngine;

public class SlownessEnemy : ShadowBoundEnemy
{
    [SerializeField] PlayerStats player;
    [SerializeField] PlayerMovement playerMove;
    [SerializeField] SpriteRenderer sprite;
    [Tooltip("the player's speed is multiplied by this while the curse is on (0.75 = 25% slower)")]
    [SerializeField] float movementPunish = 0.75f;
    [SerializeField] SpriteRenderer deathSprite;

    //the curse is now on only while this is active (in the room you're in), so it can be
    //spawned in rooms instead of always sitting on the player. several of them stack.
    private bool started;
    private bool cursing;
    private bool dying;

    private IEnumerator deathAnimation(float duration)
    {
        if (deathSprite == null) { Destroy(gameObject); yield break; }
        float elapsedTime = 0f;
        Color originalColor = deathSprite.color;

        while (elapsedTime < duration / 2)
        {
            float t = elapsedTime / (duration / 2);
            deathSprite.color = new Color(originalColor.r, originalColor.g, originalColor.b, t);
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        while (elapsedTime < duration && elapsedTime > duration / 2)
        {
            float t = (elapsedTime - duration / 2) / (duration / 2);
            deathSprite.color = new Color(originalColor.r, originalColor.g, originalColor.b, 1 - t);
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        GameObject.Destroy(this.gameObject);
    }

    void Awake()
    {
        //a curse sitting inside the player prefab would curse you all game, so switch it off
        if (GetComponentInParent<PlayerStats>() != null)
        {
            Debug.LogWarning($"{name} is inside the player. delete it from the player prefab, curses go in rooms.", this);
            gameObject.SetActive(false);
            return;
        }
        //spawned from a prefab: find the player ourselves
        if (player == null) player = FindFirstObjectByType<PlayerStats>();
        if (playerMove == null && player != null) playerMove = player.GetComponent<PlayerMovement>();
    }

    void Start()
    {
        started = true; //after every awake, so the player's own speed setup is done first
        ApplyCurse();
    }

    void OnEnable() { if (started) ApplyCurse(); } //came back into its room
    void OnDisable() { LiftCurse(); } //left its room, or it was removed

    //Update is called once per frame
    void Update()
    {
        FollowPlayer(player, dying); //drift after the player
        if (player == null || sprite == null || dying) return;
        if (player.CurrentPerception.name == Perception.LevelName.Unseen)
        {
            sprite.color = new Color(1f, 1f, 1f, 0.0f);
        }
        else
        {
            sprite.color = new Color(1f, 1f, 1f, player.CurrentPerception.value);
        }
    }

    private void ApplyCurse()
    {
        if (cursing || dying || playerMove == null) return;
        playerMove.speedMultiplier *= movementPunish;
        cursing = true;
    }

    private void LiftCurse()
    {
        if (!cursing) return;
        if (playerMove != null && movementPunish > 0f) playerMove.speedMultiplier /= movementPunish;
        cursing = false;
    }

    public override bool IsCleansed => dying;

    public override void Die()
    {
        if (dying) return;
        LiftCurse();
        dying = true;
        if (sprite != null) sprite.enabled = false;
        StartCoroutine(deathAnimation(0.5f));
    }
}















/*using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class SlownessEnemy : ShadowBoundEnemy
{
    [SerializeField] PlayerStats player;
    [SerializeField] PlayerMovement playerMove;
    [SerializeField] SpriteRenderer sprite;
    [SerializeField] float movementPunish = 0.75f;
    [SerializeField] SpriteRenderer deathSprite;

    private float originalSpeedMultiplier;
    // Start is called once before the first execution of Update after the MonoBehaviour is created

    private IEnumerator deathAnimation(float duration) 
    { 
        float elapsedTime = 0f;
        Color originalColor = deathSprite.color;
      
        while (elapsedTime < duration/2)
        {
            float t = elapsedTime / (duration/2);
            deathSprite.color = new Color(originalColor.r, originalColor.g, originalColor.b, t);
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        while (elapsedTime < duration && elapsedTime > duration/2)
        {
            float t = (elapsedTime - duration/2) / (duration/2);
            deathSprite.color = new Color(originalColor.r, originalColor.g, originalColor.b, 1-t);
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        GameObject.Destroy(this.gameObject);
    }
    void Start()
    {
        originalSpeedMultiplier = playerMove.speedMultiplier;
        playerMove.speedMultiplier *= movementPunish; 
    }

    // Update is called once per frame
    void Update()
    {
        if(player.CurrentPerception.name == Perception.LevelName.Unseen) 
        {
            sprite.color = new Color(1f, 1f, 1f, 0.0f);
        }
        else
        {
            sprite.color = new Color(1f, 1f, 1f, player.CurrentPerception.value);
        }
    }

    public override void Die() 
    {
        playerMove.speedMultiplier = originalSpeedMultiplier;
        StartCoroutine(deathAnimation(0.5f));

    }
}
*/