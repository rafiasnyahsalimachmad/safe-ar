using System;
using System.Collections;
using System.IO;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(PerformanceRecorder))]
public sealed class LODBenchmark : MonoBehaviour
{
    [SerializeField] private HologramManager holograms;
    [SerializeField, Min(0.25f)] private float warmupSeconds = 1;
    [SerializeField, Min(1)] private float sampleSeconds = 5;

    private PerformanceRecorder recorder;
    private LODGroup activeGroup;
    private Coroutine run;

    public string Status { get; private set; } = "Aktifkan Beacon (1) atau Shield (4)";

    private void Awake()
    {
        recorder = GetComponent<PerformanceRecorder>();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F7))
            StartComparison();
    }

    public bool StartComparison()
    {
        if (!isActiveAndEnabled || run != null)
            return false;

        GameObject target = holograms != null ? holograms.ActiveHologram : null;
        if (target == null || !target.TryGetComponent(out LODGroup group) || group.lodCount < 2)
        {
            Status = "Pilih Beacon (1) atau Shield (4) dulu";
            return false;
        }

        activeGroup = group;
        run = StartCoroutine(Compare(target));
        return true;
    }

    private IEnumerator Compare(GameObject target)
    {
        var results = new PerformanceRecorder.Window[2];
        var resolution = new Vector2Int(Screen.width, Screen.height);
        for (int level = 0; level < results.Length; level++)
        {
            activeGroup.ForceLOD(level);
            Status = $"LOD {level}   |   Pemanasan";
            double until = Time.realtimeSinceStartupAsDouble + warmupSeconds;
            while (Time.realtimeSinceStartupAsDouble < until && IsCaptureValid(target, resolution))
                yield return null;

            Status = $"LOD {level}   |   Merekam";
            recorder.BeginWindow();
            until = Time.realtimeSinceStartupAsDouble + sampleSeconds;
            while (Time.realtimeSinceStartupAsDouble < until && IsCaptureValid(target, resolution))
                yield return null;
            results[level] = recorder.EndWindow();

            if (!IsCaptureValid(target, resolution))
            {
                Status = "Uji batal. Sinyal atau resolusi berubah.";
                ResetComparison();
                yield break;
            }
        }

        ResetComparison();
        try
        {
            string path = PerformanceRecorder.SaveComparison(target.name, results[0], results[1]);
            Status = "Uji selesai. Lokasi CSV ada di Console.";
            Debug.Log($"SAFE-AR benchmark LOD: {path}", this);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            Status = "Gagal menyimpan CSV. Cek Console.";
            Debug.LogError($"SAFE-AR: {error.Message}", this);
        }
    }

    private bool IsCaptureValid(GameObject target, Vector2Int resolution) =>
        target != null && target.activeInHierarchy && holograms != null && holograms.ActiveHologram == target &&
        Screen.width == resolution.x && Screen.height == resolution.y;

    private void OnDisable()
    {
        if (run != null)
            StopCoroutine(run);
        ResetComparison();
    }

    private void ResetComparison()
    {
        recorder.EndWindow();
        if (activeGroup != null)
            activeGroup.ForceLOD(-1);
        activeGroup = null;
        run = null;
    }
}
