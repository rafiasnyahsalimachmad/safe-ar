using System;
using UnityEngine;

/// <summary>
/// Consumes stable Python results, chooses the visible hologram, and hides it
/// immediately when hand tracking is lost. UI can call the public fallback and
/// clear methods without knowing anything about the camera or classifier.
/// </summary>
public sealed class GestureStateManager : MonoBehaviour
{
    [SerializeField] private GestureReceiver receiver;
    [SerializeField] private HandAnchorController handAnchor;
    [SerializeField] private HologramManager hologramManager;
    [SerializeField, Range(0f, 1f)] private float minimumConfidence = 0.6f;
    [SerializeField, Min(0f)] private float uncertainHoldSeconds = 1f;

    private float lastRecognizedTime;
    private bool waitingForRecognition;
    private bool fallbackActive;
    private string clearedGesture = string.Empty;

    public string ActiveGesture { get; private set; } = string.Empty;
    public float Confidence { get; private set; }
    public bool IsTracking { get; private set; }
    public bool IsFallback => fallbackActive;

    public event Action<string, float, bool, bool> SignalChanged;

    private void Awake()
    {
        if (receiver == null)
            receiver = FindObjectOfType<GestureReceiver>();
        if (handAnchor == null)
            handAnchor = GetComponent<HandAnchorController>();
        if (hologramManager == null)
            hologramManager = GetComponent<HologramManager>();
    }

    private void OnEnable()
    {
        if (receiver != null)
            receiver.GestureUpdated += OnGestureUpdated;
        else
            Debug.LogError("SAFE-AR: GestureReceiver belum dihubungkan ke GestureStateManager.");
    }

    private void OnDisable()
    {
        if (receiver != null)
            receiver.GestureUpdated -= OnGestureUpdated;
        if (hologramManager != null)
            hologramManager.HideAll();
        if (handAnchor != null)
            handAnchor.ClearPosition();
    }

    private void Update()
    {
        if (!fallbackActive && waitingForRecognition && ActiveGesture.Length > 0 &&
            Time.unscaledTime - lastRecognizedTime >= uncertainHoldSeconds)
            HideSignal();
    }

    private void OnGestureUpdated(GestureData data)
    {
        if (data == null || !data.tracking)
        {
            IsTracking = false;
            clearedGesture = string.Empty;
            if (!fallbackActive)
                HideSignal();
            return;
        }

        IsTracking = true;
        string label = Normalize(data.gesture);
        bool recognized = data.status == "RECOGNIZED" &&
                          data.confidence >= minimumConfidence && IsKnownGesture(label);

        // A keyboard fallback stays visible until a confirmed camera gesture replaces it.
        if (fallbackActive && !recognized)
            return;

        if (handAnchor == null || !handAnchor.SetHandPosition(data.hand_position))
        {
            if (!fallbackActive)
                HideSignal();
            return;
        }

        if (!recognized)
        {
            waitingForRecognition = true;
            return;
        }

        if (label == clearedGesture)
            return;
        clearedGesture = string.Empty;
        fallbackActive = false;
        waitingForRecognition = false;
        lastRecognizedTime = Time.unscaledTime;

        if (hologramManager != null && hologramManager.ShowGesture(label))
            SetSignal(label, data.confidence);
    }

    /// <summary>Called by KeyboardFallback for digit keys 1–5.</summary>
    public void SetFallbackGesture(string gestureLabel)
    {
        string label = Normalize(gestureLabel);
        if (!IsKnownGesture(label) || handAnchor == null || hologramManager == null ||
            !handAnchor.SetFallbackPosition())
            return;

        clearedGesture = string.Empty;
        fallbackActive = true;
        waitingForRecognition = false;
        if (hologramManager.ShowGesture(label))
            SetSignal(label, 1f);
    }

    /// <summary>Called by ClearSignalButton or a UnityEvent.</summary>
    public void ClearSignal()
    {
        clearedGesture = fallbackActive ? string.Empty : ActiveGesture;
        fallbackActive = false;
        HideSignal();
    }

    private void HideSignal()
    {
        if (hologramManager != null)
            hologramManager.HideAll();
        if (handAnchor != null)
            handAnchor.ClearPosition();
        waitingForRecognition = false;
        SetSignal(string.Empty, 0f);
    }

    private void SetSignal(string label, float confidence)
    {
        if (ActiveGesture == label && Mathf.Approximately(Confidence, confidence))
            return;

        ActiveGesture = label;
        Confidence = confidence;
        SignalChanged?.Invoke(label, confidence, IsTracking, fallbackActive);
    }

    private static string Normalize(string label)
    {
        return string.IsNullOrWhiteSpace(label) ? string.Empty : label.Trim().ToUpperInvariant();
    }

    private static bool IsKnownGesture(string label)
    {
        switch (label)
        {
            case "DANGER_STOP":
            case "NEED_MEDICAL":
            case "EVACUATION":
            case "SAFE":
            case "NEED_LOGISTICS":
                return true;
            default:
                return false;
        }
    }
}
