using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Drives the tutorial of the gameplay scene.
//
// GUIDED stage (the first one, umbrellas):
//   intro panel -> only the joystick is shown, green tiles lead to the first umbrella ->
//   aim at it (it glows) -> Pick button appears -> pick -> "place it" panel + Place button ->
//   place -> "place all 9" panel -> normal gameplay with all buttons.
// LIGHT stages (beach chairs, benches):
//   intro panel -> green tiles lead to the first object (all buttons visible) ->
//   first object placed -> "place all 10" panel -> normal gameplay.
//
// Keep this component on an object that is always active (NOT on one of the panels).
public class TutorialManager : MonoBehaviour
{
    [Serializable]
    public class StageTutorial
    {
        [Tooltip("Just a label for the Inspector list")]
        public string name = "Umbrella";

        [Tooltip("Must match the Type of a stage in the InstructionManager")]
        public PlaceableType type = PlaceableType.Umbrella;

        [Tooltip("ON for the first stage: only the joystick is visible, Pick only shows when aiming at the target, only the target can be picked.")]
        public bool guided = false;

        [Header("Panels (all optional, start them inactive)")]
        [Tooltip("Shown first. Game is paused until the player taps / presses OK.")]
        public GameObject introPanel;
        [Tooltip("Guided stage only: shown after the first pick, hidden when the object is placed.")]
        public GameObject placeItPanel;
        [Tooltip("Shown after the first object of this stage is placed (e.g. 'Place all 9 umbrellas'). Game is paused until the player taps / presses OK.")]
        public GameObject placeAllPanel;

        [Header("Guide")]
        [Tooltip("The first object of this stage. The green tiles lead to it. Needs a PlaceableData.")]
        public PlaceableData firstTarget;
    }

    [Header("References")]
    public InstructionManager instructions;
    [Tooltip("The component that has PickupSystem (the Camera)")]
    public PickupSystem pickup;
    [Tooltip("The Player root. The green tiles lead from here.")]
    public Transform player;

    [Header("HUD buttons")]
    public GameObject pickButton;
    public GameObject dropButton;
    [Tooltip("Hidden during the guided stage so only the joystick is left (e.g. ProgressTabButton, PauseButton). Pick, Drop and Place are handled separately. The crosshair stays.")]
    public List<GameObject> hideWhileGuided = new List<GameObject>();

    [Header("Stages (one entry per PlaceableType you want a tutorial for)")]
    public List<StageTutorial> tutorials = new List<StageTutorial>
    {
        new StageTutorial { name = "Umbrella",     type = PlaceableType.Umbrella,    guided = true  },
        new StageTutorial { name = "Beach chair",  type = PlaceableType.BeachChair,  guided = false },
        new StageTutorial { name = "Wooden bench", type = PlaceableType.WoodenBench, guided = false },
    };

    [Header("Modal panels (intro and 'place all')")]
    [Tooltip("The game is paused (Time.timeScale = 0) while a modal panel is open")]
    public bool pauseGameWhileModal = true;
    public bool tapAnywhereToContinue = true;
    [Tooltip("Ignore taps for this long so a panel can't vanish by accident")]
    public float minShowSeconds = 0.8f;
    [Tooltip("0 = wait for a tap / the OK button. Otherwise the panel closes by itself after this many seconds.")]
    public float autoHideSeconds = 0f;

    [Header("Green guide tiles")]
    [Tooltip("Optional: your own FLAT tile object (lying on +Y). If empty, a flat quad is generated.")]
    public GameObject tilePrefab;
    [Tooltip("Assign a material (e.g. URP Unlit, green). Needed for builds if you use no prefab.")]
    public Material tileMaterial;
    public Color tileColor = new Color(0.2f, 1f, 0.3f, 1f);
    public float tileSize = 0.9f;
    public float tileSpacing = 1.6f;
    [Tooltip("Tiles stop this far before the target")]
    public float stopShortOfTarget = 2f;
    [Tooltip("A tile disappears when the player is this close to it")]
    public float reachRadius = 1f;
    [Tooltip("Tiles are hidden when the player is this close to the target")]
    public float arriveDistance = 3.5f;
    [Tooltip("If the player is farther than this from every tile, the path is rebuilt from where they stand")]
    public float repathDistance = 6f;
    public int maxTiles = 60;
    public float pulseSpeed = 4f;
    public float groundOffset = 0.04f;
    [Tooltip("Only used when there is no Terrain in the scene")]
    public LayerMask groundMask = ~0;

    public bool debugLog = false;

