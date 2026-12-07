
from collections import Counter, deque


class GestureStabilizer:
    """
    Menstabilkan hasil prediksi gesture menggunakan
    majority voting dari beberapa frame terakhir.
    """

    def __init__(self, window_size=7, min_votes=5, min_confidence=0.60, max_bad_frames=3):
        if window_size < 1:
            raise ValueError("window_size harus minimal 1.")

        if not 1 <= min_votes <= window_size:
            raise ValueError("min_votes harus antara 1 dan window_size.")

        if not 0.0 <= min_confidence <= 1.0:
            raise ValueError("min_confidence harus antara 0 dan 1.")
        if max_bad_frames < 1:
            raise ValueError("max_bad_frames harus minimal 1.")
        self.min_confidence = min_confidence
        self.max_bad_frames = max_bad_frames
        self.bad_frames = 0
        self.history = deque(maxlen=window_size)
        self.min_votes = min_votes
        self.current_gesture = None

    def update(self, gesture, confidence):
        """
        Menerima label dan confidence dari model.
        Mengembalikan gesture yang sudah distabilkan.
        """

        if gesture is None or confidence < self.min_confidence:
            self.history.append(None)
            self.bad_frames += 1
            if self.bad_frames >= self.max_bad_frames:
                self.reset()
            return self.current_gesture

        self.bad_frames = 0
        self.history.append(gesture)

        counts = Counter(label for label in self.history if label is not None)
        best_gesture, votes = counts.most_common(1)[0]

        if votes >= self.min_votes:
            self.current_gesture = best_gesture

        return self.current_gesture

    def reset(self):
        """Menghapus riwayat prediksi."""
        self.history.clear()
        self.current_gesture = None
        self.bad_frames = 0
