"""Run local hand inference on images posted by the Unity camera."""
import argparse
from http.server import BaseHTTPRequestHandler, HTTPServer
from multiprocessing.connection import Listener
import json
from pathlib import Path
import struct
import sys
import time

import cv2
import joblib
import mediapipe as mp
import numpy as np
import pandas as pd

from feature_extractor import FEATURE_COLUMNS, normalize_landmarks
from gesture_stabilizer import GestureStabilizer


AI_DIR = Path(__file__).resolve().parent
MAX_FRAME_BYTES = 16 * 1024 * 1024
MIN_CONFIDENCE = 0.60


class GesturePredictor:
    def __init__(self):
        bundle = joblib.load(AI_DIR / "models" / "gesture_classifier.joblib")
        self.model = bundle["model"]
        self.feature_order = bundle["feature_order"]
        if list(self.feature_order) != list(FEATURE_COLUMNS):
            raise ValueError("Model feature order does not match feature_extractor.py.")
        self.stabilizer = GestureStabilizer(window_size=7, min_votes=5, min_confidence=MIN_CONFIDENCE)
        self.last_recognized = None
        vision = mp.tasks.vision
        self.detector = vision.HandLandmarker.create_from_options(
            vision.HandLandmarkerOptions(
                base_options=mp.tasks.BaseOptions(
                    model_asset_path=str(AI_DIR / "models" / "hand_landmarker.task")
                ),
                running_mode=vision.RunningMode.IMAGE,
                num_hands=1,
            )
        )

    def predict(self, rgb, timestamp):
        height, width = rgb.shape[:2]
        result = self.detector.detect(mp.Image(image_format=mp.ImageFormat.SRGB, data=rgb))
        if not result.hand_landmarks or not result.handedness or not result.handedness[0]:
            return self.missing_hand(timestamp)

        points = np.array([[lm.x, lm.y, lm.z] for lm in result.hand_landmarks[0]])
        handedness = result.handedness[0][0].category_name
        try:
            normalized, _ = normalize_landmarks(points, (width, height), handedness)
        except ValueError:
            return self.missing_hand(timestamp)

        features = pd.DataFrame([normalized.ravel()], columns=self.feature_order)
        probabilities = self.model.predict_proba(features)[0]
        best = int(np.argmax(probabilities))
        raw_confidence = float(probabilities[best])
        raw_label = str(self.model.classes_[best])
        stable_label = self.stabilizer.update(raw_label, raw_confidence)
        if stable_label is None:
            self.last_recognized = None
            confidence = raw_confidence
            status = "STABILIZING" if raw_confidence >= MIN_CONFIDENCE else "LOW_CONFIDENCE"
        else:
            stable_index = list(self.model.classes_).index(stable_label)
            confidence = float(probabilities[stable_index])
            status = "RECOGNIZED" if confidence >= MIN_CONFIDENCE else "STABILIZING"
        prediction = {
            "gesture": stable_label or "",
            "confidence": confidence,
            "hand_position": np.clip(points[0, :2], 0.0, 1.0).tolist(),
            "tracking": True,
            "status": status,
            "timestamp": timestamp,
        }
        if status == "RECOGNIZED":
            self.last_recognized = prediction
        return prediction

    def missing_hand(self, timestamp):
        stable_label = self.stabilizer.update(None, 0.0)
        if self.last_recognized is not None and self.last_recognized["gesture"] == stable_label:
            return {**self.last_recognized, "status": "TRACKING_HOLD", "timestamp": timestamp}
        self.last_recognized = None
        return {
            "gesture": "", "confidence": 0.0, "hand_position": [],
            "tracking": False, "status": "NO_HAND", "timestamp": timestamp,
        }


PIPE_ADDRESS = r"\\.\pipe\SafeAR.Gesture.v1"
FRAME_HEADER = struct.Struct("<qiii")


def decode_rgb(pixels, width, height, stride):
    if width < 1 or height < 1 or stride < width * 3 or len(pixels) != height * stride:
        raise ValueError("Invalid RGB layout")
    rows = np.frombuffer(pixels, dtype=np.uint8).reshape(height, stride)
    return np.ascontiguousarray(rows[:, :width * 3].reshape(height, width, 3))


