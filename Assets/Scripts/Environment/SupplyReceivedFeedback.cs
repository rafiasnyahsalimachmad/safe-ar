using System.Collections;
using UnityEngine;

// Umpan balik saat Supply Box masuk Receiving Zone.
// Komponen pilihan: pseudo-haptic (bunyi, perubahan warna, denyut zona, hambatan semu)
// dan fisika yang berperan (kejadian ditentukan oleh kontak collider, bukan hiasan).
[RequireComponent(typeof(AudioSource))]
public class SupplyReceivedFeedback : MonoBehaviour
{
    [Header("Referensi")]
    [SerializeField] private ReceivingZone zone;
    [SerializeField] private Renderer zoneRenderer;

    [Header("Tampilan")]
    [SerializeField] private float showSeconds = 3f;
    [SerializeField] private Color receivedColor = new Color(0.1f, 0.82f, 1f); // cyan, distinct from the green target
    [SerializeField] private float pulseScale = 1.15f;
    [SerializeField] private float pulseSeconds = 0.3f;

    [Header("Bunyi")]
    [SerializeField, Range(0f, 1f)] private float volume = 0.85f;

    [Header("Pseudo-haptic: hambatan semu")]
    [Tooltip("0 = mati. Nilai tinggi membuat kotak terasa tertahan saat masuk zona.")]
    [SerializeField, Range(0f, 1f)] private float resistanceStrength = 0.5f;
    [SerializeField] private float maxExtraDrag = 8f;

    private AudioSource audioSource;
    private AudioClip dingClip;
    private Color originalColor;
    private Vector3 originalScale;
    private bool showing;
    private GameObject resistanceBox;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        dingClip = MakeDing();

        if (zoneRenderer) originalColor = zoneRenderer.material.color;
        if (zone) originalScale = zone.transform.localScale;
    }

    private void OnEnable()
    {
        if (!zone) return;
        zone.OnSupplyApproaching += HandleApproach;
        zone.OnSupplyReceived += Handle;
    }

    private void OnDisable()
    {
        if (!zone) return;
        zone.OnSupplyApproaching -= HandleApproach;
        zone.OnSupplyReceived -= Handle;
    }

    private void HandleApproach(GameObject box)
    {
        resistanceBox = box;
        ApplyResistance(box);
        Debug.Log("SAFE-AR: Supply Box diperlambat sebelum mendarat.");
    }

    private void Handle(GameObject box)
    {
        // Keep the test scene's trigger-only setup working too.
        if (resistanceBox != box)
            ApplyResistance(box);
        audioSource.PlayOneShot(dingClip, volume);
        Debug.Log("SAFE-AR: efek SUPPLY RECEIVED (warna dan bunyi) dipicu.");
        StopAllCoroutines();
        StartCoroutine(Show());
    }

    // Hambatan semu: kotak diperlambat saat mendekati zona,
    // seperti mendarat di permukaan empuk. Fisikanya tetap dihitung mesin fisika.
    private void ApplyResistance(GameObject box)
    {
        if (resistanceStrength <= 0f) return;
        var body = box.GetComponent<Rigidbody>();
        if (body == null) return;
        body.drag += maxExtraDrag * resistanceStrength;
        body.angularDrag += maxExtraDrag * resistanceStrength;
    }

    private IEnumerator Show()
    {
        showing = true;
        if (zoneRenderer) zoneRenderer.material.color = receivedColor;

        // Denyut zona: membesar lalu kembali.
        if (zone)
        {
            float t = 0f;
            while (t < pulseSeconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Sin(Mathf.Clamp01(t / pulseSeconds) * Mathf.PI);
                zone.transform.localScale = originalScale * Mathf.Lerp(1f, pulseScale, k);
                yield return null;
            }
            zone.transform.localScale = originalScale;
        }

        yield return new WaitForSeconds(showSeconds);

        if (zoneRenderer) zoneRenderer.material.color = originalColor;
        showing = false;
    }

    // Bunyi dua nada dibuat lewat kode, jadi tidak perlu berkas audio.
    private AudioClip MakeDing()
    {
        const int rate = 44100;
        const float duration = 0.6f;
        int samples = (int)(rate * duration);
        var data = new float[samples];
        float phase = 0f;

        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)rate;
            float freq = t < 0.25f ? 660f : 880f;
            phase += 2f * Mathf.PI * freq / rate;
            float envelope = Mathf.Exp(-4f * t);
            data[i] = Mathf.Sin(phase) * envelope * 0.7f;
        }

        var clip = AudioClip.Create("SupplyDing", samples, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private void OnGUI()
    {
        if (!showing) return;
        float boxWidth = Mathf.Min(420f, Screen.width * 0.42f);
        var rect = new Rect((Screen.width - boxWidth) * 0.5f, 20f, boxWidth, 56f);
        GUI.Box(rect, string.Empty);
        var style = new GUIStyle(GUI.skin.label)
        {
            fontSize = 28,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        GUI.Label(rect, "SUPLAI DITERIMA", style);
    }
}
