using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Panel informasi hologram World Space yang menampilkan nama gestur,
/// fungsi/makna sinyal darurat, tingkat confidence, dan status tracking.
/// </summary>
public class GestureInfoPanel : MonoBehaviour
{
    public struct GestureMetadata
    {
        public string Label;
        public string DisplayTitle;
        public string Meaning;
        public string HandPoseCue;
        public string HologramObject;
        public Color AccentColor;

        public GestureMetadata(
            string label,
            string displayTitle,
            string meaning,
            string handPoseCue,
            string hologramObject,
            Color accentColor)
        {
            Label = label;
            DisplayTitle = displayTitle;
            Meaning = meaning;
            HandPoseCue = handPoseCue;
            HologramObject = hologramObject;
            AccentColor = accentColor;
        }
    }

    [Header("Referensi Teks & Grafik Panel")]
    [SerializeField] private Text gestureLabelText;
    [SerializeField] private Text signalMeaningText;
    [SerializeField] private Text handCueText;
    [SerializeField] private Text confidenceText;
    [SerializeField] private Image confidenceFillImage;
    [SerializeField] private Image headerAccentImage;

    [Header("Komponen UI Terhubung (Opsional)")]
    [SerializeField] private TrackingStatusUI trackingStatusUI;
    [SerializeField] private ReleaseButtonUI releaseButtonUI;
    [SerializeField] private ClearSignalButton clearSignalButton;
    [SerializeField] private ARPanelAnchor panelAnchor;
    [SerializeField] private GestureFeedbackController feedbackController;

    private static readonly Color PrimaryGreen = new Color(0.153f, 0.682f, 0.376f, 1f); // #27AE60

    private static readonly Dictionary<string, GestureMetadata> Catalog =
        new Dictionary<string, GestureMetadata>
        {
            {
                "DANGER_STOP",
                new GestureMetadata(
                    "DANGER_STOP",
                    "BAHAYA / BERHENTI",
                    "Bahaya! Hentikan pergerakan segera dan amankan area sekitar.",
                    "Gestur: Buka telapak 5 jari penuh • Hologram: Suar Bahaya",
                    "Suar Bahaya",
                    new Color(0.906f, 0.298f, 0.235f, 1f)) // #E74C3C
            },
            {
                "NEED_MEDICAL",
                new GestureMetadata(
                    "NEED_MEDICAL",
                    "BUTUH BANTUAN MEDIS",
                    "Butuh pertolongan medis / kotak P3K segera di lokasi ini.",
                    "Gestur: Kepalkan seluruh jari rapat • Hologram: Kotak P3K",
                    "Kotak P3K",
                    new Color(0.902f, 0.494f, 0.133f, 1f)) // #E67E22
            },
            {
                "EVACUATION",
                new GestureMetadata(
                    "EVACUATION",
                    "EVAKUASI",
                    "Ikuti arah panah evakuasi menuju titik kumpul aman.",
                    "Gestur: Angkat 1 jari telunjuk tegak (lipat 4 jari lain) • Hologram: Panah Evakuasi",
                    "Panah Evakuasi",
                    new Color(0.945f, 0.769f, 0.059f, 1f)) // #F1C40F
            },
            {
                "SAFE",
                new GestureMetadata(
                    "SAFE",
                    "KONDISI AMAN",
                    "Area terverifikasi aman dan kondisi telah terkendali.",
                    "Gestur: Ibu jari & telunjuk melingkar (OK), 3 jari lain tegak • Hologram: Perisai Aman",
                    "Perisai Aman",
                    PrimaryGreen) // #27AE60
            },
            {
                "NEED_LOGISTICS",
                new GestureMetadata(
                    "NEED_LOGISTICS",
                    "BUTUH LOGISTIK",
                    "Kirim suplai logistik. Tekan JATUHKAN SUPLAI [R] untuk menurunkan kotak ke zona hijau.",
                    "Gestur: Angkat 3 jari (telunjuk, tengah, manis) tegak & renggang • Hologram: Kotak Suplai",
                    "Kotak Suplai",
                    new Color(0.161f, 0.502f, 0.725f, 1f)) // #2980B9
            }
        };

