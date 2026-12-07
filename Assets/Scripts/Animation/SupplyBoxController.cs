using System;
using UnityEngine;

/// <summary>
/// Mengatur Supply Box sebelum dan sesudah RELEASE.
/// Sebelum RELEASE: Rigidbody kinematic, sehingga kotak menempel dan ikut bergerak bersama jangkar tangan.
/// Sesudah RELEASE: kotak dilepas dari jangkar, gravitasi bekerja, dan kotak jatuh ke Receiving Zone.
/// Method Release() dipanggil oleh ReleaseButtonUI (Muthia) lewat SendMessage("Release").
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class SupplyBoxController : MonoBehaviour
{
    public enum BoxState { Held, Released }

    [SerializeField] private Rigidbody body;
    [SerializeField, Range(0.1f, 1f)] private float fallGravityScale = 0.3f;

    [Tooltip("0 = tidak kembali otomatis. Isi angka (detik) agar kotak kembali ke tangan setelah jatuh.")]
    [SerializeField] private float autoResetSeconds = 0f;

    [Tooltip("Untuk uji coba di HikariTest. B = Release, N = kembalikan ke tangan.")]
    [SerializeField] private bool useDebugKeys = false;

    public BoxState State { get; private set; } = BoxState.Held;

    // Event untuk modul lain, misalnya Rafi atau Rifhi yang perlu tahu kotak sudah dilepas atau di-reset.
    public event Action OnReleased;
    public event Action OnResetToHeld;

    // Posisi kotak di tangan, disimpan saat RELEASE agar bisa dikembalikan.
    private Transform heldParent;
    private Vector3 heldLocalPosition;
    private Quaternion heldLocalRotation;

    // Nilai drag asli. SupplyReceivedFeedback (Rifhi) menambah drag saat kotak masuk zona,
    // jadi nilainya perlu dikembalikan ketika kotak di-reset.
    private float originalDrag;
    private float originalAngularDrag;

    private void Reset()
    {
        body = GetComponent<Rigidbody>();
    }

    private void Awake()
    {
        if (body == null)
        {
            body = GetComponent<Rigidbody>();
        }

        originalDrag = body.drag;
        originalAngularDrag = body.angularDrag;

        // Interpolasi membuat gerak jatuh terlihat halus.
        // ContinuousSpeculative mencegah kotak yang jatuh cepat menembus collider tipis
        // dan aman dipakai baik saat kinematic maupun tidak.
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        ApplyHeldPhysics();
    }

    /// <summary>Dipanggil saat tombol RELEASE ditekan. Kotak dilepas dan jatuh.</summary>
    public void Release()
    {
        if (State == BoxState.Released)
        {
            return;
        }

        // Simpan posisi di tangan sebelum dilepas.
        heldParent = transform.parent;
        heldLocalPosition = transform.localPosition;
        heldLocalRotation = transform.localRotation;

        // Lepas dari jangkar tangan. true = posisi di dunia tetap sama, jadi kotak tidak melompat.
        transform.SetParent(null, true);

        // Serahkan kotak ke mesin fisika.
        body.isKinematic = false;
        // Apply gravity through Rigidbody at a slower demo scale so the fall is readable.
        body.useGravity = false;
        body.velocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;

        State = BoxState.Released;
        OnReleased?.Invoke();

        if (autoResetSeconds > 0f)
        {
            Invoke(nameof(ResetBox), autoResetSeconds);
        }
    }

    /// <summary>Mengembalikan kotak ke tangan, misalnya saat CLEAR SIGNAL atau ganti gestur.</summary>
    public void ResetBox()
    {
        CancelInvoke(nameof(ResetBox));

        // Hentikan gerak dulu selagi masih non-kinematic, baru kunci kembali.
        if (!body.isKinematic)
        {
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        ApplyHeldPhysics();

        if (State == BoxState.Released)
        {
            transform.SetParent(heldParent, false);
            transform.localPosition = heldLocalPosition;
            transform.localRotation = heldLocalRotation;
        }

        body.drag = originalDrag;
        body.angularDrag = originalAngularDrag;

        State = BoxState.Held;
        OnResetToHeld?.Invoke();
    }

    private void ApplyHeldPhysics()
    {
        // Kinematic: tidak dipengaruhi gravitasi dan tabrakan, tetapi tetap punya collider.
        body.isKinematic = true;
        body.useGravity = false;
    }

    private void FixedUpdate()
    {
        if (State == BoxState.Released)
            body.AddForce(Physics.gravity * fallGravityScale, ForceMode.Acceleration);
    }

    private void Update()
    {
        if (!useDebugKeys)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.B)) Release();
        if (Input.GetKeyDown(KeyCode.N)) ResetBox();
    }
}
