using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One card in the scrolling progress board: card picture + progress bar + "5/10" text.
// Put it on the root of the ProgressItem prefab. InstructionManager creates one per stage and updates it.
public class ProgressItemUI : MonoBehaviour
{
    [Header("Assign in the prefab")]
    [Tooltip("The card background (the PNG with the title and icon)")]
    public Image card;
    public TMP_Text countText;

    [Header("Progress bar: use a Slider OR a Filled Image (or both)")]
    [Tooltip("A Slider. Min/Max are forced to 0 and 1, and it is made non-interactive so it can't be dragged while scrolling.")]
    public Slider slider;
    [Tooltip("An Image with Image Type = Filled (Horizontal, Origin Left). It MUST have a Source Image assigned, otherwise fill does nothing.")]
    public Image fill;

    [Header("Animation")]
    [Tooltip("How fast the bar moves (1 = full bar per second)")]
    public float fillSpeed = 1.5f;

    private float target;   // where the bar should end up (0..1)
    private float shown;    // what the bar shows right now (0..1)
    private Color baseColor = Color.white;
    private bool initialised;

    private void Init()
    {
        if (initialised)
            return;

        initialised = true;

        if (countText != null)
            baseColor = countText.color;

        // The old ProgressSliderUpdater is never called any more and would keep pulling
        // the slider back to 0, so switch it off wherever it sits in this card.
        foreach (MonoBehaviour mb in GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (mb != null && mb.GetType().Name == "ProgressSliderUpdater")
                mb.enabled = false;
        }

        if (slider != null)
        {
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.interactable = false;                       // can't be dragged by the player
            slider.transition = Selectable.Transition.None;    // and doesn't turn grey because of that
        }
    }

    private void Awake()
    {
        Init();
    }

    // When the board is opened, show the true state straight away
    private void OnEnable()
    {
        Init();
        shown = target;
        ApplyBar();
    }

    public void SetCard(Sprite sprite)
    {
        if (card != null && sprite != null)
            card.sprite = sprite;
    }

    public void SetProgress(int placed, int total, int remaining, string format, Color completedColor)
    {
        Init();

        target = total > 0 ? Mathf.Clamp01((float)placed / total) : 0f;

        if (countText != null)
        {
            countText.text = string.Format(format, placed, total, remaining);
            countText.color = remaining == 0 ? completedColor : baseColor;
        }
    }

    private void Update()
    {
        if (Mathf.Approximately(shown, target))
            return;

        // unscaled time, so the bar still moves if the game is paused while the board is open
        shown = Mathf.MoveTowards(shown, target, fillSpeed * Time.unscaledDeltaTime);
        ApplyBar();
    }

    private void ApplyBar()
    {
        if (slider != null)
            slider.SetValueWithoutNotify(shown);

        if (fill != null)
            fill.fillAmount = shown;
    }
}