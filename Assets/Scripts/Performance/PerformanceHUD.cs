using UnityEngine;
using Unity.Profiling;

public class PerformanceHUD : MonoBehaviour
{
    [Header("HUD Settings")]
    public bool showHUD = true;
    public KeyCode toggleKey = KeyCode.F3;
    public KeyCode resetStatsKey = KeyCode.F4;
    public float updateInterval = 0.25f;

    [Header("Target Thresholds")]
    public float goodFpsThreshold = 50f;
    public float warnFpsThreshold = 30f;

    public float CurrentFPS { get; private set; }
    public float CurrentFrameTimeMs { get; private set; }
    public float MinFPS { get; private set; } = float.MaxValue;
    public float MaxFPS { get; private set; } = 0f;
    public float AllocatedMemoryMB { get; private set; }
    public long DrawCalls { get; private set; }
    public long Triangles { get; private set; }

    private float externalLatencyMs = -1f;
    private string currentScenario = "Normal";

    private float timer;
    private int frameCount;
    private float deltaTimeSum;

    private ProfilerRecorder drawCallsRecorder;
    private ProfilerRecorder trianglesRecorder;

    private GUIStyle boxStyle;
    private GUIStyle textStyle;
    private Texture2D bgTexture;

    private void OnEnable()
    {
        drawCallsRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        trianglesRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
    }

    private void OnDisable()
    {
        if (drawCallsRecorder.Valid) drawCallsRecorder.Dispose();
        if (trianglesRecorder.Valid) trianglesRecorder.Dispose();
    }

    private void OnDestroy()
    {
        if (bgTexture != null)
        {
            Destroy(bgTexture);
        }
    }

    private void Update()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(toggleKey))
        {
            ToggleHUD();
        }

        if (Input.GetKeyDown(resetStatsKey))
        {
            ResetMinMax();
        }
#endif

        frameCount++;
        deltaTimeSum += Time.unscaledDeltaTime;
        timer += Time.unscaledDeltaTime;

        if (timer >= updateInterval && frameCount > 0 && deltaTimeSum > 0f)
        {
            CurrentFrameTimeMs = (deltaTimeSum / frameCount) * 1000f;
            CurrentFPS = frameCount / deltaTimeSum;

            // Abaikan fluktuasi awal saat scene baru dimuat
            if (Time.timeSinceLevelLoad > 1.5f)
            {
                if (CurrentFPS < MinFPS) MinFPS = CurrentFPS;
                if (CurrentFPS > MaxFPS) MaxFPS = CurrentFPS;
            }

            AllocatedMemoryMB = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);
            DrawCalls = drawCallsRecorder.Valid ? drawCallsRecorder.LastValue : 0;
            Triangles = trianglesRecorder.Valid ? trianglesRecorder.LastValue : 0;

            frameCount = 0;
            deltaTimeSum = 0f;
            timer = 0f;
        }
    }

    [ContextMenu("Toggle HUD")]
    public void ToggleHUD()
    {
        showHUD = !showHUD;
    }

    [ContextMenu("Reset Min/Max FPS")]
    public void ResetMinMax()
    {
        MinFPS = float.MaxValue;
        MaxFPS = 0f;
    }

    /// <summary>
    /// Opsional: dipanggil dari GestureReceiver untuk menampilkan latency AI -> Unity.
    /// </summary>
    public void SetExternalLatency(float latencyMs)
    {
        externalLatencyMs = latencyMs;
    }

    public void SetScenarioLabel(string label)
    {
        currentScenario = string.IsNullOrEmpty(label) ? "Normal" : label;
    }

    private void InitStyles()
    {
        if (bgTexture == null)
        {
            bgTexture = new Texture2D(1, 1);
            bgTexture.SetPixel(0, 0, new Color(0.08f, 0.08f, 0.1f, 0.8f));
            bgTexture.Apply();
        }

        if (boxStyle == null)
        {
            boxStyle = new GUIStyle(GUI.skin.box);
            boxStyle.normal.background = bgTexture;
            boxStyle.padding = new RectOffset(10, 10, 8, 8);
        }

        if (textStyle == null)
        {
            textStyle = new GUIStyle(GUI.skin.label);
            textStyle.fontSize = 13;
            textStyle.richText = true;
            textStyle.normal.textColor = Color.white;
        }
    }

    private void OnGUI()
    {
        if (!showHUD) return;

        InitStyles();

        string fpsColor = CurrentFPS >= goodFpsThreshold ? "#4ADE80"
                        : CurrentFPS >= warnFpsThreshold ? "#FACC15"
                        : "#F87171";

        string minStr = MinFPS == float.MaxValue ? "-" : MinFPS.ToString("F1");
        string maxStr = MaxFPS <= 0f ? "-" : MaxFPS.ToString("F1");
        string latencyLine = externalLatencyMs >= 0f
            ? $"\nAI Latency : {externalLatencyMs:F1} ms"
            : string.Empty;

        string content =
            $"<b>[S.A.F.E. AR Performance]</b>  <color=#94A3B8>({currentScenario})</color>\n" +
            $"FPS        : <color={fpsColor}><b>{CurrentFPS:F1}</b></color> (Min: {minStr} | Max: {maxStr})\n" +
            $"Frame Time : {CurrentFrameTimeMs:F2} ms\n" +
            $"Memory     : {AllocatedMemoryMB:F1} MB\n" +
            $"Draw Calls : {DrawCalls}\n" +
            $"Triangles  : {Triangles:N0}" +
            latencyLine +
            "\n<size=10><color=#94A3B8>[F3] Toggle | [F4] Reset Min/Max</color></size>";

        float height = externalLatencyMs >= 0f ? 158f : 140f;
        GUI.Box(new Rect(12, 12, 290, height), GUIContent.none, boxStyle);
        GUI.Label(new Rect(22, 18, 270, height - 10), content, textStyle);
    }
}
