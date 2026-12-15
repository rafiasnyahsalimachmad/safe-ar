using System;
using System.Collections;
using System.IO;
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
using System.IO.Pipes;
using System.Text;
#endif
using UnityEngine;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
#if SAFE_AR_VUFORIA
using System.Runtime.InteropServices;
using Vuforia;
#endif

[RequireComponent(typeof(Camera))]
public class GestureReceiver : MonoBehaviour
{
    [SerializeField] private string endpoint = "http://127.0.0.1:8765/frame";
    [SerializeField, Min(1)] private float framesPerSecond = 6;
    [SerializeField] private bool showDebugOverlay;
    [SerializeField] private KeyCode debugOverlayToggleKey = KeyCode.F9;

    public GestureData Latest { get; private set; }
    public event Action<GestureData> GestureUpdated;

    // Send frames straight to the local service without a system proxy.
    private static readonly HttpClient LocalClient = new(new HttpClientHandler { UseProxy = false });

    private CancellationTokenSource activeRequest;
    private string lastConnectionError;
    private bool liveResultReported;
    private string lastReportedGesture;
    private string source;
    private string status;
    private double nextFrameTime;
    private double lastLiveResultTime;
    private bool sampleMode;

#if SAFE_AR_VUFORIA
    private VuforiaBehaviour vuforiaCamera;
    private bool formatRegistered;
    private Action detachStateUpdates;
    private const PixelFormat FrameFormat = PixelFormat.RGB888;
#endif

    private void OnEnable()
    {
        source = "Vuforia";
#if SAFE_AR_VUFORIA
        vuforiaCamera = GetComponent<VuforiaBehaviour>();
        if (vuforiaCamera == null)
        {
            status = "Tambahkan VuforiaBehaviour ke Main Camera.";
            return;
        }

        status = "Menunggu kamera Vuforia.";
        VuforiaApplication.Instance.OnVuforiaStarted += StartCapture;
        VuforiaApplication.Instance.OnVuforiaStopped += StopCapture;
        if (VuforiaApplication.Instance.IsRunning)
            StartCapture();
#else
        status = "Paket Vuforia Engine 11 belum terpasang.";
#endif
    }

    private void OnDisable()
    {
#if SAFE_AR_VUFORIA
        if (vuforiaCamera != null)
        {
            VuforiaApplication.Instance.OnVuforiaStarted -= StartCapture;
            VuforiaApplication.Instance.OnVuforiaStopped -= StopCapture;
            DetachStateUpdates();
            if (formatRegistered && VuforiaApplication.Instance.IsRunning)
                vuforiaCamera.CameraDevice.SetFrameFormat(FrameFormat, false);
            formatRegistered = false;
        }
#endif
        CancelRequest();
        Latest = null;
        sampleMode = false;
    }

    private void Update()
    {
        if (Input.GetKeyDown(debugOverlayToggleKey))
            showDebugOverlay = !showDebugOverlay;

        if (!sampleMode && Latest != null && Time.realtimeSinceStartupAsDouble - lastLiveResultTime > 2)
        {
            Latest = null;
            status = "Hasil kamera kedaluwarsa.";
            GestureUpdated?.Invoke(null);
        }
    }

#if SAFE_AR_VUFORIA
    private void StartCapture()
    {
        DetachStateUpdates();
        var world = vuforiaCamera.World;
        if (world == null)
        {
            status = "Vuforia tidak menyediakan state kamera.";
            return;
        }

        formatRegistered = vuforiaCamera.CameraDevice.SetFrameFormat(FrameFormat, true);
        if (formatRegistered)
        {
            world.OnStateUpdated += CaptureFrame;
            detachStateUpdates = () => world.OnStateUpdated -= CaptureFrame;
        }
        if (!sampleMode)
            status = formatRegistered ? "Menunggu frame kamera." : "Format RGB888 tidak tersedia.";
    }

    private void DetachStateUpdates()
    {
        detachStateUpdates?.Invoke();
        detachStateUpdates = null;
    }

    private void StopCapture()
    {
        DetachStateUpdates();
        formatRegistered = false;
        if (sampleMode)
            return;

        CancelRequest();
        Latest = null;
        status = "Kamera Vuforia berhenti.";
        GestureUpdated?.Invoke(null);
    }

