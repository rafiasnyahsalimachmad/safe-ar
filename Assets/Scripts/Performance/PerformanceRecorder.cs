using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using Unity.Profiling;

public struct PerformanceSummary
{
    public string Scenario;
    public int SampleCount;
    public float DurationSec;
    public float AvgFPS;
    public float MinFPS;
    public float OnePercentLowFPS;
    public float AvgFrameTimeMs;
    public float PeakMemoryMB;
    public float AvgDrawCalls;
    public float AvgTriangles;
    public float AvgLatencyMs;
}

public class PerformanceRecorder : MonoBehaviour
{
    [Header("Recording Settings")]
    public KeyCode toggleRecordKey = KeyCode.F9;
    public string defaultScenarioName = "Manual_Test";
    public float sampleIntervalSec = 0.2f;
    public bool saveToProjectFolderInEditor = true;

    [Header("Optional Reference")]
    public PerformanceHUD hud;

    public bool IsRecording { get; private set; }

    private string activeScenario;
    private float recordStartTime;
    private float sampleTimer;
    private float currentExternalLatencyMs = -1f;

    private StringBuilder csvBuilder;
    private readonly List<float> fpsSamples = new List<float>();
    private readonly List<float> frameTimeSamples = new List<float>();
    private readonly List<float> memorySamples = new List<float>();
    private readonly List<long> drawCallSamples = new List<long>();
    private readonly List<long> triangleSamples = new List<long>();
    private readonly List<float> latencySamples = new List<float>();

    private ProfilerRecorder drawCallsRecorder;
    private ProfilerRecorder trianglesRecorder;

    private void Awake()
    {
        if (hud == null)
        {
            hud = GetComponent<PerformanceHUD>();
        }
    }

    private void OnEnable()
    {
        drawCallsRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        trianglesRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
    }

    private void OnDisable()
    {
        if (IsRecording)
        {
            StopRecording(saveCsv: true);
        }

        if (drawCallsRecorder.Valid) drawCallsRecorder.Dispose();
        if (trianglesRecorder.Valid) trianglesRecorder.Dispose();
    }

    private void Update()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(toggleRecordKey))
        {
            ToggleRecording();
        }
