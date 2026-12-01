using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Panduan onboarding mandiri 3 halaman saat aplikasi pertama kali dibuka.
/// Menjelaskan cara kerja S.A.F.E. AR, 5 gestur tangan darurat, tombol kontrol, dan fallback keyboard 1-5
/// tanpa memerlukan instruksi lisan dari tim.
/// </summary>
public class OnboardingUI : MonoBehaviour
{
    private const string FirstRunPrefsKey = "SAFE_AR_ONBOARDING_COMPLETED";

    private struct OnboardingPageData
    {
        public string Title;
        public string Body;
        public bool ShowGestureCards;

        public OnboardingPageData(string title, string body, bool showGestureCards)
        {
            Title = title;
            Body = body;
            ShowGestureCards = showGestureCards;
        }
    }

    private static readonly OnboardingPageData[] Pages =
    {
        new OnboardingPageData(
            "Selamat Datang di S.A.F.E. AR",
            "S.A.F.E. AR (Signal Assistance & Field Emergency AR) membaca gestur tangan melalui webcam secara otomatis dan menampilkan hologram serta panel informasi di sebelah tangan Anda.\n\n" +
            "• Arahkan satu tangan ke kamera hingga indikator status berubah menjadi RECOGNIZED (#27AE60).\n" +
            "• Panel informasi melayang di samping hologram dan tetap terbaca walau pelacakan sempat terputus.\n" +
            "• Jika kondisi kamera/cahaya menyulitkan, gunakan tombol angka 1–5 sebagai cadangan.",
            false),
        new OnboardingPageData(
            "5 Gestur Darurat yang Dikenali",
            "Tunjukkan salah satu gestur di bawah ini dengan jelas di depan webcam:",
            true),
        new OnboardingPageData(
            "Kontrol Aksi & Fallback Keyboard",
            "Anda dapat mengendalikan sinyal secara langsung lewat panel AR atau keyboard:\n\n" +
            "• CLEAR SIGNAL (atau tombol [C]) : Membatalkan sinyal yang salah prediksi dan mereset panel.\n" +
            "• RELEASE SUPPLY (atau tombol [R]) : Muncul KHUSUS saat gestur NEED_LOGISTICS aktif untuk menjatuhkan Supply Box ke Receiving Zone.\n" +
            "• Tombol [1] – [5] : Mengaktifkan sinyal darurat secara manual jika tangan tidak terbaca.\n" +
            "• Tombol [H] atau '? Panduan' : Membuka atau menutup panduan ini kapan saja.",
            false)
    };

    [Header("Konfigurasi Awal")]
    [SerializeField] private bool showOnStart = true;
    [SerializeField] private bool usePlayerPrefsFirstRun = false;

    [Header("Referensi UI")]
    [SerializeField] private GameObject onboardingOverlayRoot;
    [SerializeField] private GameObject reopenHelpButtonRoot;
    [SerializeField] private GameObject gestureCardsContainer;
    [SerializeField] private Text pageTitleText;
    [SerializeField] private Text pageBodyText;
    [SerializeField] private Text pageIndicatorText;

    [Header("Tombol Navigasi")]
    [SerializeField] private Button previousButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private Button startButton;
    [SerializeField] private Button skipButton;
    [SerializeField] private Button reopenHelpButton;
    [SerializeField] private GestureFeedbackController feedbackController;

    public bool IsOpen { get; private set; }
    public int CurrentPageIndex { get; private set; }

    public event Action OnOnboardingOpened;
    public event Action OnOnboardingClosed;

    private void Awake()
    {
        if (onboardingOverlayRoot == null)
        {
            onboardingOverlayRoot = gameObject;
        }
    }

    private void OnEnable()
    {
        RegisterButtonListeners();
    }

    private void OnDisable()
    {
        UnregisterButtonListeners();
    }

    private void Start()
    {
        bool shouldOpen = showOnStart;
        if (shouldOpen && usePlayerPrefsFirstRun && PlayerPrefs.GetInt(FirstRunPrefsKey, 0) == 1)
        {
            shouldOpen = false;
        }

        if (shouldOpen)
        {
            Open();
        }
        else
        {
            ApplyOpenState(false);
        }
    }

    public void Open()
    {
        CurrentPageIndex = 0;
        ApplyOpenState(true);
        RenderCurrentPage();
        OnOnboardingOpened?.Invoke();
    }

    public void Close()
    {
        if (feedbackController != null)
        {
            feedbackController.PlayButtonClickFeedback(
                startButton != null ? startButton.transform : null,
                startButton != null ? startButton.targetGraphic : null);
        }

        if (usePlayerPrefsFirstRun)
        {
            PlayerPrefs.SetInt(FirstRunPrefsKey, 1);
            PlayerPrefs.Save();
        }

        ApplyOpenState(false);
        OnOnboardingClosed?.Invoke();
    }