    private void CaptureFrame()
    {
        var now = Time.realtimeSinceStartupAsDouble;
        if (!formatRegistered || sampleMode || activeRequest != null || now < nextFrameTime)
            return;

        var image = vuforiaCamera.CameraDevice.GetCameraImage(FrameFormat);
        if (Vuforia.Image.IsNullOrEmpty(image))
            return;

        nextFrameTime = now + 1 / framesPerSecond;
        var buffer = new byte[checked(image.Stride * image.Height)];
        Marshal.Copy(image.PixelBufferPtr, buffer, 0, buffer.Length);
        StartCoroutine(SendFrame(buffer, "application/octet-stream", image.Width, image.Height, image.Stride));
    }
#endif

    private void CancelRequest()
    {
        StopAllCoroutines();
        if (activeRequest != null)
        {
            activeRequest.Cancel();
            activeRequest.Dispose();
            activeRequest = null;
        }
    }

    public void SubmitSample(byte[] image, string contentType)
    {
        CancelRequest();
        sampleMode = true;
        source = "Gambar uji";
        status = "Menunggu hasil Python.";
        Latest = null;
        StartCoroutine(SendFrame(image, contentType));
    }

    private IEnumerator SendFrame(byte[] bytes, string contentType, int width = 0, int height = 0, int stride = 0)
    {
        var request = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        activeRequest = request;
        long timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        var pending = PostFrameToPipe(bytes, timestamp, width, height, stride, request.Token);
#else
        var pending = PostFrame(bytes, contentType, timestamp, width, height, stride, request.Token);
#endif
        while (!pending.IsCompleted)
            yield return null;

        activeRequest = null;
        request.Dispose();

        GestureData result = null;
        if (pending.Status == TaskStatus.RanToCompletion)
        {
            try
            {
                result = JsonUtility.FromJson<GestureData>(pending.Result);
            }
            catch (ArgumentException)
            {
                status = "Format hasil Python tidak valid.";
            }

            if (result == null || result.timestamp != timestamp || string.IsNullOrEmpty(result.status))
            {
                result = null;
                status = "Hasil Python tidak valid.";
            }
        }
        else
        {
            var failure = pending.Exception?.GetBaseException();
            status = pending.IsCanceled
                ? "Layanan Python: waktu koneksi habis."
                : "Layanan Python: " + failure?.Message;
            nextFrameTime = Time.realtimeSinceStartupAsDouble + 1;
            if (status != lastConnectionError)
            {
                Debug.LogWarning("SAFE-AR: " + status);
                lastConnectionError = status;
            }
        }

        if (result == null)
        {
            if (Latest != null)
            {
                Latest = null;
                GestureUpdated?.Invoke(null);
            }
            yield break;
        }

        Latest = result;
        status = result.status;
        if (!sampleMode)
        {
            lastLiveResultTime = Time.realtimeSinceStartupAsDouble;
            if (!liveResultReported || (result.status == "RECOGNIZED" && result.gesture != lastReportedGesture))
                Debug.Log($"SAFE-AR [kamera] {result.status} {result.gesture} {result.confidence:P1}");
            liveResultReported = true;
            lastReportedGesture = result.gesture;
            lastConnectionError = null;
        }
        else
            Debug.Log($"SAFE-AR [gambar uji] {result.status} {result.gesture} {result.confidence:P1}");

        GestureUpdated?.Invoke(result);
    }

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
    private static async Task<string> PostFrameToPipe(byte[] bytes, long timestamp,
        int width, int height, int stride, CancellationToken cancellation)
    {
        const int headerSize = 20;
        var packet = new byte[headerSize + bytes.Length];
        Buffer.BlockCopy(BitConverter.GetBytes(timestamp), 0, packet, 0, 8);
        Buffer.BlockCopy(BitConverter.GetBytes(width), 0, packet, 8, 4);
        Buffer.BlockCopy(BitConverter.GetBytes(height), 0, packet, 12, 4);
        Buffer.BlockCopy(BitConverter.GetBytes(stride), 0, packet, 16, 4);
        Buffer.BlockCopy(bytes, 0, packet, headerSize, bytes.Length);

        using var pipe = new NamedPipeClientStream(".", "SafeAR.Gesture.v1", PipeDirection.InOut,
            PipeOptions.Asynchronous);
        var phase = "membuka named pipe";
        try
        {
            await pipe.ConnectAsync(2000, cancellation).ConfigureAwait(false);
            phase = "memeriksa pemilik named pipe";
            WindowsPipeOwner.Verify(pipe.SafePipeHandle);
            phase = "mengirim frame";
            await pipe.WriteAsync(packet, 0, packet.Length, cancellation).ConfigureAwait(false);

            phase = "membaca hasil";
            var sizeBytes = new byte[4];
            await ReadPipeBytes(pipe, sizeBytes, cancellation).ConfigureAwait(false);
            var size = BitConverter.ToInt32(sizeBytes, 0);
            if (size <= 0 || size > 4096)
                throw new IOException("Ukuran hasil gesture tidak valid.");

            var response = new byte[size];
            await ReadPipeBytes(pipe, response, cancellation).ConfigureAwait(false);
            return Encoding.UTF8.GetString(response);
        }
        catch (Exception error)
        {
            throw new IOException($"{phase}: {error.GetType().Name}: {error.Message}");
        }
    }