    public string CurrentGesture { get; private set; } = string.Empty;
    public float CurrentConfidence { get; private set; }
    public bool IsTracking { get; private set; }

    private bool lastWasRecognized;

    private void Awake()
    {
        ClearDisplay();
    }

    /// <summary>
    /// Dipanggil oleh integrator (GestureStateManager) saat menerima data prediksi atau fallback.
    /// </summary>
    public void UpdateGestureInfo(
        string gestureLabel,
        float confidence,
        bool isTracking,
        float confidenceThreshold = 0.6f,
        string sourceNote = null)
    {
        IsTracking = isTracking;
        CurrentConfidence = Mathf.Clamp01(confidence);

        if (panelAnchor != null)
        {
            panelAnchor.SetTrackingActive(isTracking);
        }

        if (trackingStatusUI != null)
        {
            trackingStatusUI.UpdateFromPrediction(isTracking, gestureLabel, CurrentConfidence, confidenceThreshold, true);
        }

        if (!isTracking)
        {
            if (lastWasRecognized && feedbackController != null)
            {
                feedbackController.PlayTrackingLostFeedback(confidenceFillImage);
            }

            lastWasRecognized = false;
            ApplyLostTrackingState();
            return;
        }

        string normalizedLabel = string.IsNullOrWhiteSpace(gestureLabel)
            ? string.Empty
            : gestureLabel.Trim().ToUpperInvariant();

        if (string.IsNullOrEmpty(normalizedLabel) || CurrentConfidence < confidenceThreshold)
        {
            lastWasRecognized = false;
            ApplyPendingOrLowConfidenceState(normalizedLabel, CurrentConfidence, confidenceThreshold);
            return;
        }

        bool isNewRecognition = !lastWasRecognized || CurrentGesture != normalizedLabel;
        CurrentGesture = normalizedLabel;
        lastWasRecognized = true;

        ApplyMetadataToPanel(normalizedLabel, CurrentConfidence, sourceNote);

        if (releaseButtonUI != null)
        {
            releaseButtonUI.SetActiveGesture(normalizedLabel);
        }

        if (clearSignalButton != null)
        {
            clearSignalButton.SetSignalActive(true);
        }

        if (isNewRecognition && feedbackController != null)
        {
            feedbackController.PlayRecognizedFeedback(normalizedLabel, transform);
        }
    }

    public void SetGesture(string gestureLabel, float confidence)
    {
        UpdateGestureInfo(gestureLabel, confidence, true);
    }

    public void SetTrackingLost()
    {
        UpdateGestureInfo(CurrentGesture, 0f, false);
    }

    /// <summary>
    /// Menampilkan kondisi ketika layanan deteksi gestur belum terhubung atau terputus.
    /// </summary>
    public void SetDisconnected()
    {
        IsTracking = false;
        CurrentConfidence = 0f;
        lastWasRecognized = false;

        if (panelAnchor != null)
        {
            panelAnchor.SetTrackingActive(false);
        }

        if (trackingStatusUI != null)
        {
            trackingStatusUI.UpdateFromPrediction(false, string.Empty, 0f, 0.6f, false);
        }

        if (releaseButtonUI != null)
        {
            releaseButtonUI.SetActiveGesture(string.Empty);
        }

        if (clearSignalButton != null)
        {
            clearSignalButton.SetSignalActive(!string.IsNullOrEmpty(CurrentGesture));
        }

        if (gestureLabelText != null)
        {
            gestureLabelText.text = "LAYANAN TERPUTUS";
        }

        if (signalMeaningText != null)
        {
            signalMeaningText.text = "Layanan deteksi belum aktif. Gunakan tombol angka 1-5 sebagai cadangan.";
        }

        if (handCueText != null)
        {
            handCueText.text = "Pastikan layanan deteksi aktif atau lanjutkan dengan tombol 1-5.";
        }

        if (headerAccentImage != null)
        {
            headerAccentImage.color = new Color(0.906f, 0.298f, 0.235f, 1f);
        }

        UpdateConfidenceVisuals(0f, new Color(0.906f, 0.298f, 0.235f, 1f));
    }

