using UnityEngine;

/// <summary>Menghubungkan antarmuka scene utama dengan lapis integrasi S.A.F.E. AR.</summary>
public sealed class SafeARUIBridge : MonoBehaviour
{
    [SerializeField] private GestureReceiver receiver;
    [SerializeField] private GestureStateManager gestureState;
    [SerializeField] private HologramManager holograms;
    [SerializeField] private Camera arCamera;
    [SerializeField] private HologramAnimationController statusPrefab;

    private const float PanelDistanceMeters = 1.5f;
    private const float MaxPanelWidthMeters = 0.56f;
    private const float MaxPanelHeightMeters = 0.36f;
    private const float MaxPanelViewportWidthFraction = 0.32f;
    private const float MaxPanelViewportHeightFraction = 0.38f;
    private const float RightViewportMarginFraction = 0.025f;
    private const float MinPanelScale = 0.00075f;
    private const float MaxPanelScale = 0.00115f;
    private const float ButtonHeightUnits = 72f;

    private GestureInfoPanel infoPanel;
    private TrackingStatusUI statusHud;
    private ARPanelAnchor panelAnchor;
    private HologramAnimationController statusAnimator;
    private int lastScreenWidth;
    private int lastScreenHeight;
    private float lastProjM00;
    private float lastProjM11;
    private bool panelFitted;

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
            // Keep the world-space panel at a safe world position inside the active camera frustum; only holograms follow the hand.
            panelAnchor.SetAnchorTarget(null);
            var canvas = panelAnchor.GetComponent<Canvas>();
            if (canvas != null) canvas.worldCamera = arCamera;
            FitPanelToCameraFrustum();
            panelAnchor.SetTrackingActive(false);
        }

        if (receiver != null) receiver.GestureUpdated += OnGestureUpdated;
        if (gestureState != null) gestureState.SignalChanged += OnSignalChanged;

        if (receiver == null || gestureState == null || infoPanel == null || statusHud == null)
            Debug.LogWarning("SAFE-AR: UI belum terhubung lengkap ke scene utama.");
    }

    private void LateUpdate()
    {
        if (panelAnchor == null || arCamera == null) return;

        Matrix4x4 proj = arCamera.projectionMatrix;
        if (!panelFitted
            || Screen.width != lastScreenWidth
            || Screen.height != lastScreenHeight
            || Mathf.Abs(proj.m00 - lastProjM00) > 0.001f
            || Mathf.Abs(proj.m11 - lastProjM11) > 0.001f)
        {
            FitPanelToCameraFrustum();
        }
    }

    private void FitPanelToCameraFrustum()
    {
        if (panelAnchor == null || arCamera == null) return;
        if (arCamera.pixelWidth <= 0 || arCamera.pixelHeight <= 0) return;

        var panelRect = panelAnchor.GetComponent<RectTransform>();
        if (panelRect == null || panelRect.rect.width <= 1f || panelRect.rect.height <= 1f) return;

        Vector3 centerWorld = arCamera.ViewportToWorldPoint(new Vector3(0.5f, 0.5f, PanelDistanceMeters));
        Vector3 rightEdgeWorld = arCamera.ViewportToWorldPoint(new Vector3(1f, 0.5f, PanelDistanceMeters));
        Vector3 topEdgeWorld = arCamera.ViewportToWorldPoint(new Vector3(0.5f, 1f, PanelDistanceMeters));

        float halfFrustumW = Vector3.Distance(centerWorld, rightEdgeWorld);
        float halfFrustumH = Vector3.Distance(centerWorld, topEdgeWorld);
        if (halfFrustumW < 0.1f || halfFrustumH < 0.1f) return;

        float fullFrustumW = halfFrustumW * 2f;
        float fullFrustumH = halfFrustumH * 2f;

        float targetW = Mathf.Min(MaxPanelWidthMeters, fullFrustumW * MaxPanelViewportWidthFraction);
        float targetH = Mathf.Min(MaxPanelHeightMeters, fullFrustumH * MaxPanelViewportHeightFraction);
        float fittedScale = Mathf.Min(targetW / panelRect.rect.width, targetH / panelRect.rect.height);

        // Pastikan tombol terkecil (tinggi 72 unit UI) selalu >= 2,25 derajat pada jarak panel.
        float minAngleScale = (2f * (PanelDistanceMeters + 0.15f) * Mathf.Tan(1.125f * Mathf.Deg2Rad)) / ButtonHeightUnits;
        float finalScale = Mathf.Clamp(fittedScale, Mathf.Max(MinPanelScale, minAngleScale), MaxPanelScale);

        panelAnchor.SetBaseScale(Vector3.one * finalScale);

        float panelHalfW = panelRect.rect.width * finalScale * 0.5f;
        float panelHalfH = panelRect.rect.height * finalScale * 0.5f;
        float marginX = fullFrustumW * RightViewportMarginFraction;
        float maxSafeX = Mathf.Max(0f, halfFrustumW - marginX - panelHalfW);
        float desiredX = Mathf.Max(0.35f + panelHalfW + 0.04f, halfFrustumW * 0.52f);
        float localX = Mathf.Min(desiredX, maxSafeX);

        float maxSafeY = Mathf.Max(0.08f, halfFrustumH * 0.80f - panelHalfH);
        float localY = Mathf.Clamp(halfFrustumH * 0.38f, 0.08f, maxSafeY);

        Vector3 rightAxis = (rightEdgeWorld - centerWorld).normalized;
        Vector3 upAxis = (topEdgeWorld - centerWorld).normalized;
        Vector3 worldPos = centerWorld + rightAxis * localX + upAxis * localY;
        panelAnchor.SetWorldPosition(worldPos);

        Matrix4x4 proj = arCamera.projectionMatrix;
        lastScreenWidth = Screen.width;
        lastScreenHeight = Screen.height;
        lastProjM00 = proj.m00;
        lastProjM11 = proj.m11;
        panelFitted = true;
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

        if (data == null)
        {
            if (statusAnimator != null) statusAnimator.SetTrackingLost(true);
            if (infoPanel != null) infoPanel.SetDisconnected();
            if (statusHud != null) statusHud.UpdateFromPrediction(false, "", 0f, 0.6f, false);
            return;
        }

        if (!data.tracking)
        {
            if (statusAnimator != null) statusAnimator.SetTrackingLost(true);
            if (infoPanel != null) infoPanel.SetTrackingLost();
            if (statusHud != null) statusHud.UpdateFromPrediction(false, "", 0f, 0.6f, true);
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
            float rawConf = Mathf.Clamp01(data.confidence);
            bool isLowConfidence = data.status == "LOW_CONFIDENCE" || (rawConf > 0.001f && rawConf < 0.6f);
            int pct = Mathf.RoundToInt(rawConf * 100f);

            if (infoPanel != null)
                infoPanel.UpdateGestureInfo(data.gesture, rawConf, true, 0.6f);

            if (statusHud != null)
            {
                if (isLowConfidence)
                {
                    statusHud.SetState(
                        TrackingStatusUI.TrackingState.LowConfidence,
                        $"Keyakinan rendah ({pct}%). Tahan pose jari lebih jelas atau tekan 1-5.");
                }
                else
                {
                    statusHud.SetState(
                        TrackingStatusUI.TrackingState.Detecting,
                        pct > 0
                            ? $"Menstabilkan pembacaan gestur ({pct}%)..."
                            : "Tangan terdeteksi, sedang menstabilkan pembacaan gestur...");
                }
            }
        }
    }

    private void ShowSignal(string label, float confidence, bool fallback)
    {
        if (infoPanel != null)
            infoPanel.UpdateGestureInfo(label, confidence, true, 0.6f,
                fallback ? "Cadangan Papan Ketik" : "Pelacakan Gestur");
        if (statusHud != null)
            statusHud.UpdateFromPrediction(true, label, confidence);
    }

}
