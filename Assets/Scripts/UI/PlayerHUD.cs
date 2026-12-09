using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlayerHUD : MonoBehaviour
{
    [Header("Player")]
    [SerializeField] private PlayerStats stats;

    [Header("Health")]
    [SerializeField] private RectTransform healthFill;
    [SerializeField] private Image healthFillImage; //used for the hit flash
    [SerializeField] private TMP_Text healthText;

    [Header("State Meter")]
    [SerializeField] private RectTransform stateFill;
    [SerializeField] private Image stateFillImage; //colored by perception level
    [SerializeField] private TMP_Text stateText;
    [SerializeField] private RectTransform glimpsedMarker;
    [SerializeField] private RectTransform visibleMarker;

    [Header("Perception")]
    [SerializeField] private TMP_Text perceptionText;

    [Header("Text")]
    [Tooltip("{0} = current, {1} = max")]
    [SerializeField] private string healthFormat = "HEALTH  {0:0.#} / {1:0.#}";
    [Tooltip("{0} = current, {1} = max")]
    [SerializeField] private string stateFormat = "YOUR LIGHT  {0:0}";

    [Header("Bars")]
    [Tooltip("the fills always grow from the left and fill the bar behind them, whatever their anchors were")]
    [SerializeField] private bool fixFillLayout = true;
    [Tooltip("colors the bar behind each fill (its parent) so the fill stands out")]
    [SerializeField] private bool tintTrack = true;
    [SerializeField] private Color trackColor = new Color(0.12f, 0.1f, 0.15f, 0.9f);
    [Tooltip("how fast the bars slide to their new value. 0 = jump")]
    [SerializeField] private float fillSpeed = 8f;

    [Header("Colors")]
    [SerializeField] private Color healthColor = new Color(0.85f, 0.15f, 0.2f);
    [SerializeField] private Color hitFlashColor = Color.white;
    [SerializeField] private Color unseenColor = new Color(0.6f, 0.6f, 0.6f);
    [SerializeField] private Color glimpsedColor = new Color(0.75f, 0.55f, 1f);
    [SerializeField] private Color visibleColor = new Color(0.45f, 0.9f, 1f);

    private float healthTarget, healthShown;
    private float stateTarget, stateShown;
    private bool drawnOnce;

    private void OnEnable()
    {
        if (stats == null) stats = FindFirstObjectByType<PlayerStats>();
        if (stats == null)
        {
            Debug.LogError("PlayerHUD: Drag the Player's PlayerStats into the 'Stats' slot.", this);
            enabled = false;
            return;
        }

        stats.OnHealthChanged += UpdateHealth;
        stats.OnStateMeterChanged += UpdateStateMeter;
        stats.OnPerceptionChanged += UpdatePerception;
        stats.OnDied += ShowDead;
    }

    private void OnDisable()
    {
        if (stats == null) return;
        stats.OnHealthChanged -= UpdateHealth;
        stats.OnStateMeterChanged -= UpdateStateMeter;
        stats.OnPerceptionChanged -= UpdatePerception;
        stats.OnDied -= ShowDead;
    }

    private void Start()
    {
        if (stats == null) return;

        if (fixFillLayout)
        {
            FixFill(healthFill);
            FixFill(stateFill);
            FixMarker(glimpsedMarker);
            FixMarker(visibleMarker);
        }
        if (tintTrack)
        {
            TintParent(healthFill);
            TintParent(stateFill);
        }

        //it draws the starting values once
        UpdateHealth(stats.CurrentHealth, stats.MaxHealth);
        UpdateStateMeter(stats.StateMeter, stats.MaxStateMeter);
        UpdatePerception(stats.CurrentPerception);
        healthShown = healthTarget;
        stateShown = stateTarget;
        drawnOnce = true;

        //it puts the threshold marks in the right spot on the bar
        PlaceMarker(glimpsedMarker, stats.GlimpsedThreshold / stats.MaxStateMeter);
        PlaceMarker(visibleMarker, stats.VisibleThreshold / stats.MaxStateMeter);
    }

    private void Update()
    {
        if (stats == null) return;

        //slide the bars toward their values
        float k = fillSpeed > 0f ? 1f - Mathf.Exp(-fillSpeed * Time.unscaledDeltaTime) : 1f;
        healthShown = Mathf.Lerp(healthShown, healthTarget, k);
        stateShown = Mathf.Lerp(stateShown, stateTarget, k);
        SetFill(healthFill, healthFillImage, healthShown);
        SetFill(stateFill, stateFillImage, stateShown);

        //it blinks the health bar while the player is invincible after a hit
        if (healthFillImage == null) return;
        bool flashOn = stats.IsInvincible && Mathf.FloorToInt(Time.time * 10f) % 2 == 0;
        healthFillImage.color = flashOn ? hitFlashColor : healthColor;
    }

    private void UpdateHealth(float current, float max)
    {
        healthTarget = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        if (!drawnOnce) healthShown = healthTarget;
        if (healthText != null)
            healthText.text = string.Format(healthFormat, current, max);
    }

    private void UpdateStateMeter(float current, float max)
    {
        stateTarget = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        if (!drawnOnce) stateShown = stateTarget;
        if (stateText != null)
            stateText.text = string.Format(stateFormat, current, max);
    }

    private void UpdatePerception(Perception perception)
    {
        Color c = perception.name switch
        {
            Perception.LevelName.Visible => visibleColor,
            Perception.LevelName.Glimpsed => glimpsedColor,
            _ => unseenColor
        };

        if (perceptionText != null)
        {
            perceptionText.text = $"Perception: {perception.name}";
            perceptionText.color = c;
        }
        if (stateFillImage != null)
            stateFillImage.color = c;
    }

    private void ShowDead()
    {
        if (perceptionText != null)
        {
            perceptionText.text = "DEAD - restarting...";
            perceptionText.color = healthColor;
        }
    }

    //a "filled" image uses its fill amount, anything else is stretched from the left edge
    private static void SetFill(RectTransform fill, Image image, float value01)
    {
        value01 = Mathf.Clamp01(value01);
        if (image != null && image.type == Image.Type.Filled)
        {
            image.fillAmount = value01;
            return;
        }
        if (fill == null) return;
        Vector2 max = fill.anchorMax;
        max.x = value01;
        fill.anchorMax = max;
    }

    //makes the fill sit inside the bar behind it, growing left to right.
    //(the state fill was anchored to the right side, so it filled backwards)
    private static void FixFill(RectTransform fill)
    {
        if (fill == null) return;
        Image image = fill.GetComponent<Image>();
        if (image != null && image.type == Image.Type.Filled)
        {
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = (int)Image.OriginHorizontal.Left;
            return;
        }
        fill.anchorMin = new Vector2(0f, 0f);
        fill.anchorMax = new Vector2(1f, 1f);
        fill.pivot = new Vector2(0f, 0.5f);
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;
    }

    //the markers run the full height of the bar
    private static void FixMarker(RectTransform marker)
    {
        if (marker == null) return;
        marker.anchorMin = new Vector2(marker.anchorMin.x, 0f);
        marker.anchorMax = new Vector2(marker.anchorMax.x, 1f);
        marker.pivot = new Vector2(0.5f, 0.5f);
        marker.sizeDelta = new Vector2(Mathf.Min(marker.sizeDelta.x, 6f), 0f);
    }

    private void TintParent(RectTransform fill)
    {
        if (fill == null || fill.parent == null) return;
        Image track = fill.parent.GetComponent<Image>();
        if (track != null) track.color = trackColor;
    }

    private static void PlaceMarker(RectTransform marker, float value01)
    {
        if (marker == null) return;
        float x = Mathf.Clamp01(value01);
        marker.anchorMin = new Vector2(x, marker.anchorMin.y);
        marker.anchorMax = new Vector2(x, marker.anchorMax.y);
        marker.anchoredPosition = new Vector2(0f, 0f);
    }
}
















