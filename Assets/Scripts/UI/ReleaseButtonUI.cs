using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Tombol RELEASE khusus untuk gestur NEED_LOGISTICS (Supply Box).
/// Tombol ini hanya aktif dan tampil saat Supply Box sedang aktif, dan mengirim aksi RELEASE
/// ke SupplyBoxController milik Hikari.
/// </summary>
public class ReleaseButtonUI : MonoBehaviour
{
    private const string DefaultRequiredGesture = "NEED_LOGISTICS";

    [Header("Aturan Aktivasi Khusus Supply Box")]
    [SerializeField] private string requiredGestureLabel = DefaultRequiredGesture;
    [SerializeField] private bool hideWhenUnavailable = true;

    [Header("Referensi Tombol")]
    [SerializeField] private Button button;
    [SerializeField] private Text buttonLabelText;
    [SerializeField] private Graphic buttonGraphic;
    [SerializeField] private GameObject visualRoot;

    [Header("Integrasi ke SupplyBoxController (Hikari)")]
    [SerializeField] private MonoBehaviour supplyBoxControllerTarget;
    [SerializeField] private string releaseMethodName = "Release";
    [SerializeField] private UnityEvent onReleaseSupplyBox;

    [Header("Fallback Uji Mandiri (Opsional)")]
    [SerializeField] private Rigidbody fallbackSupplyBoxBody;
    [SerializeField] private GestureFeedbackController feedbackController;

    public bool CanRelease { get; private set; }
    public bool IsReleased { get; private set; }

    public event Action OnReleaseRequested;

    private string activeGesture = string.Empty;

    private void Reset()
    {
        button = GetComponent<Button>();
        buttonGraphic = GetComponent<Graphic>();
        visualRoot = gameObject;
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

        if (visualRoot == null)
        {
            visualRoot = gameObject;
        }

        RefreshVisualState();
    }

    private void OnEnable()
    {
        if (button != null)
        {
            button.onClick.AddListener(TriggerRelease);
        }
    }

    private void OnDisable()
    {
        if (button != null)
        {
            button.onClick.RemoveListener(TriggerRelease);
        }
    }

    /// <summary>
    /// Menampilkan dan mengaktifkan tombol RELEASE hanya ketika gestur aktif adalah NEED_LOGISTICS.
    /// </summary>
    public void SetActiveGesture(string gestureLabel)
    {
        string normalized = string.IsNullOrWhiteSpace(gestureLabel)
            ? string.Empty
            : gestureLabel.Trim().ToUpperInvariant();

        if (normalized != activeGesture)
        {
            activeGesture = normalized;
            if (normalized != requiredGestureLabel)
            {
                IsReleased = false;
            }
        }

        CanRelease = activeGesture == requiredGestureLabel && !IsReleased;
        RefreshVisualState();
    }

    /// <summary>
    /// Memicu aksi RELEASE untuk menjatuhkan Supply Box melalui SupplyBoxController.
    /// </summary>
    public void TriggerRelease()
    {
        if (!CanRelease || IsReleased)
        {
            return;
        }

        IsReleased = true;
        CanRelease = false;

        if (feedbackController != null)
        {
            feedbackController.PlayReleaseFeedback(transform, buttonGraphic);
        }

        OnReleaseRequested?.Invoke();
        onReleaseSupplyBox?.Invoke();

        if (supplyBoxControllerTarget != null && !string.IsNullOrEmpty(releaseMethodName))
        {
            supplyBoxControllerTarget.SendMessage(releaseMethodName, SendMessageOptions.DontRequireReceiver);
        }
        else if (fallbackSupplyBoxBody != null)
        {
            fallbackSupplyBoxBody.isKinematic = false;
            fallbackSupplyBoxBody.useGravity = true;
        }

        RefreshVisualState();
    }

    /// <summary>
    /// Mengatur ulang status RELEASE saat sinyal dibatalkan atau Supply Box di-reset.
    /// </summary>
    public void ResetReleaseState()
    {
        activeGesture = string.Empty;
        IsReleased = false;
        CanRelease = false;
        RefreshVisualState();
    }

    public void SetSupplyBoxController(MonoBehaviour controller)
    {
        supplyBoxControllerTarget = controller;
    }

    public void SetFallbackSupplyBody(Rigidbody body)
    {
        fallbackSupplyBoxBody = body;
    }

    public void BindReferences(
        Button targetButton,
        Text labelText,
        Graphic graphic,
        GameObject rootObject,
        GestureFeedbackController feedback)
    {
        if (button != null && isActiveAndEnabled)
        {
            button.onClick.RemoveListener(TriggerRelease);
        }

        button = targetButton;
        buttonLabelText = labelText;
        buttonGraphic = graphic;
        visualRoot = rootObject != null ? rootObject : gameObject;
        feedbackController = feedback;

        if (button != null && isActiveAndEnabled)
        {
            button.onClick.AddListener(TriggerRelease);
        }

        RefreshVisualState();
    }

    private void RefreshVisualState()
    {
        bool isLogisticsActive = activeGesture == requiredGestureLabel;

        if (hideWhenUnavailable && visualRoot != null && visualRoot != gameObject)
        {
            visualRoot.SetActive(isLogisticsActive);
        }
        else if (hideWhenUnavailable && visualRoot == gameObject && button != null)
        {
            // Bila komponen menempel di objek tombol yang sama, nonaktifkan grafik & interaksi agar skrip tetap aktif.
            if (buttonGraphic != null)
            {
                buttonGraphic.enabled = isLogisticsActive;
            }

            if (buttonLabelText != null)
            {
                buttonLabelText.enabled = isLogisticsActive;
            }
        }

        if (button != null)
        {
            button.interactable = isLogisticsActive && !IsReleased;
        }

        if (buttonLabelText != null)
        {
            buttonLabelText.text = IsReleased ? "SUPLAI DIJATUHKAN" : "JATUHKAN SUPLAI [R]";
        }
    }
}