#endif

        if (!IsRecording) return;

        sampleTimer += Time.unscaledDeltaTime;
        if (sampleTimer >= sampleIntervalSec)
        {
            CaptureSample();
            sampleTimer = 0f;
        }
    }

    [ContextMenu("Start / Stop Recording")]
    public void ToggleRecording()
    {
        if (!Application.isPlaying) return;

        if (IsRecording)
        {
            StopRecording(saveCsv: true);
        }
        else
        {
            StartRecording(defaultScenarioName);
        }
    }

    public void SetExternalLatency(float latencyMs)
    {
        currentExternalLatencyMs = latencyMs;
        if (hud != null)
        {
            hud.SetExternalLatency(latencyMs);
        }
    }

    public void StartRecording(string scenarioName)
    {
        if (IsRecording)
        {
            StopRecording(saveCsv: true);
        }

        string rawName = string.IsNullOrWhiteSpace(scenarioName) ? defaultScenarioName : scenarioName;
        activeScenario = rawName.Replace(",", "_").Trim();

        IsRecording = true;
        recordStartTime = Time.unscaledTime;
        sampleTimer = 0f;

        fpsSamples.Clear();
        frameTimeSamples.Clear();
        memorySamples.Clear();
        drawCallSamples.Clear();
        triangleSamples.Clear();
        latencySamples.Clear();

        csvBuilder = new StringBuilder();
        csvBuilder.AppendLine("elapsed_sec,scenario,fps,frame_time_ms,memory_mb,draw_calls,triangles,latency_ms");

        if (hud != null)
        {
            hud.SetScenarioLabel($"REC: {activeScenario}");
        }

        Debug.Log($"[PerformanceRecorder] Mulai merekam skenario: {activeScenario}");
    }

    public PerformanceSummary StopRecording(bool saveCsv = true)
    {
        PerformanceSummary summary = CalculateSummary();
        IsRecording = false;

        if (hud != null)
        {
            hud.SetScenarioLabel("Normal");
        }

        if (saveCsv && fpsSamples.Count > 0 && csvBuilder != null)
        {
            string path = SaveCsvToDisk(activeScenario, csvBuilder.ToString());
            Debug.Log(
                $"[PerformanceRecorder] Selesai merekam '{summary.Scenario}' ({summary.SampleCount} sampel)\n" +
                $"Avg FPS: {summary.AvgFPS:F1} | 1% Low: {summary.OnePercentLowFPS:F1} | Min: {summary.MinFPS:F1} | " +
                $"Avg FrameTime: {summary.AvgFrameTimeMs:F2} ms | Peak RAM: {summary.PeakMemoryMB:F1} MB\n" +
                $"File CSV: {path}"
            );
        }

        return summary;
    }

    private void CaptureSample()
    {
        float dt = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
        float fps = 1f / dt;
        float frameTimeMs = dt * 1000f;
        float memoryMb = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);
        long drawCalls = drawCallsRecorder.Valid ? drawCallsRecorder.LastValue : 0;
        long triangles = trianglesRecorder.Valid ? trianglesRecorder.LastValue : 0;
        float elapsed = Time.unscaledTime - recordStartTime;

        fpsSamples.Add(fps);
        frameTimeSamples.Add(frameTimeMs);
        memorySamples.Add(memoryMb);
        drawCallSamples.Add(drawCalls);
        triangleSamples.Add(triangles);

        if (currentExternalLatencyMs >= 0f)
        {
            latencySamples.Add(currentExternalLatencyMs);
        }

        csvBuilder.AppendLine(string.Format(
            CultureInfo.InvariantCulture,
            "{0:F2},{1},{2:F2},{3:F2},{4:F2},{5},{6},{7:F2}",
            elapsed, activeScenario, fps, frameTimeMs, memoryMb, drawCalls, triangles, currentExternalLatencyMs
        ));
    }

    private PerformanceSummary CalculateSummary()
    {
        PerformanceSummary summary = new PerformanceSummary
        {
            Scenario = string.IsNullOrEmpty(activeScenario) ? defaultScenarioName : activeScenario,
            SampleCount = fpsSamples.Count,
            DurationSec = Mathf.Max(0f, Time.unscaledTime - recordStartTime),
            AvgLatencyMs = -1f
        };

        if (fpsSamples.Count == 0) return summary;

        float fpsSum = 0f;
        float ftSum = 0f;
        float peakMem = 0f;
        float minFps = float.MaxValue;
        long dcSum = 0;
        long triSum = 0;

        for (int i = 0; i < fpsSamples.Count; i++)
        {
            fpsSum += fpsSamples[i];
            if (fpsSamples[i] < minFps) minFps = fpsSamples[i];
            ftSum += frameTimeSamples[i];
            if (memorySamples[i] > peakMem) peakMem = memorySamples[i];
            dcSum += drawCallSamples[i];
            triSum += triangleSamples[i];
        }

        List<float> sortedFps = new List<float>(fpsSamples);
        sortedFps.Sort();
        int onePercentIndex = Mathf.Clamp(Mathf.FloorToInt(sortedFps.Count * 0.01f), 0, sortedFps.Count - 1);

        summary.AvgFPS = fpsSum / fpsSamples.Count;
        summary.MinFPS = minFps;
        summary.OnePercentLowFPS = sortedFps[onePercentIndex];
        summary.AvgFrameTimeMs = ftSum / frameTimeSamples.Count;
        summary.PeakMemoryMB = peakMem;
        summary.AvgDrawCalls = (float)dcSum / drawCallSamples.Count;
        summary.AvgTriangles = (float)triSum / triangleSamples.Count;

        if (latencySamples.Count > 0)
        {
            float latSum = 0f;
            for (int i = 0; i < latencySamples.Count; i++)
            {
                latSum += latencySamples[i];
            }
            summary.AvgLatencyMs = latSum / latencySamples.Count;
        }

        return summary;
    }

    public string GetOutputDirectory()
    {
        string baseDir = Application.persistentDataPath;
#if UNITY_EDITOR
        if (saveToProjectFolderInEditor)
        {
            DirectoryInfo parentDir = Directory.GetParent(Application.dataPath);
            if (parentDir != null)
            {
                baseDir = parentDir.FullName;
            }
        }
#endif
        string folder = Path.Combine(baseDir, "PerformanceLogs");
        if (!Directory.Exists(folder))
        {
            Directory.CreateDirectory(folder);
        }
        return folder;
    }

    private string SanitizeFileName(string name)
    {
        string safe = string.IsNullOrEmpty(name) ? "scenario" : name.Replace(" ", "_");
        foreach (char c in Path.GetInvalidFileNameChars())
        {
            safe = safe.Replace(c, '_');
        }
        return safe;
    }

    private string SaveCsvToDisk(string scenario, string content)
    {
        string safeName = SanitizeFileName(scenario);
        string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string filePath = Path.Combine(GetOutputDirectory(), $"perf_{safeName}_{timestamp}.csv");
        File.WriteAllText(filePath, content, Encoding.UTF8);
        return filePath;
    }
}
