using System;
using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Dukungan fallback keyboard angka 1-5 ketika gestur tangan tidak terbaca kamera,
/// beserta pintasan utilitas (C = Clear Signal, R = Release Supply Box, H = Panduan).
/// Tidak menggantikan klasifikasi AI utama; input diteruskan ke API integrator.
/// </summary>
public class KeyboardFallback : MonoBehaviour
{
    private static readonly string[] GestureLabels =
    {
        "DANGER_STOP",    // Tombol 1
        "NEED_MEDICAL",   // Tombol 2
        "EVACUATION",     // Tombol 3
        "SAFE",           // Tombol 4
        "NEED_LOGISTICS"  // Tombol 5
    };

    [Header("Konfigurasi Fallback")]
    [SerializeField] private bool fallbackEnabled = true;
    [SerializeField, Range(0.5f, 1f)] private float fallbackConfidence = 1.0f;
    [SerializeField] private bool enableUtilityShortcuts = true;

    [Header("Integrasi ke GestureStateManager (Rafi)")]
    [SerializeField] private MonoBehaviour gestureStateManagerTarget;
    [SerializeField] private string fallbackMethodName = "SetFallbackGesture";
    [SerializeField] private UnityEvent<string> onFallbackGesture;

    [Header("Referensi UI Lokal (Opsional / Standalone)")]
    [SerializeField] private GestureInfoPanel gestureInfoPanel;
    [SerializeField] private ClearSignalButton clearSignalButton;
    [SerializeField] private ReleaseButtonUI releaseButtonUI;
    [SerializeField] private OnboardingUI onboardingUI;
    [SerializeField] private TrackingStatusUI trackingStatusUI;
    [SerializeField] private GestureFeedbackController feedbackController;

    public event Action<string, float> OnFallbackGestureSelected;
    public event Action OnFallbackClearRequested;
    public event Action OnFallbackReleaseRequested;

    private void Update()
    {
        if (!fallbackEnabled)
        {
            return;
        }

        for (int i = 0; i < GestureLabels.Length; i++)
        {
            if (WasGestureDigitPressed(i))
            {
                TriggerFallbackGesture(GestureLabels[i]);
                return;
            }
        }

        if (!enableUtilityShortcuts)
        {
            return;
        }

        if (WasClearKeyPressed())
        {
            OnFallbackClearRequested?.Invoke();
            if (clearSignalButton != null)
            {
                clearSignalButton.TriggerClearSignal();
            }

            if (trackingStatusUI != null)
            {
                trackingStatusUI.SetState(TrackingStatusUI.TrackingState.Idle, "Sinyal dibatalkan. Siap memindai gestur baru.");
            }
        }
        else if (WasReleaseKeyPressed())
        {
            OnFallbackReleaseRequested?.Invoke();
            if (releaseButtonUI != null && releaseButtonUI.CanRelease)
            {
                releaseButtonUI.TriggerRelease();
            }
        }
        else if (WasHelpKeyPressed())
        {
            if (onboardingUI != null)
            {
                onboardingUI.Toggle();
            }
        }
    }

    /// <summary>
    /// Memicu salah satu sinyal dari fallback keyboard dan meneruskannya ke integrator & UI.
    /// </summary>
    public void TriggerFallbackGesture(string gestureLabel)
    {
        if (string.IsNullOrWhiteSpace(gestureLabel))
        {
            return;
        }

        string normalized = gestureLabel.Trim().ToUpperInvariant();

        OnFallbackGestureSelected?.Invoke(normalized, fallbackConfidence);
        onFallbackGesture?.Invoke(normalized);

        if (gestureStateManagerTarget != null && !string.IsNullOrEmpty(fallbackMethodName))
        {
            gestureStateManagerTarget.SendMessage(fallbackMethodName, normalized, SendMessageOptions.DontRequireReceiver);
        }

        if (trackingStatusUI != null)
        {
            trackingStatusUI.UpdateFromPrediction(true, normalized, fallbackConfidence, 0.6f, true);
        }

        if (gestureInfoPanel != null)
        {
            gestureInfoPanel.UpdateGestureInfo(normalized, fallbackConfidence, true, 0.6f, "Cadangan Papan Ketik");
        }
        else
        {
            if (releaseButtonUI != null)
            {
                releaseButtonUI.SetActiveGesture(normalized);
            }

            if (clearSignalButton != null)
            {
                clearSignalButton.SetSignalActive(true);
            }

            if (feedbackController != null)
            {
                feedbackController.PlayRecognizedFeedback(normalized, null);
            }
        }
    }

    public void SetFallbackEnabled(bool enabled)
    {
        fallbackEnabled = enabled;
    }

    public void SetGestureStateManager(MonoBehaviour manager)
    {
        gestureStateManagerTarget = manager;
    }

    public void BindReferences(
        GestureInfoPanel infoPanel,
        ClearSignalButton clearButton,
        ReleaseButtonUI releaseButton,
        OnboardingUI onboarding,
        TrackingStatusUI statusUI,
        GestureFeedbackController feedback)
    {
        gestureInfoPanel = infoPanel;
        clearSignalButton = clearButton;
        releaseButtonUI = releaseButton;
        onboardingUI = onboarding;
        trackingStatusUI = statusUI;
        feedbackController = feedback;
    }

    private static bool WasGestureDigitPressed(int zeroBasedIndex)
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            switch (zeroBasedIndex)
            {
                case 0: return kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame;
                case 1: return kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame;
                case 2: return kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame;
                case 3: return kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame;
                case 4: return kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame;
                default: return false;
            }
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        switch (zeroBasedIndex)
        {
            case 0: return Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1);
            case 1: return Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2);
            case 2: return Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3);
            case 3: return Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4);
            case 4: return Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5);
            default: return false;
        }
#else
        return false;
#endif
    }

    private static bool WasClearKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            return kb.cKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.Backspace);
#else
        return false;
#endif
    }

    private static bool WasReleaseKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            return kb.rKey.wasPressedThisFrame;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.R);
#else
        return false;
#endif
    }

    private static bool WasHelpKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            return kb.hKey.wasPressedThisFrame || kb.f1Key.wasPressedThisFrame;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.F1);
#else
        return false;
#endif
    }
}
