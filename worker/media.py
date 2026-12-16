import json
import subprocess
import sys
from http.server import BaseHTTPRequestHandler, HTTPServer
from pathlib import Path


def validate(probe: dict) -> list[str]:
    streams = probe.get("streams", [])
    video = next((s for s in streams if s["codec_type"] == "video"), {})
    audio = next((s for s in streams if s["codec_type"] == "audio"), {})
    info = probe.get("format", {})
    checks = {
        "MP4": "mp4" in info.get("format_name", "").split(","),
        "H.264": video.get("codec_name") == "h264",
        "AAC": audio.get("codec_name") == "aac",
        "1080x1920": (video.get("width"), video.get("height")) == (1080, 1920),
        "30 FPS": video.get("avg_frame_rate") == "30/1",
        "65–90 s": 65 <= float(info.get("duration", 0)) <= 90,
    }
    return [name for name, ok in checks.items() if not ok]


class Status(BaseHTTPRequestHandler):
    def do_GET(self) -> None:
        if self.path != "/v1/health":
            return self.send_error(404)
        try:
            for tool in ("ffmpeg", "ffprobe"):
                subprocess.run([tool, "-version"], check=True, timeout=3,
                               stdout=subprocess.DEVNULL)
        except (OSError, subprocess.SubprocessError):
            return self.send_error(503)
        self.send_response(200)
        self.end_headers()
        self.wfile.write(b"ok")


if __name__ == "__main__":
    if len(sys.argv) == 1:
        HTTPServer(("0.0.0.0", 8000), Status).serve_forever()
    else:
        path = Path(sys.argv[1]).resolve(strict=True)
        if not path.is_file() or path.suffix.lower() != ".mp4":
            sys.exit("Esperado arquivo MP4")
        raw = subprocess.check_output([
            "ffprobe", "-protocol_whitelist", "file", "-f", "mov", "-v", "error",
            "-show_format", "-show_streams", "-of", "json", str(path)
        ], timeout=20)
        errors = validate(json.loads(raw))
        print(json.dumps({"v1": {"errors": errors}}))
        sys.exit(int(bool(errors)))
