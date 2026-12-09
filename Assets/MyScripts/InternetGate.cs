using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class InternetGate : MonoBehaviour
{
    [Header("Config")]
    [SerializeField] private string checkUrl = "https://www.google.com/generate_204";
    [SerializeField] private float checkInterval = 5f;
    [SerializeField] private float timeoutSeconds = 5f;

    [Header("UI")]
    [SerializeField] private GameObject noInternetPanel; // full-screen overlay with "No internet connection" text + Retry button

    public static bool IsOnline { get; private set; }

    private bool? lastState;

    private void OnEnable() { SceneManager.sceneLoaded += OnSceneLoaded; }
    private void OnDisable() { SceneManager.sceneLoaded -= OnSceneLoaded; }

    private void Start()
    {
        DontDestroyOnLoad(gameObject);
        EnsureTopCanvas();

        if (noInternetPanel != null) noInternetPanel.SetActive(true); // block immediately, before first check even runs
        StartCoroutine(CheckLoop());
    }

    // A new scene brings its own UI: keep our canvas on top and re-show the panel if we are offline
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureTopCanvas();

        if (lastState == false && noInternetPanel != null)
            noInternetPanel.SetActive(true);

        Debug.Log("[InternetGate] Scene '" + scene.name + "' loaded. State=" + (lastState.HasValue ? (lastState.Value ? "ONLINE" : "OFFLINE") : "unchecked"));
    }

    private IEnumerator CheckLoop()
    {
        while (true)
        {
            yield return CheckOnce();
            yield return new WaitForSecondsRealtime(checkInterval);
        }
    }

    public void RetryNow()
    {
        StopAllCoroutines();
        StartCoroutine(CheckLoop());
    }

    private IEnumerator CheckOnce()
    {
        if (Application.internetReachability == NetworkReachability.NotReachable)
        {
            SetOnline(false);
            yield break;
        }

        using (UnityWebRequest req = UnityWebRequest.Head(checkUrl))
        {
            req.timeout = (int)timeoutSeconds;
            yield return req.SendWebRequest();
            SetOnline(req.result == UnityWebRequest.Result.Success);
        }
    }

    private void SetOnline(bool online)
    {
        IsOnline = online;

        if (lastState == online) return;   // only react to a real change
        lastState = online;

        Debug.Log("[InternetGate] " + (online ? "ONLINE" : "OFFLINE") + " in scene '" + SceneManager.GetActiveScene().name + "'");

        if (noInternetPanel != null) noInternetPanel.SetActive(!online);
        Time.timeScale = online ? 1f : 0f;
        AudioListener.pause = !online;
    }

    // Makes sure the panel lives on a canvas that survives scene changes and draws above everything
    private void EnsureTopCanvas()
    {
        if (noInternetPanel == null) return;

        Canvas canvas = noInternetPanel.GetComponentInParent<Canvas>(true);
        bool persistent = canvas != null && canvas.transform.IsChildOf(transform);

        if (!persistent)
        {
            // The panel sits under a scene canvas that dies on scene change: move it to our own
            GameObject go = new GameObject("InternetGateCanvas");
            go.transform.SetParent(transform, false);

            canvas = go.AddComponent<Canvas>();

            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();

            noInternetPanel.transform.SetParent(go.transform, false);
        }

        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32767;   // above every other canvas in the project
    }
}