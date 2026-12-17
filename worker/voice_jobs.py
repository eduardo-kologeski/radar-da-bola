"""Private worker API. Single CPU job, atomic publication and safe retries."""
import hashlib
import json
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import threading
import wave

from narrate import parse

ROOT = Path("storage/voice")
ROUTE = re.compile(r"/v1/voice/([a-f0-9]{64})(?:/(audio|timeline))?")
FILES = {"audio": ("voice.wav", "audio/wav"), "timeline": ("scenes.json", "application/json")}
_lock = threading.Lock()
_running = None


def identify(payload: dict) -> str:
    parse(payload.get("plan"), payload.get("options"))
    raw = json.dumps(payload, sort_keys=True, allow_nan=False).encode()
    return hashlib.sha256(b"kokoro-pm_alex.v1:" + raw).hexdigest()


def validate_audio(folder: Path, plan: dict) -> None:
    with wave.open(str(folder / "voice.wav")) as f:
        if (f.getframerate(), f.getnchannels(), f.getsampwidth()) != (24000, 1, 2):
            raise ValueError("Perfil de áudio inválido")
        duration = f.getnframes() / f.getframerate()
        if not 0 < duration <= 240 or len(f.readframes(f.getnframes())) != f.getnframes()*2:
            raise ValueError("Duração ou dados inválidos")
    scenes = json.loads((folder / "scenes.json").read_text(encoding="utf8"))
    if not scenes or len(scenes) != len(plan["scenes"]):
        raise ValueError("Cenas divergentes")
    last = 0.0
    for scene, expected in zip(scenes, plan["scenes"]):
        if scene["start"] != last or scene["type"] != expected["template"]:
            raise ValueError("Cena inválida")
        if [word["text"] for word in scene["words"]] != expected["narration"].split():
            raise ValueError("Palavras divergentes")
        for word in scene["words"]:
            if not last <= word["start"] < word["end"] <= scene["end"]:
                raise ValueError("Tempo de palavra inválido")
            last = word["end"]
        last = scene["end"]
    if abs(last-duration) > .001:
        raise ValueError("Duração incompatível")


def run(job: str, payload: dict) -> None:
    global _running
    try:
        with tempfile.TemporaryDirectory(dir=ROOT, prefix=".work-") as tmp:
            out = Path(tmp) / "result"
            subprocess.run([sys.executable, str(Path(__file__).resolve()), str(out)],
                           input=json.dumps(payload).encode(), timeout=900, check=True,
                           stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
            validate_audio(out, payload["plan"])
            out.rename(ROOT / job)
    except (OSError, subprocess.SubprocessError, ValueError, KeyError, wave.Error, EOFError) as exc:
        print(f"voice {job[:8]} failed: {type(exc).__name__}", file=sys.stderr, flush=True)
        (ROOT / (job+".failed")).touch()
    finally:
        with _lock:
            _running = None


def start(payload: dict) -> tuple[int, dict]:
    global _running
    if not isinstance(payload,dict):
        raise ValueError()
    job = identify(payload)
    with _lock:
        ROOT.mkdir(parents=True, exist_ok=True)
        if (ROOT/job).is_dir():
            return 200, {"id":job, "state":"ready"}
        if _running == job:
            return 202, {"id":job, "state":"running"}
        if _running is not None:
            return 429, {"state":"busy"}
        if shutil.disk_usage(ROOT).free < 256*1024**2:
            return 507, {"state":"storage"}
        (ROOT/(job+".failed")).unlink(missing_ok=True)
        _running = job
        threading.Thread(target=run, args=(job,payload), daemon=True).start()
        return 202, {"id":job, "state":"running"}


def status(job: str) -> tuple[int, dict]:
    with _lock:
        if (ROOT/job).is_dir():
            state = "ready"
        elif _running == job:
            state = "running"
        elif (ROOT/(job+".failed")).exists():
            state = "failed"
        else:
            return 404, {"state":"missing"}
        return 200, {"id":job,"state":state}


if __name__ == "__main__":
    from neural import render
    from report_models import FILES as weights, verify
    for name, (_,digest) in weights.items():
        verify(Path("models")/name,digest)
    data = json.load(sys.stdin)
    scenes, settings = parse(data["plan"],data["options"])
    render(scenes_input=scenes, output=Path(sys.argv[1]), **settings)
