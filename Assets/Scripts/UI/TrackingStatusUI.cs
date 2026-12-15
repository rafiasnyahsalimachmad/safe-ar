using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menampilkan status pelacakan tangan dan kelayakan prediksi AI
/// (Idle, Detecting, Recognized, Low Confidence, Tracking Lost, Disconnected).
/// </summary>
public class TrackingStatusUI : MonoBehaviour
{
    public enum TrackingState
    {
        Idle,
        Detecting,
        Recognized,
        LowConfidence,
        TrackingLost,
        Disconnected
    }

    [Header("Referensi UI")]
    [SerializeField] private Text statusTitleText;
    [SerializeField] private Text statusHintText;
    [SerializeField] private Image statusDotImage;
    [SerializeField] private Image statusBadgeImage;

    [Header("Warna Status")]
    [SerializeField] private Color idleColor = new Color(0.498f, 0.549f, 0.553f, 1f);          // #7F8C8D
    [SerializeField] private Color detectingColor = new Color(0.161f, 0.502f, 0.725f, 1f);     // #2980B9
    [SerializeField] private Color recognizedColor = new Color(0.153f, 0.682f, 0.376f, 1f);    // #27AE60
    [SerializeField] private Color lowConfidenceColor = new Color(0.953f, 0.612f, 0.071f, 1f); // #F39C12
    [SerializeField] private Color lostColor = new Color(0.906f, 0.298f, 0.235f, 1f);          // #E74C3C

    [Header("Animasi Indikator")]
    [SerializeField] private float pulseSpeed = 3.2f;

    public TrackingState CurrentState { get; private set; } = TrackingState.Idle;
    public event Action<TrackingState> OnTrackingStateChanged;

    private Color activeStatusColor;

    private void Awake()
    {
        activeStatusColor = idleColor;
        ApplyVisuals(CurrentState, null);
    }

    private void Update()
    {
        if (statusDotImage == null)
        {
            return;
        }

        bool shouldPulse = CurrentState == TrackingState.Detecting
                           || CurrentState == TrackingState.LowConfidence
                           || CurrentState == TrackingState.TrackingLost;

        Color c = activeStatusColor;
        c.a = shouldPulse
            ? Mathf.Lerp(0.35f, 1f, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed))
            : 1f;
        statusDotImage.color = c;
    }

    /// <summary>
    /// Memperbarui status tracking secara langsung berdasarkan hasil prediksi Python.
    /// </summary>
    public void UpdateFromPrediction(
        bool isTracking,
        string gestureLabel,
        float confidence,
        float confidenceThreshold = 0.6f,
        bool isConnected = true)
    {
        int pct = Mathf.RoundToInt(Mathf.Clamp01(confidence) * 100f);

        if (!isConnected)
        {
            SetState(TrackingState.Disconnected, "Layanan deteksi terputus. Gunakan tombol 1-5 sebagai cadangan.");
            return;
        }

        if (!isTracking)
        {
            SetState(TrackingState.TrackingLost, "Tangan tidak terdeteksi. Arahkan ulang tangan atau tekan 1-5.");
            return;
        }

        if (string.IsNullOrWhiteSpace(gestureLabel))
        {
            if (confidence > 0.001f && confidence < confidenceThreshold)
            {
                SetState(
                    TrackingState.LowConfidence,
                    $"Keyakinan rendah ({pct}%). Tahan pose jari lebih jelas atau tekan 1-5.");
            }
            else
            {
                SetState(
                    TrackingState.Detecting,
                    pct > 0
                        ? $"Menstabilkan pembacaan gestur ({pct}%)..."
                        : "Tangan terdeteksi, sedang menstabilkan pembacaan gestur...");
            }
            return;
        }

        if (confidence < confidenceThreshold)
        {
            SetState(
                TrackingState.LowConfidence,
                $"Keyakinan rendah ({pct}%). Tahan pose jari lebih jelas atau tekan 1-5.");
            return;
        }

        string displayName = GestureInfoPanel.TryGetMetadata(gestureLabel, out GestureInfoPanel.GestureMetadata meta)
            ? meta.DisplayTitle
            : gestureLabel;

        SetState(
            TrackingState.Recognized,
            $"Sinyal {displayName} aktif ({pct}%).");
    }

    /// <summary>
    /// Mengubah status tracking dan memancarkan event jika berubah.
    /// </summary>
    public void SetState(TrackingState newState, string customDetail = null)
    {
        bool changed = CurrentState != newState;
        CurrentState = newState;
        ApplyVisuals(newState, customDetail);

        if (changed)
        {
            OnTrackingStateChanged?.Invoke(newState);
        }
    }

    public void BindReferences(Text titleText, Text hintText, Image dotImage, Image badgeImage)
    {
        statusTitleText = titleText;
        statusHintText = hintText;
        statusDotImage = dotImage;
        statusBadgeImage = badgeImage;
        ApplyVisuals(CurrentState, null);
    }

    private void ApplyVisuals(TrackingState state, string customDetail)
    {
        string title;
        string defaultHint;

        switch (state)
        {
            case TrackingState.Detecting:
                title = "MENDETEKSI";
                defaultHint = "Tangan terdeteksi, sedang menstabilkan pembacaan gestur...";
                activeStatusColor = detectingColor;
                break;

            case TrackingState.Recognized:
                title = "TERKONFIRMASI";
                defaultHint = "Gestur stabil dan sinyal aktif.";
                activeStatusColor = recognizedColor;
                break;

            case TrackingState.LowConfidence:
                title = "KEYAKINAN RENDAH";
                defaultHint = "Keyakinan prediksi masih di bawah ambang batas.";
                activeStatusColor = lowConfidenceColor;
                break;

            case TrackingState.TrackingLost:
                title = "TANGAN HILANG";
                defaultHint = "Tangan keluar dari area baca. Posisikan ulang tangan atau tekan 1-5.";
                activeStatusColor = lostColor;
                break;

            case TrackingState.Disconnected:
                title = "TERPUTUS";
                defaultHint = "Layanan deteksi tidak terhubung. Mode cadangan tombol 1-5 siap dipakai.";
                activeStatusColor = lostColor;
                break;

            default:
                title = "SIAP MEMINDAI";
                defaultHint = "Tunjukkan 1 dari 5 gestur tangan, atau tekan tombol 1-5.";
                activeStatusColor = idleColor;
                break;
        }

        if (statusTitleText != null)
        {
            statusTitleText.text = title;
        }

        if (statusHintText != null)
        {
            statusHintText.text = string.IsNullOrWhiteSpace(customDetail) ? defaultHint : customDetail;
        }

        if (statusDotImage != null)
        {
            statusDotImage.color = activeStatusColor;
        }

        if (statusBadgeImage != null)
        {
            Color badgeColor = activeStatusColor;
            badgeColor.a = 0.24f;
            statusBadgeImage.color = badgeColor;
        }
    }
}
