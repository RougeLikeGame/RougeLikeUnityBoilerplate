using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
public class PlayerAbilities : MonoBehaviour
{
    [SerializeField] Ability[] abilities;
    public float mana = 100f;
    float maxMana = 100f;
    float soulFrequency = 10f;
    [SerializeField] InputActionAsset inputActions;
    InputAction ability1Action, ability2Action;
    public PlayerStats stats;

    public PlayerMovement move;
    [SerializeField] Image manaBar;

    [SerializeField] float comboDuration = 10f;


    void Start()
    {
        if (inputActions != null) //null check
        {
            ability1Action = inputActions.FindAction("Ability 1");
            ability2Action = inputActions.FindAction("Ability 2");
            inputActions.Enable();
        }
        stats = GetComponent<PlayerStats>();
        move = GetComponent<PlayerMovement>();
    }

    void Update()
    {
        mana += soulFrequency * Time.deltaTime;
        mana = Mathf.Clamp(mana, 0, maxMana);

        //only cast if that slot has an ability in it
        if (ability1Action != null && ability1Action.triggered && abilities.Length > 0 && abilities[0] != null)
        {
            if (mana >= abilities[0].manaCost)
            {
                abilities[0].StartCoroutine(abilities[0].SkillCheck(comboDuration, this));
                //mana -= abilities[0].manaCost;
            }
        }
        if (ability2Action != null && ability2Action.triggered && abilities.Length > 1 && abilities[1] != null)
        {
            if (mana >= abilities[1].manaCost)
            {
                abilities[1].StartCoroutine(abilities[1].SkillCheck(comboDuration, this));
                //mana -= abilities[1].manaCost;
            }
        }
        if (manaBar != null) manaBar.fillAmount = mana / maxMana;
    }
}




















/*using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
public class PlayerAbilities : MonoBehaviour
{
    [SerializeField] Ability[] abilities;
    public float mana = 100f;
    float maxMana = 100f;
    float soulFrequency = 10f;
    [SerializeField] InputActionAsset inputActions;
    InputAction ability1Action, ability2Action;
    public PlayerStats stats;

    public PlayerMovement move;
    [SerializeField] Image manaBar;

    [SerializeField]float comboDuration = 10f;
   

    void Start()
    {
        ability1Action = inputActions.FindAction("Ability 1");
        ability2Action = inputActions.FindAction("Ability 2");
        inputActions.Enable();
        stats = GetComponent<PlayerStats>();
        move = GetComponent<PlayerMovement>();
    }

    void Update()
    {
        mana += soulFrequency * Time.deltaTime;
        mana = Mathf.Clamp(mana, 0, maxMana);

        if(ability1Action.triggered && abilities[0]!= null)
        {
            if (mana >= abilities[0].manaCost)
            {
                abilities[0].StartCoroutine(abilities[0].SkillCheck(comboDuration, this));
                //mana -= abilities[0].manaCost;
            }
        }
        if(ability2Action.triggered && abilities[1]!= null)
        {
            if (mana >= abilities[1].manaCost)
            {
                abilities[1].StartCoroutine(abilities[1].SkillCheck(comboDuration, this));
                //mana -= abilities[1].manaCost;
            }
        }
        manaBar.fillAmount = mana / maxMana;
    }
}
*/