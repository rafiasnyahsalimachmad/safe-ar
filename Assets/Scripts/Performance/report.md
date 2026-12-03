# Performance & Optimization Report — S.A.F.E. AR

**Penanggung Jawab:** Muhammad Axelle Sandieka Putra  
**Status Dokumen:** Draft / Menunggu Hasil Pengujian Integrasi  
**Tanggal Pengujian:** `[YYYY-MM-DD]`  
**Commit / Build:** `[isi hash commit]`

---

## 1. Ringkasan Eksekutif

Laporan ini mendokumentasikan evaluasi performa sistem **S.A.F.E. AR** yang mengintegrasikan deteksi gestur tangan berbasis Python (MediaPipe + model klasifikasi gestur) dengan rendering hologram AR real-time di Unity. Pengukuran berfokus pada stabilitas frame rate (FPS), frame time, penggunaan memori, beban rendering (draw calls & triangle count), serta dampak penerapan Level of Detail (LOD).

**Target Performa:**
- **Frame Rate (FPS):** Minimal 30 FPS (target ideal 60 FPS) saat tracking aktif dan hologram tampil.
- **Frame Time:** Maksimal 33.3 ms (target ideal di bawah 16.6 ms).
- **Memori:** Penggunaan RAM stabil tanpa indikasi kebocoran memori (*memory leak*) selama sesi berlangsung.

---

## 2. Lingkungan Pengujian

| Komponen | Spesifikasi |
| :--- | :--- |
| **Sistem Operasi** | `[Isi saat pengujian]` |
| **CPU** | `[Isi saat pengujian]` |
| **GPU** | `[Isi saat pengujian]` |
| **RAM** | `[Isi saat pengujian]` |
| **Webcam** | `[Resolusi & FPS webcam]` |
| **Versi Unity** | `[Isi versi Unity project]` |
| **Python Environment** | `[Versi Python & MediaPipe]` |

---

## 3. Instrumen & Metodologi Pengujian

Pengambilan data dilakukan melalui tiga komponen di `Assets/Scripts/Performance/`:
1. **`PerformanceHUD.cs`:** Overlay pemantauan real-time (FPS, Min/Max FPS, Frame Time, Allocated Memory, Draw Calls, Triangles, dan opsional AI Latency). Hotkey: `F3` (Toggle HUD), `F4` (Reset Min/Max).
2. **`PerformanceRecorder.cs`:** Merekam metrik performa setiap 0.2 detik ke file CSV (`PerformanceLogs/`) dan menghitung ringkasan statistik (Avg FPS, 1% Low FPS, Min FPS, Avg Frame Time, Peak RAM). Hotkey: `F9` (Start/Stop Recording) atau via Context Menu di Inspector.
3. **`LODBenchmark.cs`:** Menguji performa secara otomatis pada `LOD_0` (High), `LOD_1` (Medium), `LOD_2` (Low), dan `LOD_Auto` dengan durasi *warmup* 2 detik dan *measurement* 5 detik per level, lalu mengekspor tabel ringkasan ke CSV dan Console. Hotkey: `F10` atau via Context Menu di Inspector.

### Skenario Pengujian
- **S1 — Idle (Baseline):** `MainScene` aktif tanpa koneksi Python dan tanpa hologram.
- **S2 — Webcam + Tracking Aktif:** `WebcamBackground` aktif dan menerima data gestur dari `tracking_service.py` tanpa hologram tampil.
- **S3 — Single Hologram:** Tracking aktif + 1 hologram darurat aktif (misal `DangerBeacon` / `MedicalKit`) beserta animasi dan panel UI.
- **S4 — Multi Hologram / Stress Test:** Tracking aktif + beberapa hologram + `SupplyBox` dan `ReceivingZone` aktif bersamaan.

---

## 4. Hasil Pengukuran Skenario Utama

| Skenario | Avg FPS | 1% Low FPS | Min FPS | Avg Frame Time (ms) | Peak RAM (MB) | Avg Draw Calls | Avg Triangles | AI Latency (ms) |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| S1 — Idle (Baseline) | - | - | - | - | - | - | - | N/A |
| S2 — Webcam + Tracking | - | - | - | - | - | - | - | - |
| S3 — Single Hologram | - | - | - | - | - | - | - | - |
| S4 — Multi Hologram | - | - | - | - | - | - | - | - |

> *Catatan: Angka akan diisi berdasarkan output CSV `PerformanceRecorder.cs` setelah pengujian pada scene terintegrasi.*

---

## 5. Hasil LOD Benchmark

| LOD Level | Avg FPS | 1% Low FPS | Min FPS | Frame Time (ms) | Peak RAM (MB) | Avg Draw Calls | Avg Triangles |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| LOD_0 (High) | - | - | - | - | - | - | - |
| LOD_1 (Medium) | - | - | - | - | - | - | - |
| LOD_2 (Low) | - | - | - | - | - | - | - |
| LOD_Auto | - | - | - | - | - | - | - |

### Analisis LOD
- **Reduksi Geometri:** `[Isi persentase penurunan triangle dari LOD 0 ke LOD 2]`
- **Dampak ke FPS:** `[Isi peningkatan Avg FPS dan 1% Low FPS]`
- **Kualitas Visual:** `[Catat apakah perpindahan LOD terlihat halus pada jarak penggunaan AR]`

---

## 6. Analisis Bottleneck & Rekomendasi Optimasi

### Potensi Bottleneck
1. **CPU & IPC Overhead (Python ke Unity):** Pemrosesan frame webcam di Python dan parsing data tiap frame di `GestureReceiver` berpotensi menimbulkan lonjakan *garbage collection* jika alokasi objek/string tidak diminimalkan.
2. **GPU Overdraw pada Shader Hologram:** Material transparan atau efek *glow* pada hologram (`DangerBeacon`, `SafeShield`) dapat meningkatkan beban *fillrate* pada GPU kelas entry-level.
3. **Canvas Rebuild pada UI AR:** Pembaruan posisi panel (`ARPanelAnchor`) tiap frame dapat memicu *Canvas rebuild* apabila disatukan dalam satu Canvas dengan elemen statis.

### Rekomendasi Optimasi
- **Pre-instantiation / Object Pooling:** Muat prefab hologram sejak awal lalu gunakan `SetActive(true/false)` dibanding `Instantiate`/`Destroy` berulang saat gestur berganti.
- **Konfigurasi LODGroup:** Terapkan 2–3 tingkatan detail pada prefab hologram berpoligon tinggi sesuai jarak tampil terhadap kamera.
- **Pembatasan Rate Stream AI:** Batasi pengiriman paket dari `tracking_service.py` di kisaran 30 Hz agar seimbang antara responsivitas gestur dan beban thread utama Unity.
- **Pembatasan Resolusi Webcam:** Gunakan resolusi 640×480 @ 30 FPS pada `WebCamTexture` untuk menjaga kestabilan *frame time*.

---

## 7. Kesimpulan

`[Akan dilengkapi setelah seluruh data skenario S1–S4 dan LOD Benchmark terkumpul.]`
