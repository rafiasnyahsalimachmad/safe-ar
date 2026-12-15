using UnityEngine;

/// <summary>
/// Menempatkan World Space Canvas secara spasial relatif terhadap jangkar tangan/hologram
/// (bukan head-locked) serta menjaga ukuran sudut target interaktif minimal >= 2 derajat.
/// </summary>
public class ARPanelAnchor : MonoBehaviour
{
    [Header("Jangkar Spasial")]
    [SerializeField] private Transform anchorTarget;
    [SerializeField] private Camera targetCamera;
    [SerializeField] private Vector3 spatialOffset = new Vector3(0.28f, 0.14f, 0f);
    [SerializeField] private bool offsetInTargetSpace = false;

    [Header("Gerak & Orientasi")]
    [SerializeField] private float followSpeed = 10f;
    [SerializeField] private bool billboardToCamera = true;
    [SerializeField] private bool yawOnlyBillboard = false;
    [SerializeField] private float billboardSmoothSpeed = 10f;
    [SerializeField] private bool holdPositionWhenTrackingLost = true;

    [Header("Jaminan Ukuran Sudut Minimum (>= 2 Derajat)")]
    [SerializeField] private RectTransform[] interactiveTargets;
    [SerializeField] private bool maintainMinAngularSize = true;
    [SerializeField] private float minAngularSizeDegrees = 2.2f;
    [SerializeField] private float minScaleMultiplier = 1f;
    [SerializeField] private float maxScaleMultiplier = 2.5f;

    public bool IsTrackingActive { get; private set; } = true;
    public Transform AnchorTarget => anchorTarget;

    private Vector3 baseLocalScale = Vector3.one;
    private Vector3 lastValidWorldPosition;
    private bool hasValidPosition;

    private void Awake()
    {
        baseLocalScale = transform.localScale;
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }

        lastValidWorldPosition = transform.position;
        hasValidPosition = true;
    }

    private void LateUpdate()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }

        UpdateSpatialPosition();
        UpdateBillboardOrientation();
        EnforceMinimumAngularSize();
    }

    public void SetAnchorTarget(Transform target)
    {
        anchorTarget = target;
        if (anchorTarget != null)
        {
            lastValidWorldPosition = ComputeTargetWorldPosition();
            hasValidPosition = true;
        }
    }

    public void SetTrackingActive(bool isTracking)
    {
        IsTrackingActive = isTracking;
        if (isTracking && anchorTarget != null)
        {
            lastValidWorldPosition = ComputeTargetWorldPosition();
            hasValidPosition = true;
        }
    }

    public void SetWorldPosition(Vector3 worldPos)
    {
        lastValidWorldPosition = worldPos;
        hasValidPosition = true;
        transform.position = worldPos;
    }

    public void SetBaseScale(Vector3 newBaseScale)
    {
        if (newBaseScale.x <= 0f || newBaseScale.y <= 0f || newBaseScale.z <= 0f)
        {
            return;
        }

        baseLocalScale = newBaseScale;
        transform.localScale = newBaseScale;
    }

    public void SetInteractiveTargets(RectTransform[] targets)
    {
        interactiveTargets = targets;
    }

    /// <summary>
    /// Menghitung ukuran sudut (derajat) objek fisik berdiameter/tinggi s pada jarak d dari kamera:
    /// theta = 2 * atan(s / (2 * d)) * rad2deg.
    /// </summary>
    public static float CalculateAngularSizeDegrees(float physicalSizeMeters, float distanceMeters)
    {
        if (physicalSizeMeters <= 0f || distanceMeters <= 0.001f)
        {
            return 0f;
        }

        return 2f * Mathf.Atan(physicalSizeMeters / (2f * distanceMeters)) * Mathf.Rad2Deg;
    }

    /// <summary>
    /// Mengembalikan ukuran sudut terkecil (derajat) dari seluruh target interaktif yang dapat dipilih.
    /// </summary>
    public float GetSmallestTargetAngularSizeDegrees()
    {
        Camera cam = targetCamera != null ? targetCamera : Camera.main;
        if (cam == null || interactiveTargets == null || interactiveTargets.Length == 0)
        {
            return 0f;
        }

        float smallestAngle = float.MaxValue;
        Vector3[] corners = new Vector3[4];

        for (int i = 0; i < interactiveTargets.Length; i++)
        {
            RectTransform rt = interactiveTargets[i];
            if (rt == null || !rt.gameObject.activeInHierarchy)
            {
                continue;
            }

            rt.GetWorldCorners(corners);
            float widthMeters = Vector3.Distance(corners[0], corners[3]);
            float heightMeters = Vector3.Distance(corners[0], corners[1]);
            float limitingDimension = Mathf.Min(widthMeters, heightMeters);

            Vector3 center = (corners[0] + corners[2]) * 0.5f;
            float distance = Vector3.Distance(cam.transform.position, center);

            float angle = CalculateAngularSizeDegrees(limitingDimension, distance);
            if (angle > 0f && angle < smallestAngle)
            {
                smallestAngle = angle;
            }
        }

        return smallestAngle == float.MaxValue ? 0f : smallestAngle;
    }

    private Vector3 ComputeTargetWorldPosition()
    {
        if (anchorTarget == null)
        {
            return lastValidWorldPosition;
        }

        return offsetInTargetSpace
            ? anchorTarget.TransformPoint(spatialOffset)
            : anchorTarget.position + spatialOffset;
    }

    private void UpdateSpatialPosition()
    {
        if (anchorTarget != null && (IsTrackingActive || !holdPositionWhenTrackingLost))
        {
            lastValidWorldPosition = ComputeTargetWorldPosition();
            hasValidPosition = true;
        }

        if (!hasValidPosition)
        {
            return;
        }

        float t = 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime);
        transform.position = Vector3.Lerp(transform.position, lastValidWorldPosition, t);
    }

    private void UpdateBillboardOrientation()
    {
        if (!billboardToCamera || targetCamera == null)
        {
            return;
        }

        Vector3 direction = transform.position - targetCamera.transform.position;
        if (yawOnlyBillboard)
        {
            direction.y = 0f;
        }

        if (direction.sqrMagnitude < 0.0001f)
        {
            return;
        }

        Quaternion targetRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        float t = 1f - Mathf.Exp(-billboardSmoothSpeed * Time.unscaledDeltaTime);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, t);
    }

    private void EnforceMinimumAngularSize()
    {
        if (!maintainMinAngularSize || targetCamera == null || interactiveTargets == null || interactiveTargets.Length == 0)
        {
            return;
        }

        float currentSmallestAngle = GetSmallestTargetAngularSizeDegrees();
        if (currentSmallestAngle <= 0f)
        {
            return;
        }

        float currentMultiplier = transform.localScale.x / Mathf.Max(0.00001f, baseLocalScale.x);
        float desiredMultiplier = currentMultiplier * (minAngularSizeDegrees / currentSmallestAngle);
        float clampedMultiplier = Mathf.Clamp(desiredMultiplier, minScaleMultiplier, maxScaleMultiplier);
        transform.localScale = baseLocalScale * clampedMultiplier;
    }

    private void OnDrawGizmosSelected()
    {
        if (anchorTarget == null)
        {
            return;
        }

        Vector3 targetPos = offsetInTargetSpace
            ? anchorTarget.TransformPoint(spatialOffset)
            : anchorTarget.position + spatialOffset;

        Gizmos.color = new Color(0.153f, 0.682f, 0.376f, 0.9f);
        Gizmos.DrawLine(anchorTarget.position, targetPos);
        Gizmos.DrawWireSphere(targetPos, 0.025f);
    }
}
