
import sys
import cv2
import joblib
import numpy as np
import mediapipe as mp

from pathlib import Path

# Atur lokasi folder dan file yang dibutuhkan
AI_DIR = Path(__file__).resolve().parent
MODEL_DIR = AI_DIR / "models"
DATASET_DIR = AI_DIR / "dataset" / "processed"

sys.path.insert(0, str(AI_DIR))

from feature_extractor import normalize_landmarks
from gesture_stabilizer import GestureStabilizer


MODEL_PATH = MODEL_DIR / "gesture_classifier.joblib"
TASK_PATH = MODEL_DIR / "hand_landmarker.task"
SCHEMA_PATH = DATASET_DIR / "feature_schema.json"

CONFIDENCE_THRESHOLD = 0.60
MAX_BAD_FRAMES = 3


# Periksa file sebelum program dijalankan
for path in [MODEL_PATH, TASK_PATH, SCHEMA_PATH]:
    if not path.exists():
        raise FileNotFoundError(f"File tidak ditemukan: {path}")


# Muat model gesture
bundle = joblib.load(MODEL_PATH)

model = bundle["model"]
feature_order = bundle["feature_order"]
class_indices = {label: index for index, label in enumerate(model.classes_)}


# Siapkan stabilizer untuk tangan kiri dan kanan
stabilizers = {
    hand: GestureStabilizer(min_confidence=CONFIDENCE_THRESHOLD, max_bad_frames=MAX_BAD_FRAMES)
    for hand in ("Left", "Right")
}


# Ambil array landmark dari hasil normalisasi
def get_normalized_array(result):
    if result is None:
        return None

    # Hasil normalisasi bisa berupa array atau tuple
    candidates = result if isinstance(result, tuple) else (result,)

    for candidate in candidates:
        if candidate is None:
            continue

        try:
            array = np.asarray(candidate, dtype=np.float64)
        except (TypeError, ValueError):
            continue

        # Pastikan jumlah landmark dan fiturnya sesuai
        if array.shape == (21, 3):
            return array

        if array.size == 63:
            return array.reshape(21, 3)

    raise ValueError(
        "Hasil normalisasi tidak memiliki 21 landmark dengan 3 koordinat."
    )


# Siapkan MediaPipe Hand Landmarker
BaseOptions = mp.tasks.BaseOptions
HandLandmarker = mp.tasks.vision.HandLandmarker
HandLandmarkerOptions = mp.tasks.vision.HandLandmarkerOptions
RunningMode = mp.tasks.vision.RunningMode

options = HandLandmarkerOptions(
    base_options=BaseOptions(model_asset_path=str(TASK_PATH)),
    running_mode=RunningMode.IMAGE,
    num_hands=2,
    min_hand_detection_confidence=0.5,
    min_hand_presence_confidence=0.5,
    min_tracking_confidence=0.5,
)

detector = HandLandmarker.create_from_options(options)


# Buka webcam
cap = cv2.VideoCapture(0)

if not cap.isOpened():
    detector.close()
    raise RuntimeError("Webcam tidak bisa dibuka.")

print("Webcam berjalan. Tekan Q untuk keluar.")


try:
    while True:
        ret, frame = cap.read()

        if not ret:
            print("Gagal membaca frame dari webcam.")
            break

        # Balik gambar seperti cermin
        frame = cv2.flip(frame, 1)

        height, width, _ = frame.shape

        # Ubah gambar ke format RGB
        rgb_frame = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)

        mp_image = mp.Image(
            image_format=mp.ImageFormat.SRGB,
            data=rgb_frame
        )

        # Deteksi tangan
        result = detector.detect(mp_image)

        processed_hands = set()

        if result.hand_landmarks:
            for hand_index, hand_landmarks in enumerate(result.hand_landmarks):

                # Kenali tangan kiri atau kanan
                handedness = result.handedness[hand_index][0].category_name

                if handedness not in stabilizers or handedness in processed_hands:
                    continue

                # Ambil koordinat 21 landmark tangan
                landmarks = np.array([
                    [lm.x, lm.y, lm.z]
                    for lm in hand_landmarks
                ], dtype=np.float64)

                # Normalisasi landmark
                normalized_result = normalize_landmarks(
                    landmarks,
                    image_size=(width, height),
                    handedness=handedness
                )

                # Ambil array landmark dari hasil normalisasi
                normalized = get_normalized_array(normalized_result)

                if normalized is None:
                    continue

                processed_hands.add(handedness)

                # Ubah landmark menjadi fitur untuk model
                features = normalized.flatten().reshape(1, -1)

                if features.shape[1] != len(feature_order):
                    raise ValueError(
                        f"Jumlah fitur tidak sesuai. "
                        f"Diharapkan {len(feature_order)}, "
                        f"didapat {features.shape[1]}."
                    )

                # Prediksi gesture
                probabilities = model.predict_proba(features)[0]

                predicted_index = int(np.argmax(probabilities))
                predicted_label = model.classes_[predicted_index]
                confidence = float(probabilities[predicted_index])

                # Stabilkan hasil prediksi
                stable_label = stabilizers[handedness].update(
                    predicted_label,
                    confidence
                )

                # Gambar titik landmark pada tangan
                for lm in hand_landmarks:
                    x = int(lm.x * width)
                    y = int(lm.y * height)

                    cv2.circle(
                        frame,
                        (x, y),
                        4,
                        (0, 255, 0),
                        -1
                    )

                # Tentukan teks dan warna hasil prediksi
                displayed_confidence = confidence
                if stable_label is not None:
                    displayed_confidence = float(probabilities[class_indices[stable_label]])
                    display_label = stable_label
                    color = (0, 255, 0)
                    if predicted_label != stable_label or confidence < CONFIDENCE_THRESHOLD:
                        display_label += " (HELD)"
                        color = (0, 255, 255)
                elif confidence < CONFIDENCE_THRESHOLD:
                    display_label = "LOW CONFIDENCE"
                    color = (0, 0, 255)
                else:
                    display_label = "STABILIZING..."
                    color = (0, 255, 255)

                # Tampilkan hasil gesture
                text = (
                    f"{handedness}: {display_label} "
                    f"({displayed_confidence:.2f})"
                )

                wrist = hand_landmarks[0]
                text_x = int(wrist.x * width)
                text_y = int(wrist.y * height) - 20

                cv2.putText(
                    frame,
                    text,
                    (max(10, text_x), max(30, text_y)),
                    cv2.FONT_HERSHEY_SIMPLEX,
                    0.6,
                    color,
                    2
                )

        # Catat satu frame yang hilang untuk setiap tangan tanpa landmark yang bisa dipakai.
        for row, (hand, stabilizer) in enumerate(stabilizers.items()):
            if hand in processed_hands:
                continue
            stable_label = stabilizer.update(None, 0.0)
            status = f"{stable_label} (HELD)" if stable_label else "TRACKING LOST"
            color = (0, 255, 255) if stable_label else (0, 0, 255)
            cv2.putText(
                frame,
                f"{hand}: {status}",
                (10, 30 + row * 25),
                cv2.FONT_HERSHEY_SIMPLEX,
                0.6,
                color,
                2,
            )

        # Tampilkan webcam
        cv2.imshow("S.A.F.E. AR - Gesture Detection", frame)

        # Tekan Q untuk keluar
        if cv2.waitKey(1) & 0xFF == ord("q"):
            break

finally:
    # Tutup semua resource
    cap.release()
    detector.close()
    cv2.destroyAllWindows()
