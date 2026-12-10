using System;
using System.Globalization;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class PerformanceRecorder : MonoBehaviour
{
    public const int TriangleBudget = 250000;

    public struct Window
    {
        public int Frames;
        public double Seconds;
        public int RenderSamples;
        public long TriangleSum;
        public long PeakTriangles;

        public double FrameMilliseconds => Seconds * 1000 / Frames;
        public double AverageTriangles => (double)TriangleSum / RenderSamples;
    }

    private ProfilerRecorder triangles;
    private Window window;
    private bool recording;

    public long? LastTriangles { get; private set; }
    public double? DisplayMilliseconds { get; private set; }

    private double displaySeconds;
    private int displayFrames;

    private void OnEnable()
    {
        if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
            triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", 1);
    }

    private void OnDisable()
    {
        triangles.Dispose();
        recording = false;
        LastTriangles = null;
        DisplayMilliseconds = null;
        displaySeconds = 0;
        displayFrames = 0;
    }

    private void Update()
    {
        float elapsed = Time.unscaledDeltaTime;
        if (elapsed <= 0)
            return;

        LastTriangles = triangles.Valid && triangles.Count > 0 ? triangles.LastValue : (long?)null;
        displaySeconds += elapsed;
        displayFrames++;
        if (displaySeconds >= 0.25)
        {
            DisplayMilliseconds = displaySeconds * 1000 / displayFrames;
            displaySeconds = 0;
            displayFrames = 0;
        }

        if (!recording)
            return;

        window.Seconds += elapsed;
        window.Frames++;
        if (LastTriangles.HasValue)
        {
            window.TriangleSum += LastTriangles.Value;
            window.PeakTriangles = Math.Max(window.PeakTriangles, LastTriangles.Value);
            window.RenderSamples++;
        }
    }

    public void BeginWindow()
    {
        window = default;
        recording = true;
    }

    public Window EndWindow()
    {
        recording = false;
        return window;
    }

    public static string SaveComparison(string hologram, Window before, Window after)
    {
        string utc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        string path = Path.Combine(Application.persistentDataPath, $"safe-ar-lod-{Guid.NewGuid():N}.csv");
        const string header = "timestamp_utc,hologram,phase,samples,seconds,mean_frame_ms,mean_fps," +
            "render_samples,mean_rendered_triangles,peak_rendered_triangles,triangle_budget," +
            "screen_width,screen_height,vsync,target_fps,platform,graphics_api,cpu,gpu";
        File.WriteAllLines(path, new[]
        {
            header,
            FormatRow(utc, hologram, "baseline_lod0", before),
            FormatRow(utc, hologram, "optimized_lod1", after)
        });
        return path;
    }

    private static string FormatRow(string timestamp, string hologram, string phase, Window result)
    {
        string frameMs = result.Frames > 0 ? Format(result.FrameMilliseconds) : "";
        string fps = result.Seconds > 0 ? Format(result.Frames / result.Seconds) : "";
        string meanTriangles = result.RenderSamples > 0 ? Format(result.AverageTriangles) : "";
        string peakTriangles = result.RenderSamples > 0 ? Format(result.PeakTriangles) : "";
        return string.Join(",", timestamp, Quote(hologram), phase, Format(result.Frames),
            Format(result.Seconds), frameMs, fps, Format(result.RenderSamples), meanTriangles,
            peakTriangles, Format(TriangleBudget), Format(Screen.width), Format(Screen.height),
            Format(QualitySettings.vSyncCount), Format(Application.targetFrameRate),
            Application.platform.ToString(), SystemInfo.graphicsDeviceType.ToString(),
            Quote(SystemInfo.processorType), Quote(SystemInfo.graphicsDeviceName));
    }

    private static string Format(double number) => number.ToString("0.###", CultureInfo.InvariantCulture);

    private static string Quote(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
}
