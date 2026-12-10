using UnityEngine;

/// <summary>
/// Menerima state aplikasi (dari GestureStateManager milik integrator), lalu
/// menyetel parameter pada HologramAnimator.
/// Script ini berada di lapis pemakai: ia hanya menerima keputusan yang sudah jadi
/// dan tidak membaca kamera, landmark, maupun data mentah apa pun.
/// </summary>
[RequireComponent(typeof(Animator))]
public class HologramAnimationController : MonoBehaviour
{
    public enum HologramState { Idle, Detecting, Recognized, Alert, TrackingLost }

    // Nama parameter harus sama persis dengan yang ada di HologramAnimator.
    // StringToHash dipakai agar Unity tidak mencari nama berupa teks setiap kali dipanggil.
    private static readonly int DetectId = Animator.StringToHash("Detect");
    private static readonly int RecognizeId = Animator.StringToHash("Recognize");
    private static readonly int ClearId = Animator.StringToHash("Clear");
    private static readonly int IsDangerId = Animator.StringToHash("IsDanger");
    private static readonly int TrackingLostId = Animator.StringToHash("TrackingLost");

    [SerializeField] private Animator animator;

    [Tooltip("Label gestur yang dianggap bahaya sehingga diarahkan ke state Alert.")]
    [SerializeField] private string dangerGestureLabel = "DANGER_STOP";

    [Tooltip("Untuk uji coba di HikariTest. D = Detecting, S = Recognized, A = Alert, C = Clear, L = TrackingLost.")]
    [SerializeField] private bool useDebugKeys = false;

    // State terakhir yang diminta. Dipakai agar trigger tidak dikirim berulang
    // atau tertinggal (trigger yang tertinggal bisa memicu perpindahan yang salah nanti).
    public HologramState CurrentState { get; private set; } = HologramState.Idle;

    private void Reset()
    {
        animator = GetComponent<Animator>();
    }

    private void Awake()
    {
        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }
    }

    /// <summary>Tangan terlihat, tetapi gestur belum cukup yakin.</summary>
    public void ShowDetecting()
    {
        // Saat tracking hilang, permintaan lain diabaikan sampai tangan terlihat lagi.
        if (CurrentState == HologramState.TrackingLost || CurrentState == HologramState.Detecting)
        {
            return;
        }

        // Dari Recognized/Alert harus kembali ke Idle dulu, karena transisi Detect hanya ada dari Idle.
        if (CurrentState != HologramState.Idle)
        {
            animator.SetTrigger(ClearId);
        }

        animator.SetTrigger(DetectId);
        CurrentState = HologramState.Detecting;
    }

    /// <summary>Gestur sudah stabil. DANGER_STOP diarahkan ke Alert, yang lain ke Recognized.</summary>
    public void ShowRecognized(string gestureLabel)
    {
        if (CurrentState == HologramState.TrackingLost)
        {
            return;
        }

        bool isDanger = IsDangerLabel(gestureLabel);
        HologramState target = isDanger ? HologramState.Alert : HologramState.Recognized;

        if (CurrentState == target)
        {
            return;
        }

        // Recognize hanya bisa dipakai dari Detecting, jadi lewati Detecting lebih dulu bila perlu.
        if (CurrentState != HologramState.Detecting)
        {
            ShowDetecting();
        }

        animator.SetBool(IsDangerId, isDanger);
        animator.SetTrigger(RecognizeId);
        CurrentState = target;
    }

    /// <summary>Dipanggil saat CLEAR SIGNAL: membatalkan sinyal dan kembali ke Idle.</summary>
    public void ClearSignal()
    {
        // Clear hanya dikirim bila memang ada yang dibatalkan.
        // Bila dikirim saat Idle, trigger itu tertinggal dan langsung membatalkan deteksi berikutnya.
        if (CurrentState == HologramState.Idle || CurrentState == HologramState.TrackingLost)
        {
            return;
        }

        animator.ResetTrigger(DetectId);
        animator.ResetTrigger(RecognizeId);
        animator.SetTrigger(ClearId);
        animator.SetBool(IsDangerId, false);
        CurrentState = HologramState.Idle;
    }

    /// <summary>true saat tangan hilang atau koneksi Python putus; false saat tangan terlihat lagi.</summary>
    public void SetTrackingLost(bool lost)
    {
        if (lost)
        {
            if (CurrentState == HologramState.TrackingLost)
            {
                return;
            }

            // Semua trigger dibersihkan agar setelah pulih aplikasi mulai dari Idle yang bersih.
            animator.ResetTrigger(DetectId);
            animator.ResetTrigger(RecognizeId);
            animator.ResetTrigger(ClearId);
            animator.SetBool(IsDangerId, false);
            animator.SetBool(TrackingLostId, true);
            CurrentState = HologramState.TrackingLost;
        }
        else
        {
            if (CurrentState != HologramState.TrackingLost)
            {
                return;
            }

            animator.SetBool(TrackingLostId, false);
            CurrentState = HologramState.Idle;
        }
    }

    /// <summary>Satu pintu masuk untuk integrator: cukup kirim state yang diinginkan.</summary>
    public void ApplyState(HologramState state, string gestureLabel = null)
    {
        switch (state)
        {
            case HologramState.Idle:
                if (CurrentState == HologramState.TrackingLost) SetTrackingLost(false);
                else ClearSignal();
                break;

            case HologramState.Detecting:
                SetTrackingLost(false);
                ShowDetecting();
                break;

            case HologramState.Recognized:
                SetTrackingLost(false);
                ShowRecognized(gestureLabel);
                break;

            case HologramState.Alert:
                SetTrackingLost(false);
                ShowRecognized(string.IsNullOrEmpty(gestureLabel) ? dangerGestureLabel : gestureLabel);
                break;

            case HologramState.TrackingLost:
                SetTrackingLost(true);
                break;
        }
    }

    private bool IsDangerLabel(string gestureLabel)
    {
        if (string.IsNullOrWhiteSpace(gestureLabel))
        {
            return false;
        }

        return gestureLabel.Trim().ToUpperInvariant() == dangerGestureLabel.ToUpperInvariant();
    }

    private void Update()
    {
        if (!useDebugKeys)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.D)) ShowDetecting();
        if (Input.GetKeyDown(KeyCode.S)) ShowRecognized("SAFE");
        if (Input.GetKeyDown(KeyCode.A)) ShowRecognized(dangerGestureLabel);
        if (Input.GetKeyDown(KeyCode.C)) ClearSignal();
        if (Input.GetKeyDown(KeyCode.L)) SetTrackingLost(CurrentState != HologramState.TrackingLost);
    }
}