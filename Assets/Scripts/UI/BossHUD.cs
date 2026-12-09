using TMPro;
using UnityEngine;

public class BossHUD : MonoBehaviour
{
    [SerializeField] private ScarcityRemnant remnant;

    [Header("UI Pieces")]
    [Tooltip("the while boss HUD group and it is hidden unitll the fight starts")]
    [SerializeField] private GameObject root;
    [SerializeField] private RectTransform scarcityFill;
    [SerializeField] private UnityEngine.UI.Image scarcityFillImage; // colored by phase
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text scarcityText;
    [SerializeField] private TMP_Text phaseText;
    [SerializeField] private TMP_Text stateText;

    [Header("Text")]
    [SerializeField] private string bossName = "The Scarcity Remnant";
    [Tooltip("a short line under the bar. leave empty for none")]
    [SerializeField] private string hint = "hits feed it, kindness starves it";
    [SerializeField] private string winMessage = "Scarcity transformed into abundance.";

    [Header("Look")]
    [Tooltip("the state text (Stalking, Telegraph...) and the numbers were for testing. turn on to see them")]
    [SerializeField] private bool showDebugText = false;
    [Tooltip("bar size in pixels (width, height). 0 = leave it as it is in the prefab")]
    [SerializeField] private Vector2 barSize = new Vector2(900f, 56f);
    [Tooltip("font size for the boss name. 0 = leave it")]
    [SerializeField] private float nameFontSize = 40f;
    [Tooltip("how fast the bar slides. 0 = jump")]
    [SerializeField] private float fillSpeed = 6f;
    [Tooltip("the bar flashes this color for a moment when it changes")]
    [SerializeField] private Color changeFlashColor = Color.white;
    [SerializeField] private float flashTime = 0.15f;
    [SerializeField] private Color trackColor = new Color(0.08f, 0.06f, 0.1f, 0.9f);

    [Header("Phase Colors")]
    [SerializeField] private Color weakenedColor = new Color(0.75f, 0.65f, 0.45f); 
    [SerializeField] private Color stableColor = new Color(0.8f, 0.45f, 0.15f);
    [SerializeField] private Color ravenousColor = new Color(0.6f, 0.08f, 0.08f);
    [SerializeField] private Color transformedColor = new Color(1f, 0.85f, 0.4f);

    private float target, shown;
    private float flashTimer;
    private Color phaseColor;
    private bool won;
    private bool started;

    private void OnEnable()
    {
        if (remnant == null) remnant = FindFirstObjectByType<ScarcityRemnant>();
        if (remnant == null)
        {
            //no boss in this scene (tutorial, rooms): just stay hidden, no error
            if (root != null) root.SetActive(false);
            enabled = false;
            return;
        }
        remnant.OnEncounterStarted += Show;
        remnant.OnScarcityChanged += UpdateScarcity;
        remnant.OnPhaseChanged += UpdatePhase;
        remnant.OnStateChanged += UpdateState;
        remnant.OnTransformed += ShowWin;
        if (started) Sync();
    }

    private void OnDisable()
    {
        if (remnant == null) return;

        remnant.OnEncounterStarted -= Show;
        remnant.OnScarcityChanged -= UpdateScarcity;
        remnant.OnPhaseChanged -= UpdatePhase;
        remnant.OnStateChanged -= UpdateState;
        remnant.OnTransformed -= ShowWin;
    }

    private void Start()
    {
        if (remnant == null) return;
        started = true;

        if (nameText != null)
        {
            nameText.text = bossName;
            if (nameFontSize > 0f) nameText.fontSize = nameFontSize;
        }

        //the testing text is hidden unless you turn it on
        if (stateText != null) stateText.gameObject.SetActive(showDebugText);
        if (scarcityText != null && !showDebugText && string.IsNullOrEmpty(hint)) scarcityText.gameObject.SetActive(false);

        //a bigger bar, and a dark track behind it
        if (scarcityFill != null && scarcityFill.parent is RectTransform bar)
        {
            if (barSize.x > 0f && barSize.y > 0f) bar.sizeDelta = barSize;
            var track = bar.GetComponent<UnityEngine.UI.Image>();
            if (track != null) track.color = trackColor;
            //the fill covers the whole bar, from the left
            scarcityFill.anchorMin = Vector2.zero;
            scarcityFill.anchorMax = new Vector2(scarcityFill.anchorMax.x, 1f);
            scarcityFill.pivot = new Vector2(0f, 0.5f);
            scarcityFill.offsetMin = Vector2.zero;
            scarcityFill.offsetMax = Vector2.zero;
        }

        Sync();
        shown = target;
        if (root != null) root.SetActive(remnant.State != RemnantState.Dormant);
    }

    private void Sync()
    {
        UpdateScarcity(remnant.Scarcity, remnant.MaxScarcity);
        UpdatePhase(remnant.Phase);
        UpdateState(remnant.State);
    }

    private void Update()
    {
        float k = fillSpeed > 0f ? 1f - Mathf.Exp(-fillSpeed * Time.unscaledDeltaTime) : 1f;
        shown = Mathf.Lerp(shown, target, k);
        if (scarcityFill != null)
        {
            Vector2 a = scarcityFill.anchorMax;
            a.x = shown;
            scarcityFill.anchorMax = a;
        }

        if (flashTimer > 0f) flashTimer -= Time.unscaledDeltaTime;
        if (scarcityFillImage != null)
        {
            Color c = won ? transformedColor : phaseColor;
            scarcityFillImage.color = flashTimer > 0f ? changeFlashColor : c;
        }
    }