    /// <summary>
    /// Mengembalikan panel ke kondisi siap menerima sinyal (misalnya setelah BATALKAN SINYAL).
    /// </summary>
    public void ClearDisplay()
    {
        CurrentGesture = string.Empty;
        CurrentConfidence = 0f;
        lastWasRecognized = false;

        if (gestureLabelText != null)
        {
            gestureLabelText.text = "MENUNGGU SINYAL";
        }

        if (signalMeaningText != null)
        {
            signalMeaningText.text = "Tunjukkan salah satu dari 5 gestur tangan di depan layar, atau tekan tombol angka 1-5.";
        }

        if (handCueText != null)
        {
            handCueText.text = "5 Sinyal: [1] Bahaya • [2] Medis • [3] Evakuasi • [4] Aman • [5] Logistik";
        }

        UpdateConfidenceVisuals(0f, PrimaryGreen);

        if (headerAccentImage != null)
        {
            headerAccentImage.color = PrimaryGreen;
        }

        if (trackingStatusUI != null)
        {
            trackingStatusUI.SetState(TrackingStatusUI.TrackingState.Idle);
        }

        if (releaseButtonUI != null)
        {
            releaseButtonUI.ResetReleaseState();
        }

        if (clearSignalButton != null)
        {
            clearSignalButton.SetSignalActive(false);
        }
    }

    public static bool TryGetMetadata(string gestureLabel, out GestureMetadata metadata)
    {
        if (string.IsNullOrWhiteSpace(gestureLabel))
        {
            metadata = default;
            return false;
        }

        return Catalog.TryGetValue(gestureLabel.Trim().ToUpperInvariant(), out metadata);
    }

    public void BindReferences(
        Text labelText,
        Text meaningText,
        Text cueText,
        Text confText,
        Image confFill,
        Image accentImage,
        TrackingStatusUI statusUI,
        ReleaseButtonUI releaseUI,
        ClearSignalButton clearUI,
        ARPanelAnchor anchor,
        GestureFeedbackController feedback)
    {
        gestureLabelText = labelText;
        signalMeaningText = meaningText;
        handCueText = cueText;
        confidenceText = confText;
        confidenceFillImage = confFill;
        headerAccentImage = accentImage;
        trackingStatusUI = statusUI;
        releaseButtonUI = releaseUI;
        clearSignalButton = clearUI;
        panelAnchor = anchor;
        feedbackController = feedback;
    }

    private void ApplyMetadataToPanel(string normalizedLabel, float confidence, string sourceNote)
    {
        if (Catalog.TryGetValue(normalizedLabel, out GestureMetadata meta))
        {
            if (gestureLabelText != null)
            {
                gestureLabelText.text = meta.DisplayTitle;
            }

            if (signalMeaningText != null)
            {
                signalMeaningText.text = meta.Meaning;
            }

            if (handCueText != null)
            {
                handCueText.text = string.IsNullOrWhiteSpace(sourceNote)
                    ? meta.HandPoseCue
                    : $"{meta.HandPoseCue} ({sourceNote})";
            }

            if (headerAccentImage != null)
            {
                headerAccentImage.color = meta.AccentColor;
            }

            UpdateConfidenceVisuals(confidence, meta.AccentColor);
        }
        else
        {
            if (gestureLabelText != null)
            {
                gestureLabelText.text = normalizedLabel;
            }

            if (signalMeaningText != null)
            {
                signalMeaningText.text = "Sinyal gestur aktif.";
            }

            if (handCueText != null)
            {
                handCueText.text = string.IsNullOrWhiteSpace(sourceNote) ? "Label kustom" : sourceNote;
            }

            if (headerAccentImage != null)
            {
                headerAccentImage.color = PrimaryGreen;
            }

            UpdateConfidenceVisuals(confidence, PrimaryGreen);
        }
    }