/*using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlayerHUD : MonoBehaviour
{
    [Header("Player")]
    [SerializeField] private PlayerStats stats;

    [Header("Health")]
    [SerializeField] private RectTransform healthFill;
    [SerializeField] private Image healthFillImage; //used for the hit flash
    [SerializeField] private TMP_Text healthText;        

    [Header("State Meter")]
    [SerializeField] private RectTransform stateFill;
    [SerializeField] private Image stateFillImage; //colored by perception level
    [SerializeField] private TMP_Text stateText;            
    [SerializeField] private RectTransform glimpsedMarker;  
    [SerializeField] private RectTransform visibleMarker;   

    [Header("Perception")]
    [SerializeField] private TMP_Text perceptionText;

    [Header("Colors")]
    [SerializeField] private Color healthColor = new Color(0.85f, 0.15f, 0.2f);
    [SerializeField] private Color hitFlashColor = Color.white;
    [SerializeField] private Color unseenColor = new Color(0.6f, 0.6f, 0.6f);
    [SerializeField] private Color glimpsedColor = new Color(0.75f, 0.55f, 1f);
    [SerializeField] private Color visibleColor = new Color(0.45f, 0.9f, 1f);

    private void OnEnable()
    {
        if (stats == null)
        {
            Debug.LogError("PlayerHUD: Drag the Player's PlayerStats into the 'Stats' slot.", this);
            enabled = false;
            return;
        }

        stats.OnHealthChanged += UpdateHealth;
        stats.OnStateMeterChanged += UpdateStateMeter;
        stats.OnPerceptionChanged += UpdatePerception;
        stats.OnDied += ShowDead;
    }

    private void OnDisable()
    {
        if (stats == null) return;
        stats.OnHealthChanged -= UpdateHealth;
        stats.OnStateMeterChanged -= UpdateStateMeter;
        stats.OnPerceptionChanged -= UpdatePerception;
        stats.OnDied -= ShowDead;
    }

    private void Start()
    {
        if (stats == null) return;

        //it draws the starting values once
        UpdateHealth(stats.CurrentHealth, stats.MaxHealth);
        UpdateStateMeter(stats.StateMeter, stats.MaxStateMeter);
        UpdatePerception(stats.CurrentPerception);

        //it puts the threshold marks in the right spot on the bar
        PlaceMarker(glimpsedMarker, stats.GlimpsedThreshold / stats.MaxStateMeter);
        PlaceMarker(visibleMarker, stats.VisibleThreshold / stats.MaxStateMeter);
    }

    private void Update()
    {
        //it blinks the health bar while the player is invincible after a hit
        if (healthFillImage == null || stats == null) return;
        bool flashOn = stats.IsInvincible && Mathf.FloorToInt(Time.time * 10f) % 2 == 0;
        healthFillImage.color = flashOn ? hitFlashColor : healthColor;
    }

    private void UpdateHealth(float current, float max)
    {
        SetFill(healthFill, max > 0f ? current / max : 0f);
        if (healthText != null)
            healthText.text = $"Health {current:0.#} / {max:0.#}  ({current / 2f:0.#} hearts)";
    }

    private void UpdateStateMeter(float current, float max)
    {
        SetFill(stateFill, max > 0f ? current / max : 0f);
        if (stateText != null)
            stateText.text = $"State Meter {current:0} / {max:0}";
    }

    private void UpdatePerception(Perception perception)
    {
        Debug.Log("perception is " + perception.name + " and value is " + perception.value.ToString());
        Color c = perception.name switch
        {
            Perception.LevelName.Visible => visibleColor,
            Perception.LevelName.Glimpsed => glimpsedColor,
            _ => unseenColor
        };

        if (perceptionText != null)
        {
            perceptionText.text = $"Perception: {perception.name}";
            perceptionText.color = c;
        }
        if (stateFillImage != null)
            stateFillImage.color = c;
    }

    private void ShowDead()
    {
        if (perceptionText != null)
        {
            perceptionText.text = "DEAD - restarting...";
            perceptionText.color = healthColor;
        }
    }

    private static void SetFill(RectTransform fill, float value01)
    {
        if (fill == null) return;
        Vector2 max = fill.anchorMax;
        max.x = Mathf.Clamp01(value01);
        fill.anchorMax = max;
    }

    private static void PlaceMarker(RectTransform marker, float value01)
    {
        if (marker == null) return;
        float x = Mathf.Clamp01(value01);
        marker.anchorMin = new Vector2(x, marker.anchorMin.y);
        marker.anchorMax = new Vector2(x, marker.anchorMax.y);
        marker.anchoredPosition = new Vector2(0f, marker.anchoredPosition.y);
    }
}
*/