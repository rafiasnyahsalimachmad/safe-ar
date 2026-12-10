# Pengukuran performa SAFE-AR

Kelompok 6 · Muhammad Axelle Sandieka Putra · Unity 2022.3.62f3

Pedoman, bagian 4.5 dan pilihan D (Visibilitas dan LOD), meminta panel waktu per frame dan jumlah segitiga serta pengukuran sebelum dan sesudah optimasi. Anggaran Kelompok 6 adalah **250.000 segitiga per adegan**. Proposal memperkirakan beban di bawah **25.000 segitiga** dan memilih LOD sebagai tindakan optimasi.

## Implementasi

`mainscene.unity` memiliki objek **Performance** yang menyimpan HUD, pencatat metrik, dan pengujian A/B. HUD menampilkan rata-rata waktu frame dalam jendela sekitar 0,25 detik, FPS, serta jumlah segitiga yang diproses Unity pada frame terakhir. Counter render dapat mencakup geometri UI dan render pass tambahan. [Unity Rendering Profiler](https://docs.unity3d.com/2022.3/Documentation/Manual/ProfilerRendering.html)

| Hologram | LOD 0 | LOD 1 |
| --- | --- | --- |
| SafeShield | Pelat, tanda centang, dan rim | Pelat dan tanda centang |
| DangerBeacon | Alas, lampu, dan dua mesh sinar | Alas, lampu, dan satu mesh sinar |

Unity memilih LOD berdasarkan ukuran relatif hologram di layar dan pengaturan `LOD Bias` pada profil kualitas. Ambang kedua prefab adalah 0,75 sebelum memperhitungkan profil kualitas. LOD 1 tetap tersedia hingga batas tampilan kamera. Jarak anchor bawaan adalah 1,5 unit dari kamera, sehingga perubahan jarak tangan fisik belum mengubah kedalaman hologram secara langsung. [Unity LOD Group](https://docs.unity3d.com/2022.3/Documentation/Manual/class-LODGroup.html)

## Audit mesh di Unity Editor

Jumlah berikut dihitung dari indeks mesh pada renderer yang terdaftar di tiap LOD prefab.

| Hologram | Segitiga mesh LOD 0 | Segitiga mesh LOD 1 | Pengurangan |
| --- | ---: | ---: | ---: |
| SafeShield | 1.560 | 792 | 768 (49,2%) |
| DangerBeacon | 872 | 860 | 12 (1,4%) |

## Hasil uji render sebelum dan sesudah LOD

Uji 10 Desember 2026 memakai Development Build Windows, Direct3D 11, Intel Core i3-1215U dan Intel UHD Graphics. Kamera scene utama merender ke tekstur 1280 × 720 dengan Profiler aktif, VSync nonaktif, dan FPS tanpa batas. Hologram dipilih lewat fungsi fallback keyboard, HUD disembunyikan, dan Vuforia serta pelacakan Python tidak aktif. Masing-masing fase memakai 1 detik pemanasan dan 5 detik pengukuran pada posisi kamera dan anchor yang sama.

| Hologram | Waktu rata-rata LOD 0 → LOD 1 | Rata-rata segitiga render LOD 0 → LOD 1 | Puncak segitiga render LOD 0 → LOD 1 | Bukti |
| --- | ---: | ---: | ---: | --- |
| SafeShield | 2,369 → 2,156 ms | 4.516 → 2.212 | 4.516 → 2.212 | [CSV](performance_evidence/safe_shield.csv) |
| DangerBeacon | 2,376 → 2,392 ms | 4.684 → 4.633 | 4.802 → 4.754 | [CSV](performance_evidence/danger_beacon.csv) |

Pada SafeShield, penghilangan rim mengurangi segitiga yang diproses per frame sebesar 51,0%. Waktu rata-rata pada sesi ini turun 0,213 ms. Pada DangerBeacon, penghilangan satu mesh sinar menurunkan beban geometri sekitar 1,1%, sementara waktu rata-rata naik 0,016 ms. Pengukuran satu kali belum cukup untuk menyimpulkan pengaruh LOD terhadap waktu frame DangerBeacon.

Puncak tertinggi dari dua skenario setelah optimasi adalah **4.754 segitiga render**, atau **1,90%** dari batas resmi **250.000**. Angka tersebut juga di bawah perkiraan proposal **25.000**. Tiga sinyal fallback lain menghasilkan 760 segitiga untuk MedicalKit, 714 untuk EvacuationArrow, dan 806 untuk SupplyBox pada frame pemeriksaan. Anggaran perangkat presentasi tetap perlu dicek pada sesi dengan webcam dan tracking aktif.

## Verifikasi setelah merge

Di Unity Editor pada clone tim, SafeShield menghasilkan rata-rata 5.284 segitiga render di LOD 0 dan 2.981 di LOD 1. Waktu rata-rata per frame pada sesi ini adalah 6,632 ms dan 9,148 ms. Webcam Vuforia menampilkan gambar dan hologram dipicu lewat keyboard. Dua skenario pengukuran di atas memakai konfigurasi Development Build dan dicatat dalam CSV terpisah.

## Cara mengulang pengukuran

1. Buka `Assets/Scenes/mainscene.unity` di Unity 2022.3.62f3. Tekan **Play** dan fokuskan Game view. HUD tampil otomatis di scene utama. Tekan **F8** untuk menyembunyikan atau menampilkannya kembali.
2. Tekan **4** untuk SafeShield atau **1** untuk DangerBeacon. Gunakan isyarat keyboard saat pengukuran A/B agar posisi hologram tetap di tengah. Pertahankan resolusi, Quality Level, dan status HUD sepanjang uji.
3. Tekan **F7**. Pengujian memaksa LOD 0, memanaskan render selama 1 detik, lalu mencatat 5 detik. Prosedur diulang untuk LOD 1 pada hologram yang sama. Pemilihan LOD otomatis kembali aktif setelah pengujian.
4. Buka Console dan cari pesan `SAFE-AR benchmark LOD` untuk menemukan file CSV di `Application.persistentDataPath`. CSV mencatat rata-rata waktu frame, FPS, rata-rata dan puncak segitiga, serta konfigurasi perangkat. Bandingkan puncak segitiga render dengan anggaran 250.000.

Jika ingin melihat perpindahan otomatis saat presentasi, buka prefab di Inspector dan geser pratinjau kamera pada komponen **LOD Group**. Untuk hasil pembanding di perangkat presentasi, jalankan pengujian beberapa kali dengan pengaturan yang sama.

## Pengukuran dengan webcam

Entri `Packages/com.ptc.vuforia.engine-11.1.3.tgz` dalam ZIP berisi pointer Git LFS. Di checkout Git asli kelompok, unduh paket dengan `git lfs pull --include="Packages/com.ptc.vuforia.engine-11.1.3.tgz"`, lalu buka proyek di Unity. Jalankan layanan Python sesuai README untuk mengukur frame time pada sesi AR dengan webcam dan tracking aktif. Catat perangkat, resolusi, profil kualitas, kondisi tracking, dan puncak segitiga.