    private void ApplyPendingOrLowConfidenceState(string label, float confidence, float threshold)
    {
        if (releaseButtonUI != null)
        {
            releaseButtonUI.SetActiveGesture(string.Empty);
        }

        if (clearSignalButton != null)
        {
            clearSignalButton.SetSignalActive(!string.IsNullOrEmpty(CurrentGesture));
        }

        int pct = Mathf.RoundToInt(Mathf.Clamp01(confidence) * 100f);
        int thresholdPct = Mathf.RoundToInt(Mathf.Clamp01(threshold) * 100f);
        GestureMetadata candidateMeta = default;
        bool hasKnownMeta = !string.IsNullOrEmpty(label) && Catalog.TryGetValue(label, out candidateMeta);
        bool isLowConfidence = (!string.IsNullOrEmpty(label) && confidence < threshold)
                               || (confidence > 0.001f && confidence < threshold);

        if (isLowConfidence)
        {
            if (gestureLabelText != null)
            {
                gestureLabelText.text = hasKnownMeta
                    ? $"{candidateMeta.DisplayTitle} (?)"
                    : (string.IsNullOrEmpty(label) ? "KEYAKINAN RENDAH" : $"{label} (?)");
            }

            if (signalMeaningText != null)
            {
                signalMeaningText.text =
                    $"Keyakinan ({pct}%) di bawah ambang {thresholdPct}%. Tahan pose jari lebih jelas, atau tekan 1-5.";
            }

            if (handCueText != null)
            {
                handCueText.text = hasKnownMeta
                    ? candidateMeta.HandPoseCue
                    : "Buka atau lipat jari dengan jelas sesuai panduan, atau tekan 1-5.";
            }

            Color lowColor = new Color(0.953f, 0.612f, 0.071f, 1f);
            if (headerAccentImage != null) headerAccentImage.color = lowColor;
            UpdateConfidenceVisuals(confidence, lowColor);
        }
        else
        {
            if (gestureLabelText != null) gestureLabelText.text = "MENDETEKSI GESTUR...";
            if (signalMeaningText != null) signalMeaningText.text = "Tangan terdeteksi. Tahan posisi jari sejenak agar sinyal stabil.";
            if (handCueText != null) handCueText.text = "Pastikan pose jari jelas sesuai panduan, atau tekan 1-5.";

            Color detectColor = new Color(0.161f, 0.502f, 0.725f, 1f);
            if (headerAccentImage != null) headerAccentImage.color = detectColor;
            UpdateConfidenceVisuals(confidence, detectColor);
        }
    }

    private void ApplyLostTrackingState()
    {
        if (releaseButtonUI != null)
        {
            releaseButtonUI.SetActiveGesture(string.Empty);
        }

        if (gestureLabelText != null)
        {
            gestureLabelText.text = "PELACAKAN TERPUTUS";
        }

        if (signalMeaningText != null)
        {
            signalMeaningText.text = "Tangan tidak terdeteksi. Posisikan ulang tangan di depan layar, atau tekan tombol 1-5.";
        }

        if (handCueText != null)
        {
            handCueText.text = "Sinyal otomatis disembunyikan agar tidak memicu sinyal keliru.";
        }

        Color lostColor = new Color(0.906f, 0.298f, 0.235f, 1f);
        if (headerAccentImage != null) headerAccentImage.color = lostColor;
        UpdateConfidenceVisuals(0f, lostColor);
    }

    private void UpdateConfidenceVisuals(float confidence, Color barColor)
    {
        float clamped = Mathf.Clamp01(confidence);
        if (confidenceText != null)
        {
            confidenceText.text = $"Tingkat Keyakinan: {Mathf.RoundToInt(clamped * 100f)}%";
        }

        if (confidenceFillImage != null)
        {
            confidenceFillImage.fillAmount = clamped;
            confidenceFillImage.color = barColor;
        }
    }
}
