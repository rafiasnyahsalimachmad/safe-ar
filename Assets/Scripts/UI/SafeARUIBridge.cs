using UnityEngine;

/// <summary>Connects Muthia's scene UI to the Python/Vuforia integration.</summary>
public sealed class SafeARUIBridge : MonoBehaviour
{
    [SerializeField] private GestureReceiver receiver;
    [SerializeField] private GestureStateManager gestureState;
    [SerializeField] private HologramManager holograms;
    [SerializeField] private Camera arCamera;
    [SerializeField] private HologramAnimationController statusPrefab;

    private GestureInfoPanel infoPanel;
    private TrackingStatusUI statusHud;
    private ARPanelAnchor panelAnchor;
    private HologramAnimationController statusAnimator;

    private void Start()
    {
        if (receiver == null) receiver = FindObjectOfType<GestureReceiver>();
        if (gestureState == null) gestureState = FindObjectOfType<GestureStateManager>();
        if (holograms == null) holograms = FindObjectOfType<HologramManager>();
        if (arCamera == null) arCamera = Camera.main;

        statusAnimator = FindObjectOfType<HologramAnimationController>();
#if UNITY_EDITOR
        // Unity can restore an unsaved scene backup after script reload. That backup may
        // predate the serialized prefab reference in mainscene.unity.
        if (statusAnimator == null && statusPrefab == null)
            statusPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<HologramAnimationController>(
                "Assets/Prefabs/Holograms/HologramStatus.prefab");
#endif
        if (statusAnimator == null && statusPrefab != null && gestureState != null)
            statusAnimator = Instantiate(statusPrefab, gestureState.transform, false);

        if (statusAnimator != null && gestureState != null)
        {
            statusAnimator.transform.SetParent(gestureState.transform, false);
            statusAnimator.transform.localPosition = new Vector3(0f, -0.18f, 0f);
            statusAnimator.transform.localRotation = Quaternion.identity;
            statusAnimator.transform.localScale = Vector3.one * 0.4f;

            // The status marker must not catch the falling Supply Box.
            foreach (Collider ringCollider in statusAnimator.GetComponentsInChildren<Collider>(true))
                ringCollider.enabled = false;
            Debug.Log("SAFE-AR: HologramStatus terpasang di HandAnchor.");
        }
        else
            Debug.LogError($"SAFE-AR: HologramStatus belum terpasang di mainscene. prefab={statusPrefab != null}, gestureState={gestureState != null}");

        infoPanel = FindObjectOfType<GestureInfoPanel>();
        panelAnchor = FindObjectOfType<ARPanelAnchor>();
        var clearButton = FindObjectOfType<ClearSignalButton>();
        var releaseButton = FindObjectOfType<ReleaseButtonUI>();
        var keyboard = FindObjectOfType<KeyboardFallback>();
        var onboarding = FindObjectOfType<OnboardingUI>();
        var feedback = FindObjectOfType<GestureFeedbackController>();
        var hudObject = GameObject.Find("TrackingStatusHUD");
        statusHud = hudObject != null ? hudObject.GetComponent<TrackingStatusUI>() : null;

        if (clearButton != null) clearButton.SetGestureStateManager(gestureState);
        if (releaseButton != null) releaseButton.SetSupplyBoxController(holograms);
        if (keyboard != null)
        {
            keyboard.SetGestureStateManager(gestureState);
            keyboard.BindReferences(infoPanel, clearButton, releaseButton, onboarding, statusHud, feedback);
        }

        if (panelAnchor != null)
        {
            // Keep the world-space panel at its initial position; only holograms follow the hand.
            panelAnchor.SetAnchorTarget(null);
            var canvas = panelAnchor.GetComponent<Canvas>();
            if (canvas != null) canvas.worldCamera = arCamera;
            if (arCamera != null)
                panelAnchor.SetWorldPosition(arCamera.transform.TransformPoint(new Vector3(0.46f, 0.05f, 1.5f)));
            panelAnchor.SetTrackingActive(false);
        }

        if (receiver != null) receiver.GestureUpdated += OnGestureUpdated;
        if (gestureState != null) gestureState.SignalChanged += OnSignalChanged;

        if (receiver == null || gestureState == null || infoPanel == null || statusHud == null)
            Debug.LogWarning("SAFE-AR: UI belum terhubung lengkap ke scene utama.");
    }

    private void OnDestroy()
    {
        if (receiver != null) receiver.GestureUpdated -= OnGestureUpdated;
        if (gestureState != null) gestureState.SignalChanged -= OnSignalChanged;
    }

    private void OnSignalChanged(string label, float confidence, bool tracking, bool fallback)
    {
        if (string.IsNullOrEmpty(label))
        {
            if (statusAnimator != null) statusAnimator.ClearSignal();
            if (infoPanel != null) infoPanel.ClearDisplay();
            if (statusHud != null) statusHud.SetState(TrackingStatusUI.TrackingState.Idle);
            return;
        }

        if (statusAnimator != null)
        {
            statusAnimator.SetTrackingLost(false);
            statusAnimator.ShowRecognized(label);
        }
        ShowSignal(label, confidence, fallback);
    }

    private void OnGestureUpdated(GestureData data)
    {
        if (gestureState != null && gestureState.IsFallback) return;

        if (data == null || !data.tracking)
        {
            if (statusAnimator != null) statusAnimator.SetTrackingLost(true);
            if (infoPanel != null) infoPanel.SetTrackingLost();
            if (statusHud != null) statusHud.UpdateFromPrediction(false, "", 0f);
            return;
        }

        if (statusAnimator != null) statusAnimator.SetTrackingLost(false);

        if (gestureState != null && !string.IsNullOrEmpty(gestureState.ActiveGesture))
        {
            if (statusAnimator != null) statusAnimator.ShowRecognized(gestureState.ActiveGesture);
            ShowSignal(gestureState.ActiveGesture, gestureState.Confidence, false);
        }
        else
        {
            if (statusAnimator != null) statusAnimator.ShowDetecting();
            if (infoPanel != null) infoPanel.UpdateGestureInfo("", 0f, true);
            if (statusHud != null) statusHud.UpdateFromPrediction(true, "", 0f);
        }
    }

    private void ShowSignal(string label, float confidence, bool fallback)
    {
        if (infoPanel != null)
            infoPanel.UpdateGestureInfo(label, confidence, true, 0.6f,
                fallback ? "Fallback Keyboard" : "Python/MediaPipe");
        if (statusHud != null)
            statusHud.UpdateFromPrediction(true, label, confidence);
    }

}
