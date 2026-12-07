using System;
using System.Collections.Generic;
using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    [SerializeField] private float maxHealth = 3f;

    public float MaxHealth => maxHealth;
    public float CurrentHealth { get; private set; }
    public bool IsDead { get; private set; }

    //Set by the enemy when it can't be hit
    public bool Invulnerable { get; set; }

    //true if the player calmed it instead of killing it
    public bool WasCalmed { get; private set; }
    //what hit it last (ethan's: the player, a trap, or null)
    public GameObject LastDamageSource { get; private set; }

    public event Action<float, GameObject> OnHurt;   //damage taken, what hit it (ethan's)
    public event Action OnDied;   //also called when it's calmed, so spawners and doors count it as gone
    public event Action OnCalmed; //called right before ondied when it was calmed

    //Every living enemy, so debug tools (and later, room-clear checks) can find them.
    private static readonly List<EnemyHealth> all = new List<EnemyHealth>();
    public static IReadOnlyList<EnemyHealth> All => all;

    private void Awake()
    {
        CurrentHealth = maxHealth;
    }

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    //kills the enemy even if it's hidden (used when the boss is won, to calm the room)
    public void ForceKill()
    {
        if (IsDead) return;
        Invulnerable = false;
        LastDamageSource = null;
        CurrentHealth = 0f;
        IsDead = true;
        OnDied?.Invoke();
    }

    //the peaceful way out. it leaves the fight without being hurt
    public void Calm()
    {
        if (IsDead) return;
        WasCalmed = true;
        IsDead = true;
        OnCalmed?.Invoke();
        OnDied?.Invoke();
    }

    //old version with no source, so older scripts still work
    public bool TakeDamage(float amount) => TakeDamage(amount, null);

    //Returns true if the hit actually landed
    public bool TakeDamage(float amount, GameObject src)
    {
        if (IsDead || Invulnerable || amount <= 0f) return false;

        LastDamageSource = src;
        CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
        OnHurt?.Invoke(amount, src);

        if (CurrentHealth <= 0f)
        {
            IsDead = true;
            OnDied?.Invoke();
        }
        return true;
    }
}























/*using System;
using System.Collections.Generic;
using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    [SerializeField] private float maxHealth = 3f;

    public float MaxHealth => maxHealth;
    public float CurrentHealth { get; private set; }
    public bool IsDead { get; private set; }

    //Set by the enemy when it can't be hit 
    public bool Invulnerable { get; set; }

    public event Action<float,GameObject> OnHurt;   // damage taken
    public event Action OnDied;

    //Every living enemy, so debug tools (and later, room-clear checks) can find them.
    private static readonly List<EnemyHealth> all = new List<EnemyHealth>();
    public static IReadOnlyList<EnemyHealth> All => all;

    private void Awake()
    {
        CurrentHealth = maxHealth;
    }

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    //kills the enemy even if it's hidden (used when the boss is won, to calm the room)
    public void ForceKill()
    {
        if (IsDead) return;
        Invulnerable = false;
        CurrentHealth = 0f;
        IsDead = true;
        OnDied?.Invoke();
    }

    //Returns true if the hit actually landed
    public bool TakeDamage(float amount, GameObject src)
    {
        if (IsDead || Invulnerable || amount <= 0f) return false;

        CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
        OnHurt?.Invoke(amount,src);

        if (CurrentHealth <= 0f)
        {
            IsDead = true;
            OnDied?.Invoke();
        }
        return true;
    }

}
*/