    private static async Task ReadPipeBytes(Stream pipe, byte[] data, CancellationToken cancellation)
    {
        var offset = 0;
        while (offset < data.Length)
        {
            var received = await pipe.ReadAsync(data, offset, data.Length - offset, cancellation)
                .ConfigureAwait(false);
            if (received == 0)
                throw new EndOfStreamException("Python menutup sambungan sebelum mengirim hasil.");
            offset += received;
        }
    }
#endif

    private async Task<string> PostFrame(byte[] bytes, string contentType, long timestamp,
        int width, int height, int stride, CancellationToken cancellation)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new ByteArrayContent(bytes),
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        request.Headers.Add("X-Frame-Timestamp", timestamp.ToString());
        request.Headers.ExpectContinue = false;
        if (width > 0)
        {
            request.Headers.Add("X-Frame-Width", width.ToString());
            request.Headers.Add("X-Frame-Height", height.ToString());
            request.Headers.Add("X-Frame-Stride", stride.ToString());
        }

        using var response = await LocalClient.SendAsync(request, cancellation).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
    }

    private void OnGUI()
    {
        if (!showDebugOverlay)
            return;

        float width = Mathf.Min(360f, Screen.width - 24f);
        const float height = 162f;
        float bottomMargin = Mathf.Max(82f, Screen.height * 0.105f);
        GUILayout.BeginArea(new Rect(12f, Screen.height - height - bottomMargin, width, height), GUI.skin.box);
        GUILayout.Label("SAFE-AR | " + source);
        GUILayout.Label(status);
        if (Latest != null && Latest.tracking)
        {
            GUILayout.Label($"{Latest.gesture}  {Latest.confidence:P1}");
            if (Latest.hand_position?.Length == 2)
                GUILayout.Label($"Posisi tangan: {Latest.hand_position[0]:F2}, {Latest.hand_position[1]:F2}");
        }

#if UNITY_EDITOR
        if (GUILayout.Button("Uji gambar tangan"))
        {
            var path = UnityEditor.EditorUtility.OpenFilePanel("Gambar tangan", Application.dataPath, "jpg,jpeg,png");
            if (!string.IsNullOrEmpty(path))
            {
                var contentType = Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase)
                    ? "image/png"
                    : "image/jpeg";
                SubmitSample(File.ReadAllBytes(path), contentType);
            }
        }
        if (sampleMode && GUILayout.Button("Kembali ke Vuforia"))
        {
            CancelRequest();
            sampleMode = false;
            Latest = null;
            source = "Vuforia";
#if SAFE_AR_VUFORIA
            status = formatRegistered ? "Menunggu frame kamera." : "Menunggu kamera Vuforia.";
#else
            status = "Paket Vuforia Engine 11 belum terpasang.";
#endif
        }
#endif
        GUILayout.Label("F9: Tutup panel debug");
        GUILayout.EndArea();
    }
}