    public void Toggle()
    {
        if (IsOpen)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

    public void NextPage()
    {
        if (feedbackController != null)
        {
            feedbackController.PlayButtonClickFeedback(
                nextButton != null ? nextButton.transform : null,
                nextButton != null ? nextButton.targetGraphic : null);
        }

        if (CurrentPageIndex < Pages.Length - 1)
        {
            ShowPage(CurrentPageIndex + 1);
        }
        else
        {
            Close();
        }
    }

    public void PreviousPage()
    {
        if (feedbackController != null)
        {
            feedbackController.PlayButtonClickFeedback(
                previousButton != null ? previousButton.transform : null,
                previousButton != null ? previousButton.targetGraphic : null);
        }

        if (CurrentPageIndex > 0)
        {
            ShowPage(CurrentPageIndex - 1);
        }
    }

    public void ShowPage(int index)
    {
        CurrentPageIndex = Mathf.Clamp(index, 0, Pages.Length - 1);
        RenderCurrentPage();
    }

    public static void ResetFirstRunFlag()
    {
        PlayerPrefs.DeleteKey(FirstRunPrefsKey);
        PlayerPrefs.Save();
    }

    public void BindReferences(
        GameObject overlayRoot,
        GameObject helpButtonRoot,
        GameObject cardsContainer,
        Text titleText,
        Text bodyText,
        Text indicatorText,
        Button prevBtn,
        Button nextBtn,
        Button startBtn,
        Button skipBtn,
        Button helpBtn,
        GestureFeedbackController feedback)
    {
        UnregisterButtonListeners();

        onboardingOverlayRoot = overlayRoot;
        reopenHelpButtonRoot = helpButtonRoot;
        gestureCardsContainer = cardsContainer;
        pageTitleText = titleText;
        pageBodyText = bodyText;
        pageIndicatorText = indicatorText;
        previousButton = prevBtn;
        nextButton = nextBtn;
        startButton = startBtn;
        skipButton = skipBtn;
        reopenHelpButton = helpBtn;
        feedbackController = feedback;

        if (isActiveAndEnabled)
        {
            RegisterButtonListeners();
        }

        RenderCurrentPage();
    }

    private void RegisterButtonListeners()
    {
        if (previousButton != null) previousButton.onClick.AddListener(PreviousPage);
        if (nextButton != null) nextButton.onClick.AddListener(NextPage);
        if (startButton != null) startButton.onClick.AddListener(Close);
        if (skipButton != null) skipButton.onClick.AddListener(Close);
        if (reopenHelpButton != null) reopenHelpButton.onClick.AddListener(Open);
    }

    private void UnregisterButtonListeners()
    {
        if (previousButton != null) previousButton.onClick.RemoveListener(PreviousPage);
        if (nextButton != null) nextButton.onClick.RemoveListener(NextPage);
        if (startButton != null) startButton.onClick.RemoveListener(Close);
        if (skipButton != null) skipButton.onClick.RemoveListener(Close);
        if (reopenHelpButton != null) reopenHelpButton.onClick.RemoveListener(Open);
    }

    private void ApplyOpenState(bool open)
    {
        IsOpen = open;
        if (onboardingOverlayRoot != null)
        {
            onboardingOverlayRoot.SetActive(open);
        }

        if (reopenHelpButtonRoot != null)
        {
            reopenHelpButtonRoot.SetActive(!open);
        }
    }

    private void RenderCurrentPage()
    {
        OnboardingPageData page = Pages[CurrentPageIndex];

        if (pageTitleText != null)
        {
            pageTitleText.text = page.Title;
        }

        if (pageBodyText != null)
        {
            pageBodyText.text = page.Body;
        }

        if (pageIndicatorText != null)
        {
            pageIndicatorText.text = $"Halaman {CurrentPageIndex + 1} / {Pages.Length}";
        }

        if (gestureCardsContainer != null)
        {
            gestureCardsContainer.SetActive(page.ShowGestureCards);
        }

        bool isFirst = CurrentPageIndex == 0;
        bool isLast = CurrentPageIndex == Pages.Length - 1;

        if (previousButton != null)
        {
            previousButton.gameObject.SetActive(!isFirst);
        }

        if (nextButton != null)
        {
            nextButton.gameObject.SetActive(!isLast);
        }

        if (startButton != null)
        {
            startButton.gameObject.SetActive(isLast);
        }
    }
}
