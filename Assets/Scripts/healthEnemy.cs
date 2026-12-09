using System.Collections;
using UnityEngine;

public class healthEnemy : ShadowBoundEnemy
{
    [SerializeField] PlayerStats player;
    [SerializeField] SpriteRenderer sprite;
    [SerializeField] SpriteRenderer deathSprite;
    [Tooltip("part of the player's max health taken while the curse is on (0.2 = 20%). rounded to half hearts")]
    [SerializeField, Range(0.0f, 1.0f)] float healthPenalty = 0.2f;

    //the curse is now on only while this is active (in the room you're in), and it gives back
    //exactly what it took, so several of them stack.
    private bool started;
    private float taken;
    private bool dying;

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
    }

    void Start()
    {
        started = true;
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
        if (taken > 0f || dying || player == null) return;
        taken = Mathf.Max(0.5f, Mathf.Round(player.MaxHealth * healthPenalty * 2f) / 2f);
        player.SetMaxHealth(player.MaxHealth - taken);
    }

    private void LiftCurse()
    {
        if (taken <= 0f) return;
        if (player != null) player.SetMaxHealth(player.MaxHealth + taken);
        taken = 0f;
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
}








/*using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class healthEnemy : ShadowBoundEnemy
{
    [SerializeField] PlayerStats player;
    [SerializeField] SpriteRenderer sprite;
    [SerializeField] SpriteRenderer deathSprite;
    [SerializeField, Range(0.0f, 100.0f)] float healthPenalty = 0.2f;

    private float origHealth;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        origHealth = player.MaxHealth;
        player.SetMaxHealth(origHealth - origHealth * healthPenalty);
    }

    // Update is called once per frame
    void Update()
    {

        if (player.CurrentPerception.name == Perception.LevelName.Unseen)
        {
            sprite.color = new Color(1f, 1f, 1f, 0.0f);
        }
        else
        {
            sprite.color = new Color(1f, 1f, 1f, player.CurrentPerception.value);
        }
        Keyboard kb = Keyboard.current;
        if (kb == null) return;
        if (kb.fKey.wasPressedThisFrame)
        {
            Die();
        }

    }

    public override void Die()
    {
        player.SetMaxHealth(origHealth);
        StartCoroutine(deathAnimation(0.5f));
    }

    private IEnumerator deathAnimation(float duration)
    {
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
}
*/