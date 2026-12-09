using UnityEngine;

public class MobileFPSController : MonoBehaviour
{
    public FixedJoystick joystick;
    public float moveSpeed = 5f;

    [Header("Footsteps")]
    [Tooltip("Optional. If empty, an AudioSource is added automatically.")]
    public AudioSource footstepSource;
    [Tooltip("A short walking loop (a few steps, no silence at the start or end)")]
    public AudioClip footstepClip;
    [Range(0f, 1f)] public float footstepVolume = 0.6f;
    [Tooltip("Joystick input below this counts as standing still")]
    public float moveThreshold = 0.1f;

    private Rigidbody rb;
    private bool isMoving;

    private void Start()
    {
        rb = GetComponent<Rigidbody>();

        if (footstepSource == null)
            footstepSource = gameObject.AddComponent<AudioSource>();

        footstepSource.clip = footstepClip;
        footstepSource.loop = true;
        footstepSource.playOnAwake = false;
        footstepSource.spatialBlend = 0f;   // 2D sound, same volume everywhere
    }

    private void Update()
    {
        Vector2 input = new Vector2(joystick.Horizontal, joystick.Vertical);

        // Time.timeScale is 0 while a tutorial panel pauses the game: no footsteps then
        isMoving = input.magnitude > moveThreshold && Time.timeScale > 0f;

        UpdateFootsteps();
    }

    private void FixedUpdate()
    {
        float horizontal = joystick.Horizontal;
        float vertical = joystick.Vertical;

        Vector3 moveDirection =
            transform.forward * vertical +
            transform.right * horizontal;

        rb.MovePosition(
            rb.position +
            moveDirection.normalized * moveSpeed * Time.fixedDeltaTime
        );
    }

    private void UpdateFootsteps()
    {
        if (footstepSource == null || footstepClip == null)
            return;

        footstepSource.volume = footstepVolume;

        if (isMoving && !footstepSource.isPlaying)
            footstepSource.Play();
        else if (!isMoving && footstepSource.isPlaying)
            footstepSource.Stop();
    }

    private void OnDisable()
    {
        if (footstepSource != null)
            footstepSource.Stop();
    }
}