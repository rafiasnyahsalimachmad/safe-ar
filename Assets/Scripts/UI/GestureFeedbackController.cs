using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Memberikan umpan balik visual dan audio sebagai pseudo-haptic
/// saat pengguna berinteraksi dengan tombol UI atau saat gestur dikenali.
/// Audio dibuat secara prosedural sehingga tidak bergantung pada berkas audio eksternal.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class GestureFeedbackController : MonoBehaviour
{
    [Header("Audio Pseudo-Haptic")]
    [SerializeField] private bool audioEnabled = true;
    [SerializeField, Range(0f, 1f)] private float volume = 0.55f;

    [Header("Animasi Visual Pseudo-Haptic")]
    [SerializeField] private float buttonPressScale = 0.92f;
    [SerializeField] private float buttonOvershootScale = 1.04f;
    [SerializeField] private float buttonFeedbackDuration = 0.16f;
    [SerializeField] private float panelPulseScale = 1.03f;
    [SerializeField] private float panelPulseDuration = 0.22f;
    [SerializeField] private float flashDuration = 0.18f;

    [Header("Warna Flash")]
    [SerializeField] private Color recognizedFlashColor = new Color(0.153f, 0.682f, 0.376f, 1f); // #27AE60
    [SerializeField] private Color clearFlashColor = new Color(0.953f, 0.612f, 0.071f, 1f);      // #F39C12
    [SerializeField] private Color releaseFlashColor = new Color(0.153f, 0.682f, 0.376f, 1f);    // #27AE60
    [SerializeField] private Color warningFlashColor = new Color(0.906f, 0.298f, 0.235f, 1f);    // #E74C3C

    private AudioSource audioSource;
    private AudioClip recognizedClip;
    private AudioClip buttonPressClip;
    private AudioClip clearClip;
    private AudioClip releaseClip;
    private AudioClip warningClip;

    private readonly Dictionary<Transform, Coroutine> scaleCoroutines = new Dictionary<Transform, Coroutine>();
    private readonly Dictionary<Transform, Vector3> originalScales = new Dictionary<Transform, Vector3>();
    private readonly Dictionary<Graphic, Coroutine> flashCoroutines = new Dictionary<Graphic, Coroutine>();
    private readonly Dictionary<Graphic, Color> originalColors = new Dictionary<Graphic, Color>();

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        GenerateAudioClips();
    }

    /// <summary>
    /// Umpan balik saat salah satu dari lima gestur dikenali secara stabil.
    /// </summary>
    public void PlayRecognizedFeedback(string gestureLabel, Transform visualTarget = null)
    {
        PlayClip(recognizedClip, 0.85f);

        if (visualTarget != null)
        {
            StartScalePulse(visualTarget, panelPulseScale, panelPulseDuration);
        }
    }

    /// <summary>
    /// Umpan balik klik taktil semu (elastic press-recoil + audio klik) untuk tombol UI umum.
    /// </summary>
    public void PlayButtonClickFeedback(Transform buttonTransform, Graphic flashGraphic = null)
    {
        PlayClip(buttonPressClip, 0.7f);

        if (buttonTransform != null)
        {
            StartButtonSpring(buttonTransform);
        }

        if (flashGraphic != null)
        {
            StartColorFlash(flashGraphic, recognizedFlashColor);
        }
    }

    /// <summary>
    /// Umpan balik untuk tombol CLEAR SIGNAL (pembatalan sinyal).
    /// </summary>
    public void PlayClearFeedback(Transform buttonTransform = null, Graphic flashGraphic = null)
    {
        PlayClip(clearClip, 0.9f);

        if (buttonTransform != null)
        {
            StartButtonSpring(buttonTransform);
        }

        if (flashGraphic != null)
        {
            StartColorFlash(flashGraphic, clearFlashColor);
        }
    }

    /// <summary>
    /// Umpan balik mekanis semu untuk tombol RELEASE Supply Box.
    /// </summary>
    public void PlayReleaseFeedback(Transform buttonTransform = null, Graphic flashGraphic = null)
    {
        PlayClip(releaseClip, 1f);

        if (buttonTransform != null)
        {
            StartButtonSpring(buttonTransform);
        }

        if (flashGraphic != null)
        {
            StartColorFlash(flashGraphic, releaseFlashColor);
        }
    }

    /// <summary>
    /// Umpan balik peringatan saat tracking hilang atau confidence terlalu rendah.
    /// </summary>
    public void PlayTrackingLostFeedback(Graphic flashGraphic = null)
    {
        PlayClip(warningClip, 0.65f);

        if (flashGraphic != null)
        {
            StartColorFlash(flashGraphic, warningFlashColor);
        }
    }

    public void SetAudioEnabled(bool enabled)
    {
        audioEnabled = enabled;
    }

    public void SetVolume(float value)
    {
        volume = Mathf.Clamp01(value);
    }

    private void PlayClip(AudioClip clip, float volumeScale)
    {
        if (!audioEnabled || audioSource == null || clip == null || volume <= 0f)
        {
            return;
        }

        audioSource.PlayOneShot(clip, volume * volumeScale);
    }

    private void StartButtonSpring(Transform target)
    {
        if (target == null || !gameObject.activeInHierarchy)
        {
            return;
        }

        if (!originalScales.ContainsKey(target))
        {
            originalScales[target] = target.localScale;
        }

        if (scaleCoroutines.TryGetValue(target, out Coroutine running) && running != null)
        {
            StopCoroutine(running);
        }

        scaleCoroutines[target] = StartCoroutine(AnimateButtonSpring(target, originalScales[target]));
    }

    private void StartScalePulse(Transform target, float peakMultiplier, float duration)
    {
        if (target == null || !gameObject.activeInHierarchy)
        {
            return;
        }

        if (!originalScales.ContainsKey(target))
        {
            originalScales[target] = target.localScale;
        }

        if (scaleCoroutines.TryGetValue(target, out Coroutine running) && running != null)
        {
            StopCoroutine(running);
        }

        scaleCoroutines[target] = StartCoroutine(AnimateScalePulse(target, originalScales[target], peakMultiplier, duration));
    }

    private void StartColorFlash(Graphic graphic, Color flashColor)
    {
        if (graphic == null || !gameObject.activeInHierarchy)
        {
            return;
        }

        if (!originalColors.ContainsKey(graphic))
        {
            originalColors[graphic] = graphic.color;
        }

        if (flashCoroutines.TryGetValue(graphic, out Coroutine running) && running != null)
        {
            StopCoroutine(running);
        }

        flashCoroutines[graphic] = StartCoroutine(AnimateColorFlash(graphic, originalColors[graphic], flashColor));
    }

    private IEnumerator AnimateButtonSpring(Transform target, Vector3 baseScale)
    {
        float pressTime = buttonFeedbackDuration * 0.35f;
        float reboundTime = buttonFeedbackDuration * 0.35f;
        float settleTime = buttonFeedbackDuration * 0.30f;

        Vector3 pressedScale = baseScale * buttonPressScale;
        Vector3 overshootScale = baseScale * buttonOvershootScale;

        yield return LerpScale(target, target.localScale, pressedScale, pressTime);
        yield return LerpScale(target, pressedScale, overshootScale, reboundTime);
        yield return LerpScale(target, overshootScale, baseScale, settleTime);

        if (target != null)
        {
            target.localScale = baseScale;
        }
    }

    private IEnumerator AnimateScalePulse(Transform target, Vector3 baseScale, float peakMultiplier, float duration)
    {
        float half = duration * 0.5f;
        Vector3 peak = baseScale * peakMultiplier;

        yield return LerpScale(target, target.localScale, peak, half);
        yield return LerpScale(target, peak, baseScale, half);

        if (target != null)
        {
            target.localScale = baseScale;
        }
    }

    private static IEnumerator LerpScale(Transform target, Vector3 from, Vector3 to, float duration)
    {
        if (target == null)
        {
            yield break;
        }

        if (duration <= 0f)
        {
            target.localScale = to;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (target == null)
            {
                yield break;
            }

            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            target.localScale = Vector3.LerpUnclamped(from, to, t);
            yield return null;
        }

        if (target != null)
        {
            target.localScale = to;
        }
    }

    private IEnumerator AnimateColorFlash(Graphic graphic, Color baseColor, Color flashColor)
    {
        float half = flashDuration * 0.5f;
        Color blendedFlash = Color.Lerp(baseColor, flashColor, 0.65f);

        float elapsed = 0f;
        while (elapsed < half)
        {
            if (graphic == null)
            {
                yield break;
            }

            elapsed += Time.unscaledDeltaTime;
            graphic.color = Color.Lerp(baseColor, blendedFlash, Mathf.Clamp01(elapsed / half));
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < half)
        {
            if (graphic == null)
            {
                yield break;
            }

            elapsed += Time.unscaledDeltaTime;
            graphic.color = Color.Lerp(blendedFlash, baseColor, Mathf.Clamp01(elapsed / half));
            yield return null;
        }

        if (graphic != null)
        {
            graphic.color = baseColor;
        }
    }

    private void GenerateAudioClips()
    {
        recognizedClip = CreateDualToneClip("FeedbackRecognized", 520f, 780f, 0.16f, 0.08f, 0.35f, 8f);
        buttonPressClip = CreateDualToneClip("FeedbackButtonClick", 900f, 720f, 0.045f, 0.02f, 0.30f, 24f);
        clearClip = CreateDualToneClip("FeedbackClear", 560f, 360f, 0.11f, 0.055f, 0.35f, 12f);
        releaseClip = CreateDualToneClip("FeedbackRelease", 320f, 180f, 0.14f, 0.07f, 0.40f, 10f);
        warningClip = CreateDualToneClip("FeedbackWarning", 280f, 220f, 0.15f, 0.075f, 0.28f, 10f);
    }

    private static AudioClip CreateDualToneClip(
        string clipName,
        float startFreq,
        float endFreq,
        float duration,
        float switchTime,
        float amplitude,
        float decayRate)
    {
        const int sampleRate = 44100;
        int sampleCount = Mathf.Max(1, Mathf.RoundToInt(sampleRate * duration));
        float[] samples = new float[sampleCount];
        float phase = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float freq = t < switchTime ? startFreq : endFreq;
            phase += 2f * Mathf.PI * freq / sampleRate;
            float attack = Mathf.Clamp01(t / 0.006f);
            float envelope = attack * Mathf.Exp(-decayRate * t);
            samples[i] = Mathf.Sin(phase) * envelope * amplitude;
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
