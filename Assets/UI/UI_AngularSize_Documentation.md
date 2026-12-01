# Dokumentasi UI / Interaction — S.A.F.E. AR (Muthia)

Dokumen ini merangkum modul **UI / Interaction** untuk proyek **S.A.F.E. AR (Kelompok 6)** menggunakan **Unity 6000.3.23f1 (`UnityEngine.UI`)** dengan warna utama **`#27AE60`**.

---

## 1. Daftar Aset & Script

### Script C# (`Assets/Scripts/UI/`)
| File | Peran & Perilaku |
| --- | --- |
| `GestureInfoPanel.cs` | Menampilkan nama gestur (`DANGER_STOP`, `NEED_MEDICAL`, `EVACUATION`, `SAFE`, `NEED_LOGISTICS`), makna sinyal, nilai *confidence* (teks + progress bar), serta menyinkronkan status tracking dan tombol aksi. |
| `ARPanelAnchor.cs` | Menempatkan World Space Canvas secara spasial relatif terhadap jangkar tangan/hologram (*non head-locked*), mempertahankan posisi aman saat tracking hilang, dan menjaga ukuran sudut target interaktif $\ge 2^\circ$. |
| `ClearSignalButton.cs` | Mengirim aksi `CLEAR SIGNAL` ke `GestureStateManager` (Rafi) dengan *debounce* klik (`0.35s`) tanpa mengambil alih klasifikasi AI. |
| `ReleaseButtonUI.cs` | Mengirim aksi `RELEASE` ke `SupplyBoxController` (Hikari). **Hanya tampil dan aktif** ketika gestur aktif adalah `NEED_LOGISTICS`. |
| `KeyboardFallback.cs` | Fallback tombol angka `1`–`5` (`DANGER_STOP`, `NEED_MEDICAL`, `EVACUATION`, `SAFE`, `NEED_LOGISTICS`) dan pintasan utilitas (`C` = Clear, `R` = Release, `H` / `F1` = Panduan). Mendukung Input System (`Keyboard.current`) dan Legacy Input Manager. |
| `OnboardingUI.cs` | Panduan mandiri 3 halaman saat aplikasi dibuka (cara kerja S.A.F.E. AR, 5 gestur darurat, tombol kontrol & fallback keyboard) tanpa perlu arahan lisan. |
| `TrackingStatusUI.cs` | Menampilkan status pelacakan `Idle`, `Detecting` (`#2980B9`), `Recognized` (`#27AE60`), `LowConfidence` (`#F39C12`), `TrackingLost` (`#E74C3C`), dan `Disconnected`. |
| `GestureFeedbackController.cs` | Umpan balik pseudo-haptic berupa animasi tekan elastis (*press-recoil* $0.92\times \rightarrow 1.04\times \rightarrow 1.00\times$), kilatan warna (*flash*), dan audio prosedural (`AudioClip.Create`). |

### Prefab (`Assets/Prefabs/UI/`) & Sprite (`Assets/UI/`)
- **Prefabs**: `ARGestureInfoPanel.prefab`, `OnboardingOverlay.prefab`, `TrackingStatusHUD.prefab`
- **Sprites (9-slice PNG)**: `PanelCard.png`, `ButtonRounded.png`, `BadgePill.png`, `CircleDot.png`, `ProgressBarFill.png`
- **Scene Uji Mandiri**: `Assets/Scenes/UITest.unity`

---

## 2. Perhitungan Ukuran Sudut Target Interaktif ($\ge 2^\circ$)

Sesuai pedoman aksesibilitas antarmuka spasial AR, setiap target interaktif yang **dapat dipilih** harus memiliki ukuran sudut minimum $\theta \ge 2^\circ$ terhadap mata/kamera pengguna:

$$\theta = 2 \cdot \arctan\!\left(\frac{s}{2d}\right) \cdot \frac{180^\circ}{\pi}$$

dengan $s$ = dimensi fisik terkecil tombol (meter) dan $d$ = jarak kamera ke tombol (meter).

### A. Target Interaktif pada World Space AR (`ARGestureInfoPanel.prefab`)
`ARGestureInfoPanel` memakai `localScale = (0.001, 0.001, 0.001)` (`1 UI unit = 1 mm`).

| Target Interaktif | Ukuran UI (px) | Ukuran Fisik ($w \times h$) | Sudut pada $d = 1.0\text{ m}$ | Sudut pada $d = 1.5\text{ m}$ | Status ($\ge 2.00^\circ$) |
| --- | --- | --- | --- | --- | --- |
| `ClearSignalButton` | `185 x 60` | $0.185\text{ m} \times 0.060\text{ m}$ | $10.57^\circ \times \mathbf{3.44^\circ}$ | $7.06^\circ \times \mathbf{2.29^\circ}$ | **MEMENUHI** |
| `ReleaseButton` | `185 x 60` | $0.185\text{ m} \times 0.060\text{ m}$ | $10.57^\circ \times \mathbf{3.44^\circ}$ | $7.06^\circ \times \mathbf{2.29^\circ}$ | **MEMENUHI** |

