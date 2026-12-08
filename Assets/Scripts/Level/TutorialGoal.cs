using UnityEngine;
using TMPro;

public class TutorialGoal : MonoBehaviour
{
    public enum Goal
    {
        CalmEnemies,   //hold e on a stunned enemy
        ComfortSouls,  //hold e on a lost soul
        Parry,         //parry a hit
        BreakObjects,  //break the breakables dragged in below
        ClearSpawner,  //calm or kill everything from the spawner dragged in below
        CleanseCurses  //remove the shadow-bound curses dragged in below (ability 1)
    }

    [Header("Goal")]
    [SerializeField] private Goal goal = Goal.CalmEnemies;
    [Tooltip("how many times (not used for break objects or clear spawner)")]
    [SerializeField] private int count = 1;
    [Tooltip("for break objects")]
    [SerializeField] private Breakable[] breakables;
    [Tooltip("for clear spawner")]
    [SerializeField] private EnemySpawner spawner;
    [Tooltip("for cleanse curses: the slowness / heart enemies in the room")]
    [SerializeField] private ShadowBoundEnemy[] curses;
    [Tooltip("for parry. found automatically if empty")]
    [SerializeField] private PlayerParry parry;

    [Header("When it's done")]
    [Tooltip("walls or door blockers that get turned off")]
    [SerializeField] private GameObject[] removeWhenDone;
    [Tooltip("things that get turned on, like an arrow or the next hint")]
    [SerializeField] private GameObject[] showWhenDone;
    [SerializeField] private AudioClip doneClip;

    [Header("Text (optional)")]
    [SerializeField] private TMP_Text text;
    [Tooltip("{0} = how many done, {1} = how many needed")]
    [SerializeField] private string format = "calm an enemy  {0}/{1}";
    [SerializeField] private string doneText = "done - the way is open";
    [SerializeField] private Color doneColor = new Color(1f, 0.9f, 0.55f);

    public bool Done { get; private set; }

    private int startCalmed;
    private int startComforted;
    private int parries;

    private void Start()
    {
        //only count what happens in this scene
        startCalmed = RunStats.Calmed;
        startComforted = RunStats.Comforted;

        if (goal == Goal.Parry)
        {
            if (parry == null) parry = FindFirstObjectByType<PlayerParry>();
            if (parry != null) parry.OnParrySuccess += HandleParry;
            else Debug.LogWarning("TutorialGoal: no PlayerParry found.", this);
        }

        foreach (GameObject g in showWhenDone) if (g != null) g.SetActive(false);
        UpdateText();
    }

    private void OnDestroy()
    {
        if (parry != null) parry.OnParrySuccess -= HandleParry;
    }

    private void HandleParry() => parries++;

    private void Update()
    {
        if (Done) return;
        UpdateText();
        if (Progress() >= Needed()) Finish();
    }

    private int Progress()
    {
        switch (goal)
        {
            case Goal.CalmEnemies: return RunStats.Calmed - startCalmed;
            case Goal.ComfortSouls: return RunStats.Comforted - startComforted;
            case Goal.Parry: return parries;
            case Goal.BreakObjects:
                int broken = 0;
                foreach (Breakable b in breakables) if (b == null || b.IsBroken) broken++;
                return broken;
            case Goal.ClearSpawner: return spawner != null && spawner.Cleared ? 1 : 0;
            case Goal.CleanseCurses:
                int gone = 0;
                foreach (ShadowBoundEnemy c in curses) if (c == null || !c.gameObject.activeInHierarchy) gone++;
                return gone;
        }
        return 0;
    }

    private int Needed()
    {
        if (goal == Goal.BreakObjects) return breakables != null ? breakables.Length : 0;
        if (goal == Goal.ClearSpawner) return 1;
        if (goal == Goal.CleanseCurses) return curses != null ? curses.Length : 0;
        return Mathf.Max(1, count);
    }

    private void Finish()
    {
        Done = true;
        foreach (GameObject g in removeWhenDone) if (g != null) g.SetActive(false);
        foreach (GameObject g in showWhenDone) if (g != null) g.SetActive(true);
        if (doneClip != null) AudioSource.PlayClipAtPoint(doneClip, transform.position);
        if (text != null)
        {
            text.text = doneText;
            text.color = doneColor;
        }
    }

    private void UpdateText()
    {
        if (text == null) return;
        text.text = string.Format(format, Mathf.Min(Progress(), Needed()), Needed());
    }
}