def decode_compressed(pixels):
    image = cv2.imdecode(np.frombuffer(pixels, dtype=np.uint8), cv2.IMREAD_COLOR)
    if image is None:
        raise ValueError("Could not decode image")
    return cv2.cvtColor(image, cv2.COLOR_BGR2RGB)


def serve_pipe(predictor):
    with Listener(PIPE_ADDRESS, family="AF_PIPE") as listener:
        print("SAFE-AR gesture service ready (Windows named pipe)", flush=True)
        reported_camera_frame = False
        while True:
            with listener.accept() as connection:
                try:
                    if not connection.poll(3):
                        continue
                    packet = connection.recv_bytes(MAX_FRAME_BYTES + FRAME_HEADER.size)
                    if len(packet) <= FRAME_HEADER.size:
                        raise ValueError("Incomplete frame")
                    timestamp, width, height, stride = FRAME_HEADER.unpack_from(packet)
                    pixels = memoryview(packet)[FRAME_HEADER.size:]
                    if width == height == stride == 0:
                        rgb = decode_compressed(pixels)
                    else:
                        rgb = decode_rgb(pixels, width, height, stride)
                    result = predictor.predict(rgb, timestamp)
                    body = json.dumps(result, allow_nan=False).encode("utf-8")
                    connection.send_bytes(struct.pack("<I", len(body)) + body)
                    if width > 0 and not reported_camera_frame:
                        print(f"SAFE-AR received a camera frame ({width}x{height}).", flush=True)
                        reported_camera_frame = True
                except (EOFError, OSError, ValueError, cv2.error) as error:
                    print(f"SAFE-AR frame rejected: {error}", flush=True)


class FrameHandler(BaseHTTPRequestHandler):
    def setup(self):
        self.request.settimeout(3)
        super().setup()

    def do_POST(self):
        if self.path != "/frame":
            self.send_error(404)
            return

        try:
            timestamp = int(self.headers.get("X-Frame-Timestamp", time.time_ns() // 1_000_000))
            rgb = self.read_image()
        except (ValueError, TimeoutError, cv2.error):
            self.send_error(400, "Invalid camera frame")
            return

        result = self.server.predictor.predict(rgb, timestamp)
        body = json.dumps(result, allow_nan=False).encode("utf-8")
        try:
            self.send_response(200)
            self.send_header("Content-Type", "application/json")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)
        except (BrokenPipeError, ConnectionResetError):
            pass

    def read_image(self):
        size = int(self.headers.get("Content-Length", 0))
        if not 0 < size <= MAX_FRAME_BYTES:
            raise ValueError("Invalid frame size")
        pixels = self.rfile.read(size)
        if len(pixels) != size:
            raise ValueError("Incomplete frame")

        if self.headers.get_content_type() == "application/octet-stream":
            width = int(self.headers.get("X-Frame-Width", 0))
            height = int(self.headers.get("X-Frame-Height", 0))
            stride = int(self.headers.get("X-Frame-Stride", 0))
            return decode_rgb(pixels, width, height, stride)

        if self.headers.get_content_type() not in ("image/jpeg", "image/png"):
            raise ValueError("Unsupported image format")
        return decode_compressed(pixels)

    def log_message(self, format, *args):
        # A live frame stream should not print one access log line per frame.
        pass


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--port", type=int, default=8765)
    parser.add_argument("--transport", choices=("pipe", "http"),
                        default="pipe" if sys.platform == "win32" else "http")
    args = parser.parse_args()
    if args.transport == "pipe" and sys.platform != "win32":
        parser.error("Named pipe transport requires Windows.")

    predictor = GesturePredictor()
    try:
        if args.transport == "pipe":
            serve_pipe(predictor)
        else:
            with HTTPServer(("127.0.0.1", args.port), FrameHandler) as server:
                server.predictor = predictor
                print(f"SAFE-AR gesture service listening on {server.server_address}", flush=True)
                server.serve_forever()
    except KeyboardInterrupt:
        pass
    finally:
        predictor.detector.close()


if __name__ == "__main__":
    main()