    private void Show()
    {
        if (root != null) root.SetActive(true);
    }

    private void UpdateScarcity(float current, float max)
    {
        float next = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        if (started && !Mathf.Approximately(next, target)) flashTimer = flashTime;
        target = next;

        if (scarcityText != null)
            scarcityText.text = showDebugText ? $"Scarcity {current:0} / {max:0}" : hint;
    }

    private void UpdatePhase(RemnantPhase phase)
    {
        Color c = stableColor;
        if (phase == RemnantPhase.Weakened) c = weakenedColor;
        else if (phase == RemnantPhase.Ravenous) c = ravenousColor;
        phaseColor = c;
        if (phaseText != null && !won)
        {
            phaseText.text = phase.ToString().ToUpper();
            phaseText.color = c;
        }
    }

    private void UpdateState(RemnantState state)
    {
        if (stateText != null && showDebugText) stateText.text = $"State: {state}";
    }

    private void ShowWin()
    {
        won = true;
        target = 0f;
        if (phaseText != null)
        {
            phaseText.text = "TRANSFORMED";
            phaseText.color = transformedColor;
        }
        if (scarcityText != null)
        {
            scarcityText.gameObject.SetActive(true);
            scarcityText.text = winMessage;
        }
    }
}






















/*using System.Data;
using TMPro;
//using UnityEditor.Search;
using UnityEngine;

public class BossHUD : MonoBehaviour
{
    [SerializeField] private ScarcityRemnant remnant;

    [Header("UI Pieces")]
    [Tooltip("the while boss HUD group and it is hidden unitll the fight starts")]
    [SerializeField] private GameObject root;
    [SerializeField] private RectTransform scarcityFill;
    [SerializeField] private UnityEngine.UI.Image scarcityFillImage; // colored by phase
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text scarcityText;
    [SerializeField] private TMP_Text phaseText;
    [SerializeField] private TMP_Text stateText;

    [Header("Text")]
    [SerializeField] private string bossName = "The first Trial the Scarcity Remnant";
    [SerializeField] private string winMessage = "Scarcity transformed ito abundance. ";

    [Header("Phase Colors")]
    [SerializeField] private Color weakenedColor = new Color(0.75f, 0, 65f, 0.45f);
    [SerializeField] private Color stableColor = new Color(0.8f, 0.45f, 0.15f);
    [SerializeField] private Color ravenousColor = new Color(0.6f, 0.08f, 0.08f);
    [SerializeField] private Color transformedColor = new Color(1f, 0.85f, 0.4f);

    private void OnEnable()
    {
        if(remnant == null)
        {
            Debug.LogError("BossHud: Drag the boss's scarcity remnant into the premant slot ");
            enabled = false;
            return;
        }
        remnant.OnEncounterStarted += Show;
        remnant.OnScarcityChanged += UpdateScarcity;
        remnant.OnPhaseChanged += UpdatePhase;
        remnant.OnStateChanged += UpdateState;
        remnant.OnTransformed += ShowWin;
    }

    private void OnDisable()
    {
        if (remnant == null) return;

        remnant.OnEncounterStarted -= Show;
        remnant.OnScarcityChanged -= UpdateScarcity;
        remnant.OnPhaseChanged -= UpdatePhase;
        remnant.OnStateChanged -= UpdateState;
        remnant.OnTransformed -= ShowWin;
    }

    private void Start()
    {
        if (remnant == null) return;

        if (nameText != null) nameText.text = bossName;

        UpdateScarcity(remnant.Scarcity, remnant.MaxScarcity);
        UpdatePhase(remnant.Phase);
        UpdateState(remnant.State);
        if (root != null) root.SetActive(remnant.State != RemnantState.Dormant);
    }

    private void Show()
    {
        if (root != null) root.SetActive(true);
    }

    private void UpdateScarcity(float current, float max)
    {
        if(scarcityFill != null)
        {
            Vector2 a = scarcityFill.anchorMax;
            a.x = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            scarcityFill.anchorMax = a;
        }
        if (scarcityText != null)
        {
            scarcityText.text = $"Scarcity {current:0} / {max:0}";
        }
    }

    private void UpdatePhase(RemnantPhase phase)
    {
        Color c = stableColor;
        if (phase == RemnantPhase.Weakened) c = weakenedColor;
        else if (phase == RemnantPhase.Ravenous) c = ravenousColor;
        if (scarcityFillImage != null) scarcityFillImage.color = c;
        if(phaseText != null)
        {
            phaseText.text = phase.ToString().ToUpper();
            phaseText.color = c;
        }
    }

    private void UpdateState(RemnantState state)
    {
        if (stateText != null) stateText.text = $"State: {state}";
    }

    private void ShowWin()
    {
        if (scarcityFillImage != null) scarcityFillImage.color = transformedColor;
        if (phaseText != null)
        {
            phaseText.text = "TRANSFORMED";
            phaseText.color = transformedColor;
        }
        if (scarcityText != null) scarcityText.text = winMessage;
    }
}
*/