using UnityEngine;
using UnityEngine.UI;

public class ProgressSliderUpdater : MonoBehaviour
{
    [Tooltip("The Slider component (make sure its Min Value is 0 and Max Value is 1)")]
    public Slider slider;

    [Tooltip("How fast the slider fills up")]
    public float fillSpeed = 5f;

    private float targetValue = 0f;

    private void Start()
    {
        if (slider == null)
            slider = GetComponent<Slider>();
    }

    // Called by InstructionManager
    public void UpdateProgress(int current, int total)
    {
        if (slider == null || total <= 0) return;

        // Calculate the target percentage (e.g., 5 out of 10 = 0.5f)
        targetValue = (float)current / total;
    }

    private void Update()
    {
        if (slider == null) return;

        // Smoothly lerp the slider's visual value to the target value
        slider.value = Mathf.MoveTowards(slider.value, targetValue, Time.deltaTime * fillSpeed);
    }
}