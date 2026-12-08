# S.A.F.E. AR — Kelompok 6

S.A.F.E. AR (Signal Assistance & Field Emergency AR) adalah proyek augmented reality untuk menyampaikan lima jenis sinyal bantuan melalui gestur tangan. Proyek Unity berada di `Assets/`, `Packages/`, dan `ProjectSettings/`. Versi editor yang tercatat di checkout ini adalah [Unity 2022.3.62f3](ProjectSettings/ProjectVersion.txt).

Pipeline Python di `ai/` menyiapkan gambar HaGRID dan mengubah gestur target menjadi vektor 63 fitur dari 21 landmark MediaPipe. Model gestur yang sudah dilatih berada di `ai/models/gesture_classifier.joblib`. `ai/tracking_service.py` menerima frame dari Unity dan mengirim kembali hasil pelacakan melalui named pipe di Windows.

| Sinyal S.A.F.E. AR | Label HaGRID | Gestur |
| --- | --- | --- |
| `DANGER_STOP` | `palm` | Telapak terbuka dengan jari direntangkan |
| `NEED_MEDICAL` | `fist` | Tangan terkepal |
| `EVACUATION` | `one` | Satu telunjuk terangkat |
| `SAFE` | `ok` | Ibu jari dan telunjuk membentuk lingkaran |
| `NEED_LOGISTICS` | `three` | Tiga jari terangkat |

## Pipeline Python

| File | Fungsi |
| --- | --- |
| `ai/inspect_hagrid.py` | Memeriksa struktur ZIP, label, split, dan anotasi HaGRID |
| `ai/hagrid_source.py` | Membaca sumber ZIP lokal atau HTTP Range dan memeriksa anotasi |
| `ai/filter_hagrid.py` | Mengekspor lima kelas dan metadata sumber |
| `ai/validate_dataset.py` | Memvalidasi JPEG dan membuat laporan serta contact sheet |
| `ai/extract_landmarks.py` | Memilih tangan sesuai anotasi dan mengekspor landmark, fitur, serta status per gambar |
| `ai/feature_extractor.py` | Mengembalikan koordinat dari crop ke gambar sumber dan menormalkan fitur |
| `ai/validate_landmarks.py` | Memeriksa pasangan CSV, menghitung ulang fitur, dan membuat laporan serta overlay |

### Instalasi

Jalankan perintah dari akar clone `safe-ar` dengan Python 3.12.

```sh
python3.12 -m venv .venv
source .venv/bin/activate
python -m pip install -r ai/requirements.txt
```

Di Windows, buat lingkungan dengan `py -3.12 -m venv .venv` dan aktifkan melalui `.venv\Scripts\Activate.ps1` di PowerShell. Perintah pipeline berikut sama setelah lingkungan aktif.

### Menghubungkan Python ke Unity di Windows

Jalankan layanan ini di PowerShell terpisah sebelum menekan Play di Unity. Terminal harus menampilkan `SAFE-AR gesture service ready (Windows named pipe)` dan tetap terbuka selama pengujian.

```powershell
.\.venv\Scripts\python.exe .\ai\tracking_service.py --transport pipe
```

`GestureReceiver` pada ARCamera Vuforia mengirim frame melalui `SafeAR.Gesture.v1`. Python mengembalikan `gesture`, `confidence`, `hand_position`, `tracking`, `status`, dan `timestamp`. Label dikonfirmasi setelah mendapat 5 suara dari 7 frame terakhir dengan confidence minimal 0,60. Untuk satu atau dua frame berturut-turut tanpa deteksi tangan yang valid, `TRACKING_HOLD` mempertahankan sinyal aktif di posisi terakhir dengan confidence terakhir yang terukur. Jika belum ada sinyal aktif atau gangguan mencapai frame ketiga, `NO_HAND` menandai hilangnya pelacakan dan Unity menyembunyikan hologram otomatis. Jika Unity menampilkan timeout saat membuka named pipe, periksa apakah layanan di atas masih berjalan.

### Menghasilkan dataset dari sumber

Gunakan folder tujuan yang baru untuk eksperimen baru. Saat satu set ekspor sudah tersedia di lokasi default, script ekstraksi melewatinya. Step 1 dapat memakai `--archive /path/ke/hagrid-sample-120k-384p.zip` untuk membaca ZIP lokal. Step 2 memakai model Hand Landmarker yang disertakan di repository dan dapat mengambil bundel yang sama jika file lokal belum tersedia. [Model MediaPipe](ai/models/README.md)

```sh
python ai/inspect_hagrid.py
python ai/filter_hagrid.py
python ai/validate_dataset.py
python ai/extract_landmarks.py
python ai/validate_landmarks.py
```

Checkout branch yang memuat dataset menyediakan semua JPEG, empat CSV, skema fitur, dan model. Validasi salinan yang sudah tersedia dari akar repository.

```sh
python ai/validate_dataset.py --check-only
python ai/validate_landmarks.py --check-only
```

Jika ada JPEG yang hilang dari salinan kerja, `python ai/filter_hagrid.py --repair` dapat mengambil kembali file yang diperlukan. Opsi `--check-only` mempertahankan laporan dan gambar pratinjau.

`--output` memilih direktori hasil atau direktori yang divalidasi. `--source` pada kedua script landmark memilih folder yang berisi `metadata.csv` dan JPEG hasil Step 1.

## Dataset, lisensi, dan hasil

Sumber Step 1 adalah sampel HaGRID 384p oleh cj-mills. Dataset card mencantumkan CC BY-SA 4.0, dan repo HaGRID merujuk pada lisensi publik HaGRID tersendiri. Saat membagikan materi, cantumkan atribusi, pertahankan tautan lisensi, dan nyatakan perubahan sesuai ketentuan sumber. [Dataset card](https://huggingface.co/datasets/cj-mills/hagrid-sample-120k-384p) · [Lisensi HaGRID](https://github.com/hukenovs/hagrid/blob/master/license/en_us.pdf)

Git menyimpan **35.134 JPEG HaGRID** beserta metadata, CSV untuk **34.061 vektor valid**, log **1.073 kegagalan**, gambar pratinjau, dan bundel Hand Landmarker. Cache yang dapat dibuat ulang tetap lokal. [Rincian dataset](ai/dataset/README.md)

- [Laporan Step 1](docs/dataset_report.md)
- [Laporan Step 2](docs/extraction_report.md)
- [Skema 63 fitur](docs/feature_schema.json)
