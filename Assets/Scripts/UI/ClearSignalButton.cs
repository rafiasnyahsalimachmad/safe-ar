using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Tombol CLEAR SIGNAL untuk membatalkan prediksi/sinyal aktif melalui API integrator
/// (GestureStateManager milik Rafi) tanpa mengambil alih klasifikasi AI.
/// </summary>
public class ClearSignalButton : MonoBehaviour
{
    [Header("Referensi Tombol")]
    [SerializeField] private Button button;
    [SerializeField] private Text buttonLabelText;
    [SerializeField] private Graphic buttonGraphic;
    [SerializeField] private float cooldownSeconds = 0.35f;

    [Header("Integrasi ke GestureStateManager (Rafi)")]
    [SerializeField] private MonoBehaviour gestureStateManagerTarget;
    [SerializeField] private string clearMethodName = "ClearSignal";
    [SerializeField] private UnityEvent onClearSignal;

    [Header("Referensi UI Lokal (Opsional / Standalone)")]
    [SerializeField] private GestureInfoPanel gestureInfoPanel;
    [SerializeField] private ReleaseButtonUI releaseButtonUI;
    [SerializeField] private TrackingStatusUI trackingStatusUI;
    [SerializeField] private GestureFeedbackController feedbackController;

    public event Action OnClearSignalRequested;

    private float lastTriggeredTime = -10f;
    private bool hasActiveSignal = true;

    private void Reset()
    {
        button = GetComponent<Button>();
        buttonGraphic = GetComponent<Graphic>();
    }

    private void Awake()
    {
        if (button == null)
        {
            button = GetComponent<Button>();
        }

        if (buttonGraphic == null && button != null)
        {
            buttonGraphic = button.targetGraphic;
        }
    }

    private void OnEnable()
    {
        if (button != null)
        {
            button.onClick.AddListener(TriggerClearSignal);
        }
    }

    private void OnDisable()
    {
        if (button != null)
        {
            button.onClick.RemoveListener(TriggerClearSignal);
        }
    }

    /// <summary>
    /// Memicu aksi CLEAR SIGNAL ke integrator dan memperbarui tampilan UI lokal.
    /// </summary>
    public void TriggerClearSignal()
    {
        if (Time.unscaledTime - lastTriggeredTime < cooldownSeconds)
        {
            return;
        }

        lastTriggeredTime = Time.unscaledTime;

        if (feedbackController != null)
        {
            feedbackController.PlayClearFeedback(transform, buttonGraphic);
        }

        OnClearSignalRequested?.Invoke();
        onClearSignal?.Invoke();

        if (gestureStateManagerTarget != null && !string.IsNullOrEmpty(clearMethodName))
        {
            gestureStateManagerTarget.SendMessage(clearMethodName, SendMessageOptions.DontRequireReceiver);
        }

        if (releaseButtonUI != null)
        {
            releaseButtonUI.ResetReleaseState();
        }

        if (gestureInfoPanel != null)
        {
            gestureInfoPanel.ClearDisplay();
        }
        else if (trackingStatusUI != null)
        {
            trackingStatusUI.SetState(TrackingStatusUI.TrackingState.Idle, "Sinyal dibatalkan. Siap memindai gestur baru.");
        }

        SetSignalActive(false);
    }

    /// <summary>
    /// Mengatur status tombol CLEAR SIGNAL sesuai ada tidaknya sinyal aktif.
    /// </summary>
    public void SetSignalActive(bool isActive)
    {
        hasActiveSignal = isActive;

        if (button != null)
        {
            button.interactable = isActive;
        }

        if (buttonLabelText != null)
        {
            buttonLabelText.text = isActive ? "BATALKAN SINYAL [C]" : "BATALKAN SINYAL";
        }
    }

    public void SetGestureStateManager(MonoBehaviour manager)
    {
        gestureStateManagerTarget = manager;
    }

    public void BindReferences(
        Button targetButton,
        Text labelText,
        Graphic graphic,
        GestureInfoPanel infoPanel,
        ReleaseButtonUI releaseUI,
        TrackingStatusUI statusUI,
        GestureFeedbackController feedback)
    {
        if (button != null && isActiveAndEnabled)
        {
            button.onClick.RemoveListener(TriggerClearSignal);
        }

        button = targetButton;
        buttonLabelText = labelText;
        buttonGraphic = graphic;
        gestureInfoPanel = infoPanel;
        releaseButtonUI = releaseUI;
        trackingStatusUI = statusUI;
        feedbackController = feedback;

        if (button != null && isActiveAndEnabled)
        {
            button.onClick.AddListener(TriggerClearSignal);
        }

        SetSignalActive(hasActiveSignal);
    }
}
