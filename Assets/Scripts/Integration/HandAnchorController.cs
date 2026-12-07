using UnityEngine;

/// <summary>
/// Maps the normalized wrist position returned by Python onto a plane in front
/// of the Vuforia ARCamera. The hologram parent follows this transform.
/// </summary>
public sealed class HandAnchorController : MonoBehaviour
{
    [SerializeField] private Camera arCamera;
    [SerializeField, Min(0.1f)] private float distanceFromCamera = 1.5f;
    [SerializeField] private bool mirrorHorizontal;
    [SerializeField, Min(0f)] private float followSpeed = 18f;

    private Vector2 viewportPosition;

    public bool HasPosition { get; private set; }

    private void Awake()
    {
        if (arCamera == null)
            arCamera = Camera.main;
    }

    public bool SetHandPosition(float[] normalizedPosition)
    {
        if (arCamera == null || normalizedPosition == null || normalizedPosition.Length != 2 ||
            !IsFinite(normalizedPosition[0]) || !IsFinite(normalizedPosition[1]))
            return false;

        float x = Mathf.Clamp01(normalizedPosition[0]);
        float y = Mathf.Clamp01(normalizedPosition[1]);
        return SetViewportPosition(mirrorHorizontal ? 1f - x : x, 1f - y);
    }

    /// <summary>Places keyboard fallback holograms at the center of the AR view.</summary>
    public bool SetFallbackPosition()
    {
        return SetViewportPosition(0.5f, 0.5f);
    }

    public void ClearPosition()
    {
        HasPosition = false;
    }

    private bool SetViewportPosition(float x, float y)
    {
        if (arCamera == null)
            return false;

        viewportPosition = new Vector2(x, y);
        if (!HasPosition)
            transform.position = WorldPosition();
        HasPosition = true;
        return true;
    }

    private void LateUpdate()
    {
        if (!HasPosition || arCamera == null)
            return;

        float blend = followSpeed <= 0f ? 1f : 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, WorldPosition(), blend);
        transform.rotation = arCamera.transform.rotation;
    }

    private Vector3 WorldPosition()
    {
        return arCamera.ViewportToWorldPoint(
            new Vector3(viewportPosition.x, viewportPosition.y, distanceFromCamera));
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