    // ---------- runtime ----------
    private Coroutine running;
    private int pendingStageIndex = -1;
    private PlaceableType currentType;
    private bool pickedFlag;
    private bool placedFlag;
    private bool continueRequested;

    private int pauseDepth;
    private float savedTimeScale = 1f;

    private readonly List<Transform> tiles = new List<Transform>();
    private Transform tileRoot;
    private Transform tileTarget;
    private bool tilesActive;
    private bool arrived;
    private float nextRepathCheck;
    private Vector3 tileBaseScale = Vector3.one;
    private Material fallbackMaterial;

    // ---------- UNITY ----------
    private void Awake()
    {
        tileRoot = new GameObject("GuideTiles").transform;

        foreach (StageTutorial t in tutorials)
        {
            SetActiveSafe(t.introPanel, false);
            SetActiveSafe(t.placeItPanel, false);
            SetActiveSafe(t.placeAllPanel, false);
        }

        if (instructions == null || pickup == null)
        {
            Debug.LogError("[Tutorial] Assign Instructions and Pickup on the TutorialManager.");
            return;
        }

        instructions.onStageChanged.AddListener(OnStageChanged);
        pickup.PickedUp += OnPicked;
        pickup.Placed += OnPlaced;
    }

    private void OnDestroy()
    {
        if (instructions != null)
            instructions.onStageChanged.RemoveListener(OnStageChanged);

        if (pickup != null)
        {
            pickup.PickedUp -= OnPicked;
            pickup.Placed -= OnPlaced;
            pickup.PickupFilter = null;
        }

        EndPauseAll();

        if (tileRoot != null)
            Destroy(tileRoot.gameObject);
    }

    private void Update()
    {
        if (tilesActive && tileTarget != null)
            UpdateTiles();
    }

    // ---------- PUBLIC ----------
    // Hook to the OK button of a panel (optional; tapping anywhere also works)
    public void Continue()
    {
        continueRequested = true;
    }

    // Hook to a "Skip tutorial" button (optional)
    public void SkipTutorial()
    {
        if (running != null)
            StopCoroutine(running);
        running = null;
        pendingStageIndex = -1;

        HideTiles();

        foreach (StageTutorial t in tutorials)
        {
            SetActiveSafe(t.introPanel, false);
            SetActiveSafe(t.placeItPanel, false);
            SetActiveSafe(t.placeAllPanel, false);
            MarkDone(t.type);
        }

        EndPauseAll();
        SetGuidedHud(false);

        if (pickup != null)
            pickup.PickupFilter = null;
    }

    // ---------- STAGE FLOW ----------
    private void OnStageChanged(int stageIndex)
    {
        // A stage can change while another tutorial is still on screen: queue it
        if (running != null)
        {
            pendingStageIndex = stageIndex;
            return;
        }

        BeginStage(stageIndex);
    }

    private void BeginStage(int stageIndex)
    {
        PlaceableType type = instructions.GetStageType(stageIndex);
        StageTutorial t = tutorials.Find(x => x.type == type);

        if (t == null)
            return;

        if (IsDone(type))
            return;

        // The player already placed things of this type (e.g. progress was restored): no tutorial needed
        if (instructions.GetPlacedCount(stageIndex) > 0)
        {
            MarkDone(type);
            return;
        }

        if (debugLog) Debug.Log("[Tutorial] Starting tutorial for " + t.name);
        running = StartCoroutine(RunStage(t));
    }

    private IEnumerator RunStage(StageTutorial t)
    {
        currentType = t.type;
        pickedFlag = false;
        placedFlag = false;

        GameObject targetGo = t.firstTarget != null ? t.firstTarget.gameObject : null;

        // HUD first, so no button flashes before the intro panel
        SetGuidedHud(t.guided);

        if (pickup != null)
        {
            if (t.guided && targetGo != null)
                pickup.PickupFilter = (go, data) => go == targetGo;
            else
                pickup.PickupFilter = null;
        }

        // 1) Intro panel
        yield return ShowModal(t.introPanel);

        // 2) Green tiles to the first object
        if (targetGo != null)
            StartTiles(targetGo.transform);
        else if (debugLog)
            Debug.LogWarning("[Tutorial] '" + t.name + "' has no First Target, so there are no tiles.");

        if (t.guided)
        {
            // 3) Wait until the player picks it up. Pick only shows while aiming at the target.
            while (!pickedFlag)
            {
                UpdateGuidedPickButton(targetGo);
                yield return null;
            }

            HideTiles();
            SetActiveSafe(pickButton, false);

            // 4) "Place it" hint. The Place button appears by itself (PickupSystem).
            SetActiveSafe(t.placeItPanel, true);
            while (!placedFlag)
                yield return null;
            SetActiveSafe(t.placeItPanel, false);
        }
        else
        {
            // Tiles hide themselves when the player arrives or picks the first object
            while (!placedFlag)
                yield return null;
        }

        HideTiles();

        // Back to normal gameplay HUD
        SetGuidedHud(false);
        if (pickup != null)
            pickup.PickupFilter = null;

        // 5) "Place all N" panel, then the game resumes
        yield return ShowModal(t.placeAllPanel);

        MarkDone(t.type);
        running = null;

        if (pendingStageIndex >= 0)
        {
            int next = pendingStageIndex;
            pendingStageIndex = -1;
            BeginStage(next);
        }
    }

