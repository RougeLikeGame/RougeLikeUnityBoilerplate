using System.Collections;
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
