
from collections import Counter, deque


class GestureStabilizer:
    """
    Menstabilkan hasil prediksi gesture menggunakan
    majority voting dari beberapa frame terakhir.
    """

    def __init__(self, window_size=7, min_votes=5):
        if window_size < 1:
            raise ValueError("window_size harus minimal 1.")

        if not 1 <= min_votes <= window_size:
            raise ValueError("min_votes harus antara 1 dan window_size.")

        self.history = deque(maxlen=window_size)
        self.min_votes = min_votes
        self.current_gesture = None

    def update(self, gesture, confidence):
        """
        Menerima label dan confidence dari model.
        Mengembalikan gesture yang sudah distabilkan.
        """

        if gesture is None or confidence < 0.60:
            self.history.clear()
            self.current_gesture = None
            return None

        self.history.append(gesture)

        counts = Counter(self.history)
        best_gesture, votes = counts.most_common(1)[0]

        if votes >= self.min_votes:
            self.current_gesture = best_gesture

        return self.current_gesture

    def reset(self):
        """Menghapus riwayat prediksi."""
        self.history.clear()
        self.current_gesture = None
