using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

public class LODBenchmark : MonoBehaviour
{
    [Header("Benchmark Controls")]
    public KeyCode runBenchmarkKey = KeyCode.F10;
    public float warmupSeconds = 2f;
    public float measureSeconds = 5f;

    [Header("LOD Levels to Test (-1 = Auto/Default)")]
    public int[] lodLevelsToTest = new int[] { 0, 1, 2, -1 };

    [Header("Targets (Kosongkan untuk auto-detect semua LODGroup di Scene)")]
    public LODGroup[] targetLODGroups;

    [Header("References")]
    public PerformanceRecorder recorder;
    public PerformanceHUD hud;

    private bool isRunning;
    private float originalLodBias;
    private LODGroup[] activeGroups;

    private void Awake()
    {
        if (recorder == null) recorder = GetComponent<PerformanceRecorder>();
        if (hud == null) hud = GetComponent<PerformanceHUD>();
    }

    private void OnDisable()
    {
        if (isRunning)
        {
            RestoreLOD(activeGroups);
            isRunning = false;
        }
    }

    private void Update()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(runBenchmarkKey) && !isRunning)
        {
            TriggerBenchmark();
        }
#endif
    }

    [ContextMenu("Run LOD Benchmark Now")]
    public void TriggerBenchmark()
    {
        if (!isRunning && Application.isPlaying)
        {
            StartCoroutine(RunLODBenchmarkRoutine());
        }
    }

    private LODGroup[] ResolveTargetLODGroups()
    {
        if (targetLODGroups != null && targetLODGroups.Length > 0)
        {
            return targetLODGroups;
        }

#if UNITY_2023_1_OR_NEWER
        return FindObjectsByType<LODGroup>(FindObjectsSortMode.None);
#else
        return FindObjectsOfType<LODGroup>();
#endif
    }

    private IEnumerator RunLODBenchmarkRoutine()
    {
        if (recorder == null)
        {
            Debug.LogError("[LODBenchmark] PerformanceRecorder tidak ditemukan! Pastikan script ada di GameObject yang sama atau sudah di-assign di Inspector.");
            yield break;
        }

        if (lodLevelsToTest == null || lodLevelsToTest.Length == 0)
        {
            Debug.LogWarning("[LODBenchmark] Daftar lodLevelsToTest kosong.");
            yield break;
        }

        isRunning = true;
        originalLodBias = QualitySettings.lodBias;
        activeGroups = ResolveTargetLODGroups();

        if (activeGroups == null || activeGroups.Length == 0)
        {
            Debug.LogWarning("[LODBenchmark] Tidak ada LODGroup di scene. Benchmark tetap jalan menggunakan variasi QualitySettings.lodBias.");
        }
        else
        {
            Debug.Log($"[LODBenchmark] Memulai benchmark pada {activeGroups.Length} objek LODGroup...");
        }

        List<PerformanceSummary> results = new List<PerformanceSummary>();

        for (int i = 0; i < lodLevelsToTest.Length; i++)
        {
            int lodLevel = lodLevelsToTest[i];
            string label = lodLevel == -1 ? "LOD_Auto" : $"LOD_{lodLevel}";

            ApplyLODLevel(activeGroups, lodLevel);

            if (hud != null)
            {
                hud.SetScenarioLabel($"Warmup {label}");
            }

            Debug.Log($"[LODBenchmark] Warmup {label} selama {warmupSeconds:F1}s...");
            yield return new WaitForSecondsRealtime(warmupSeconds);

            recorder.StartRecording(label);
            yield return new WaitForSecondsRealtime(measureSeconds);
            PerformanceSummary summary = recorder.StopRecording(saveCsv: true);
            results.Add(summary);
        }

        RestoreLOD(activeGroups);
        ExportComparisonSummary(results);

        isRunning = false;
        if (hud != null)
        {
            hud.SetScenarioLabel("Benchmark Done");
        }
    }

    private void ApplyLODLevel(LODGroup[] groups, int lodLevel)
    {
        if (groups != null && groups.Length > 0)
        {
            for (int i = 0; i < groups.Length; i++)
            {
                LODGroup group = groups[i];
                if (group == null || group.lodCount <= 0) continue;

                int clamped = lodLevel == -1
                    ? -1
                    : Mathf.Clamp(lodLevel, 0, group.lodCount - 1);
                group.ForceLOD(clamped);
            }
        }
        else
        {
            switch (lodLevel)
            {
                case 0:
                    QualitySettings.lodBias = 2.0f;
                    break;
                case 1:
                    QualitySettings.lodBias = 1.0f;
                    break;
                case 2:
                    QualitySettings.lodBias = 0.4f;
                    break;
                default:
                    QualitySettings.lodBias = originalLodBias;
                    break;
            }
        }
    }

    private void RestoreLOD(LODGroup[] groups)
    {
        if (groups != null)
        {
            for (int i = 0; i < groups.Length; i++)
            {
                if (groups[i] != null)
                {
                    groups[i].ForceLOD(-1);
                }
            }
        }

        QualitySettings.lodBias = originalLodBias;
    }

    private void ExportComparisonSummary(List<PerformanceSummary> results)
    {
        StringBuilder csv = new StringBuilder();
        csv.AppendLine("lod_level,avg_fps,one_percent_low_fps,min_fps,avg_frame_time_ms,peak_memory_mb,avg_draw_calls,avg_triangles");

        StringBuilder mdTable = new StringBuilder();
        mdTable.AppendLine("\n=== HASIL LOD BENCHMARK (Siap copy ke docs/performance_report.md) ===");
        mdTable.AppendLine("| LOD Level | Avg FPS | 1% Low FPS | Min FPS | Frame Time (ms) | Peak RAM (MB) | Avg Draw Calls | Avg Triangles |");
        mdTable.AppendLine("| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: |");

        for (int i = 0; i < results.Count; i++)
        {
            PerformanceSummary r = results[i];

            csv.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "{0},{1:F2},{2:F2},{3:F2},{4:F2},{5:F2},{6:F1},{7:F0}",
                r.Scenario, r.AvgFPS, r.OnePercentLowFPS, r.MinFPS,
                r.AvgFrameTimeMs, r.PeakMemoryMB, r.AvgDrawCalls, r.AvgTriangles
            ));

            mdTable.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "| {0} | {1:F1} | {2:F1} | {3:F1} | {4:F2} | {5:F1} | {6:F0} | {7:N0} |",
                r.Scenario, r.AvgFPS, r.OnePercentLowFPS, r.MinFPS,
                r.AvgFrameTimeMs, r.PeakMemoryMB, r.AvgDrawCalls, r.AvgTriangles
            ));
        }

        string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string filePath = Path.Combine(recorder.GetOutputDirectory(), $"lod_benchmark_summary_{timestamp}.csv");
        File.WriteAllText(filePath, csv.ToString(), Encoding.UTF8);

        Debug.Log(mdTable.ToString() + $"\nRingkasan CSV disimpan di: {filePath}");
    }
}