    private void OnPicked(GameObject go, PlaceableData data)
    {
        if (running != null && data != null && data.type == currentType)
            pickedFlag = true;
    }

    private void OnPlaced(GameObject go, PlaceableData data)
    {
        if (running != null && data != null && data.type == currentType)
            placedFlag = true;
    }

    // ---------- HUD ----------
    private void SetGuidedHud(bool guided)
    {
        foreach (GameObject go in hideWhileGuided)
            SetActiveSafe(go, !guided);

        // Guided: Pick shows only when aiming at the target, Drop stays hidden
        // Normal: both buttons are always visible
        SetActiveSafe(pickButton, !guided);
        SetActiveSafe(dropButton, !guided);
    }

    private void UpdateGuidedPickButton(GameObject target)
    {
        bool aiming = pickup != null
                      && !pickup.IsHolding
                      && pickup.AimedObject != null
                      && (target == null || pickup.AimedObject == target);

        if (pickButton != null && pickButton.activeSelf != aiming)
            pickButton.SetActive(aiming);
    }

    // ---------- MODAL PANELS ----------
    private IEnumerator ShowModal(GameObject panel)
    {
        if (panel == null)
            yield break;

        panel.SetActive(true);
        BeginPause();
        continueRequested = false;

        float elapsed = 0f;
        while (true)
        {
            elapsed += Time.unscaledDeltaTime;

            bool tapped = tapAnywhereToContinue && elapsed >= minShowSeconds && TapThisFrame();
            bool timedOut = autoHideSeconds > 0f && elapsed >= autoHideSeconds;

            if (continueRequested || tapped || timedOut)
                break;

            yield return null;
        }

        panel.SetActive(false);
        EndPause();
    }

    private static bool TapThisFrame()
    {
        if (Input.GetMouseButtonDown(0))
            return true;

        return Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began;
    }

    private void BeginPause()
    {
        if (!pauseGameWhileModal)
            return;

        if (pauseDepth == 0)
        {
            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }
        pauseDepth++;
    }

    private void EndPause()
    {
        if (!pauseGameWhileModal || pauseDepth == 0)
            return;

        pauseDepth--;
        if (pauseDepth == 0)
            Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
    }

    private void EndPauseAll()
    {
        if (pauseDepth > 0)
        {
            pauseDepth = 0;
            Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;
        }
    }

    // ---------- GREEN TILES ----------
    private void StartTiles(Transform target)
    {
        tileTarget = target;
        tilesActive = true;
        arrived = false;
        nextRepathCheck = 0f;
        BuildTiles();
    }

    private void HideTiles()
    {
        tilesActive = false;
        tileTarget = null;
        ClearTiles();
    }

    private void UpdateTiles()
    {
        // The first object has been picked: the tiles have done their job
        if (pickedFlag)
        {
            HideTiles();
            return;
        }

        Vector3 p = PlayerPosition();
        float distToTarget = FlatDistance(p, tileTarget.position);

        if (arrived)
        {
            if (distToTarget > arriveDistance + 3f)
            {
                arrived = false;
                BuildTiles();
            }
            return;
        }

        if (distToTarget < arriveDistance)
        {
            arrived = true;
            ClearTiles();
            return;
        }

        int active = 0;
        float nearest = float.MaxValue;
        float time = Time.time;

        for (int i = 0; i < tiles.Count; i++)
        {
            Transform tile = tiles[i];
            if (tile == null || !tile.gameObject.activeSelf)
                continue;

            float d = FlatDistance(p, tile.position);
            if (d < reachRadius)
            {
                tile.gameObject.SetActive(false);   // the player has passed this one
                continue;
            }

            active++;
            if (d < nearest) nearest = d;

            // a brightness wave that runs towards the target
            float k = 1f + 0.18f * Mathf.Sin(time * pulseSpeed - i * 0.7f);
            tile.localScale = tileBaseScale * k;
        }

        // Lost the path (walked off it, or passed every tile): rebuild from the player's position
        if (Time.time >= nextRepathCheck)
        {
            nextRepathCheck = Time.time + 0.5f;
            if (active == 0 || nearest > repathDistance)
                BuildTiles();
        }
    }

