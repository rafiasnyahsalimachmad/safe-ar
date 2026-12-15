using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(PerformanceRecorder))]
public sealed class PerformanceHUD : MonoBehaviour
{
    [SerializeField] private bool visibleOnStart;

    private PerformanceRecorder recorder;
    private LODBenchmark benchmark;
    private bool visible;

    private void Awake()
    {
        recorder = GetComponent<PerformanceRecorder>();
        benchmark = GetComponent<LODBenchmark>();
        visible = visibleOnStart;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F8))
            visible = !visible;
    }

    private void OnGUI()
    {
        if (!visible || Event.current.type != EventType.Repaint)
            return;

        float width = Mathf.Max(0f, Mathf.Min(360f, Screen.width - 24f));
        const float panelHeight = 104f;
        float bottomMargin = Mathf.Max(82f, Screen.height * 0.105f);
        var panel = new Rect(Screen.width - width - 12f, Screen.height - panelHeight - bottomMargin, width, panelHeight);
        GUI.Box(panel, "Performa SAFE-AR");
        double? ms = recorder.DisplayMilliseconds;
        string timing = ms.HasValue ? $"{ms.Value:F2} ms   |   {1000 / ms.Value:F1} FPS" : "Menunggu sampel frame";
        string count = recorder.LastTriangles.HasValue ? recorder.LastTriangles.Value.ToString("N0") : "N/A";
        GUI.Label(new Rect(panel.x + 10, panel.y + 23, width - 20, 20), timing);
        GUI.Label(new Rect(panel.x + 10, panel.y + 42, width - 20, 20),
            $"Segitiga render  {count} / {PerformanceRecorder.TriangleBudget:N0}");
        if (benchmark != null)
            GUI.Label(new Rect(panel.x + 10, panel.y + 61, width - 20, 20), benchmark.Status);
        GUI.Label(new Rect(panel.x + 10, panel.y + 79, width - 20, 20), "F7  Uji LOD    F8  Tutup panel");
    }
}
