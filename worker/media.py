import json
import subprocess
import sys
import shutil
import voice_jobs
import film_jobs
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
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
    def reply(self, code: int, data: dict) -> None:
        raw = json.dumps(data).encode()
        self.send_response(code)
        self.send_header("Content-Type","application/json")
        self.send_header("Content-Length",str(len(raw)))
        self.end_headers()
        self.wfile.write(raw)

    def do_POST(self) -> None:
        if self.path not in ("/v1/voice","/v1/films"):
            return self.send_error(404)
        try:
            length = int(self.headers.get("Content-Length","0"))
            if not 0 < length <= 131072:
                return self.send_error(413)
            self.connection.settimeout(15)
            jobs = film_jobs if self.path == "/v1/films" else voice_jobs
            self.reply(*jobs.start(json.loads(self.rfile.read(length))))
        except (ValueError, RecursionError):
            self.reply(400, {"state":"invalid"})

    def do_GET(self) -> None:
        film = film_jobs.ROUTE.fullmatch(self.path)
        route = film or voice_jobs.ROUTE.fullmatch(self.path)
        if route:
            job, kind = route.groups()
            if kind is None:
                return self.reply(*(film_jobs if film else voice_jobs).status(job))
            if film:
                path, mime = film_jobs.ROOT / job / "video.mp4", "video/mp4"
            else:
                name, mime = voice_jobs.FILES[kind]
                path = voice_jobs.ROOT / job / name
            if not path.is_file():
                return self.send_error(404)
            if film and not film_jobs.licensed(path.parent,job):
                return self.send_error(403)
            with path.open("rb") as src:
                self.send_response(200)
                self.send_header("Content-Type",mime)
                self.send_header("Content-Length",str(path.stat().st_size))
                self.end_headers()
                shutil.copyfileobj(src,self.wfile)
            return
        if self.path != "/v1/health":
            return self.send_error(404)
        try:
            for tool in ("ffmpeg", "ffprobe"):
                subprocess.run([tool, "-version"], check=True, timeout=7,
                               stdout=subprocess.DEVNULL)
        except (OSError, subprocess.SubprocessError):
            return self.send_error(503)
        self.send_response(200)
        self.end_headers()
        self.wfile.write(b"ok")


if __name__ == "__main__":
    if len(sys.argv) == 1:
        ThreadingHTTPServer(("0.0.0.0", 8000), Status).serve_forever()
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