Perhitungan rinci dimensi terkecil ($s = 0.060\text{ m}$):
- Pada $d = 1.0\text{ m}$: $\theta = 2 \arctan(0.060 / 2.0) = 3.437^\circ \approx \mathbf{3.44^\circ} \ge 2^\circ$.
- Pada $d = 1.5\text{ m}$: $\theta = 2 \arctan(0.060 / 3.0) = 2.292^\circ \approx \mathbf{2.29^\circ} \ge 2^\circ$.
- Selain ukuran statis di atas, `ARPanelAnchor` dilengkapi proteksi dinamis (`maintainMinAngularSize = true`, `minAngularSizeDegrees = 2.2f`) yang menghitung sudut dunia nyata setiap `RectTransform` di `interactiveTargets` dan menskalakan panel bila pengguna menjauh hingga $2.5\times$.

### B. Target Interaktif pada Screen Space Overlay (`OnboardingOverlay.prefab`)
Menggunakan `CanvasScaler` referensi `1920 x 1080` dengan kamera `FOV vertikal = 60°`:

$$\theta_{\text{vertikal}} \approx \frac{h_{\text{px}}}{1080} \times 60^\circ$$

| Target Interaktif | Ukuran UI (px) | Sudut Vertikal ($\text{FOV } 60^\circ$) | Status ($\ge 2.00^\circ$) |
| --- | --- | --- | --- |
| `PrevButton`, `NextButton`, `StartButton`, `SkipButton` | `150–174 x 56` | $\frac{56}{1080} \times 60^\circ = \mathbf{3.11^\circ}$ | **MEMENUHI** |
| `ReopenHelpButton` (`? Panduan`) | `160 x 54` | $\frac{54}{1080} \times 60^\circ = \mathbf{3.00^\circ}$ | **MEMENUHI** |

**Kesimpulan**: Target interaktif terkecil pada seluruh antarmuka memiliki sudut **$2.29^\circ$** (pada World Space $d = 1.5\text{ m}$) dan **$3.00^\circ$** (pada Screen Space), sehingga seluruh target melebihi ambang minimal **$2.00^\circ$**.

---

## 3. Penempatan Spasial (Bukan Head-Locked)

`ARGestureInfoPanel` tidak menempel pada kamera (*head-locked*), melainkan dijangkarkan oleh `ARPanelAnchor` ke `anchorTarget` (tangan/hologram) dengan `spatialOffset = (0.28, 0.14, 0)` meter:
- **Anti-oklusi**: Panel berada di kanan atas hologram sehingga objek 3D utama (Beacon, P3K, Panah, Shield, Supply Box) tetap terlihat jelas.
- **Smooth spatial follow & billboard**: Posisi mengikuti tangan secara eksponensial halus dan menghadap kamera agar teks tetap terbaca dari berbagai sudut.
- **Safe hold saat tracking hilang**: Ketika tangan keluar frame (`SetTrackingActive(false)`), panel mempertahankan posisi dunia terakhir yang valid dan menampilkan indikator `TRACKING LOST` alih-alih melompat ke wajah pengguna.

---

## 4. Umpan Balik Pseudo-Haptic Bermakna

`GestureFeedbackController` memberikan feedback yang terikat langsung pada aksi pengguna (bukan dekorasi pasif):
1. **Klik Tombol (`CLEAR SIGNAL` / Navigasi)**: Animasi *press-recoil* ($0.92\times \rightarrow 1.04\times \rightarrow 1.00\times$) + *flash* warna + bunyi klik mekanis singkat.
2. **Aksi `RELEASE` Supply Box**: Nada *latch release* berfrekuensi rendah ($320\text{ Hz} \rightarrow 180\text{ Hz}$) + kilatan hijau `#27AE60` + pemicuan jatuhnya Supply Box secara fisika.
3. **Gestur Baru Dikenali**: Nada konfirmasi ganda ($520\text{ Hz} \rightarrow 780\text{ Hz}$) + denyut skala panel ($1.03\times$).

---

## 5. Panduan Integrasi (Rafi & Hikari)

- **Untuk `GestureStateManager` (Rafi)**:
  - Panggil `gestureInfoPanel.UpdateGestureInfo(label, confidence, isTracking, threshold)` saat menerima paket prediksi Python.
  - Berlangganan `clearSignalButton.OnClearSignalRequested` atau isi field `gestureStateManagerTarget` dengan method `ClearSignal()`.
  - Berlangganan `keyboardFallback.OnFallbackGestureSelected` atau isi `gestureStateManagerTarget` dengan method `SetFallbackGesture(string label)`.
  - Hubungkan `arPanelAnchor.SetAnchorTarget(handAnchorTransform)` ke `HandAnchorController`.
- **Untuk `SupplyBoxController` (Hikari)**:
  - Berlangganan `releaseButtonUI.OnReleaseRequested` atau isi field `supplyBoxControllerTarget` dengan method `Release()`.
  - Tombol `RELEASE` otomatis hanya muncul saat label aktif adalah `NEED_LOGISTICS`.