    private void BuildTiles()
    {
        ClearTiles();

        if (tileTarget == null)
            return;

        Vector3 start = PlayerPosition();
        Vector3 end = tileTarget.position;

        Vector3 flat = new Vector3(end.x - start.x, 0f, end.z - start.z);
        float dist = flat.magnitude;

        if (dist < arriveDistance)
            return;

        Vector3 dir = flat / dist;
        float usable = dist - stopShortOfTarget;
        int count = Mathf.Clamp(Mathf.FloorToInt(usable / Mathf.Max(0.1f, tileSpacing)), 0, maxTiles);
        float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

        bool generated = tilePrefab == null;
        tileBaseScale = generated ? new Vector3(tileSize, tileSize, 1f) : tilePrefab.transform.localScale;
        Quaternion lay = generated ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;

        for (int i = 1; i <= count; i++)
        {
            Vector3 pos = start + dir * (i * tileSpacing);
            pos = SnapToGround(pos, out Vector3 normal);

            Transform tile = CreateTile();
            tile.position = pos + normal * groundOffset;
            tile.rotation = Quaternion.FromToRotation(Vector3.up, normal)
                            * Quaternion.AngleAxis(yaw, Vector3.up)
                            * lay;
            tile.localScale = tileBaseScale;
            tiles.Add(tile);
        }
    }

    private Transform CreateTile()
    {
        GameObject go;

        if (tilePrefab != null)
        {
            go = Instantiate(tilePrefab, tileRoot);
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.transform.SetParent(tileRoot, false);

            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = GetTileMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        go.name = "GuideTile";

        // Tiles must never block the pickup / place raycasts
        foreach (Collider c in go.GetComponentsInChildren<Collider>())
        {
            c.enabled = false;
            Destroy(c);
        }

        return go.transform;
    }

    private Material GetTileMaterial()
    {
        if (tileMaterial != null)
            return tileMaterial;

        if (fallbackMaterial == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Unlit/Color");

            fallbackMaterial = new Material(sh);
            if (fallbackMaterial.HasProperty("_BaseColor")) fallbackMaterial.SetColor("_BaseColor", tileColor);
            if (fallbackMaterial.HasProperty("_Color")) fallbackMaterial.SetColor("_Color", tileColor);

            Debug.LogWarning("[Tutorial] No Tile Material assigned. A fallback is used, which may be missing in builds. Assign a green Unlit material.");
        }

        return fallbackMaterial;
    }

    private void ClearTiles()
    {
        foreach (Transform t in tiles)
            if (t != null)
                Destroy(t.gameObject);

        tiles.Clear();
    }

    // Terrain height + slope under a point (falls back to a raycast when there is no Terrain)
    private Vector3 SnapToGround(Vector3 pos, out Vector3 normal)
    {
        normal = Vector3.up;

        Terrain terrain = Terrain.activeTerrain;
        if (terrain != null)
        {
            TerrainData td = terrain.terrainData;
            Vector3 local = pos - terrain.transform.position;
            float u = Mathf.Clamp01(local.x / td.size.x);
            float v = Mathf.Clamp01(local.z / td.size.z);

            pos.y = terrain.transform.position.y + td.GetInterpolatedHeight(u, v);
            normal = td.GetInterpolatedNormal(u, v);
            return pos;
        }

        if (Physics.Raycast(pos + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 200f,
                            groundMask, QueryTriggerInteraction.Ignore))
        {
            normal = hit.normal;
            return hit.point;
        }

        return pos;
    }

    // ---------- SAVED STATE ----------
    private static bool IsDone(PlaceableType type)
    {
        return GameSession.data.tutorialDone.Contains((int)type);
    }

    private void MarkDone(PlaceableType type)
    {
        if (!GameSession.data.tutorialDone.Contains((int)type))
            GameSession.data.tutorialDone.Add((int)type);

        GameSession.hasData = true;

        if (instructions != null && instructions.persistToDisk)
            GameSession.SaveToDisk();
    }

    // ---------- HELPERS ----------
    private Vector3 PlayerPosition()
    {
        if (player != null)
            return player.position;

        return Camera.main != null ? Camera.main.transform.position : Vector3.zero;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private static void SetActiveSafe(GameObject go, bool active)
    {
        if (go != null && go.activeSelf != active)
            go.SetActive(active);
    }
}