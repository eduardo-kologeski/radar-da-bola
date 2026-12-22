"""Versioned local MP4 export, with a single render slot and atomic output."""
import hashlib
import json
import math
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import threading
import voice_jobs
from sound import credits
from urllib.parse import urlsplit

ROOT = Path("storage/films")
ROUTE = re.compile(r"/v1/films/([a-f0-9]{64})(/mp4)?")
_lock = threading.Lock()
_running = None


def validate(payload: dict) -> None:
    if not isinstance(payload,dict) or payload.get("version") != 1:
        raise ValueError("Contrato inválido")
    game = payload.get("game")
    news=payload.get("appointment")
    if news is not None:
        if game is not None or "voice" not in payload or not isinstance(news,dict) or any(
                not isinstance(news.get(k),str) or not 1<=len(news[k])<=100 for k in ("coach","team","date")):
            raise ValueError("Anúncio inválido")
        if payload.get("source") not in payload.get("references",[]):
            raise ValueError("Referência ausente")
    elif not isinstance(game,dict) or any(not isinstance(game.get(key),str) or
            not 1<=len(game[key])<=100 for key in ("home","away","date")):
        raise ValueError("Partida inválida")
    for key in (() if news else ("round","homeGoals","awayGoals")):
        if type(game.get(key)) is not int or not 0<=game[key]<=38:
            raise ValueError("Dados esportivos inválidos")
    templates = payload.get("templates")
    narrated="voice" in payload
    if not isinstance(templates,list) or len(templates)!=(6 if narrated else 1):
        raise ValueError("Composição ausente")
    for item in templates:
        if not isinstance(item,dict) or item.get("role") not in (
                "abertura","placar","retrospecto","análise","encerramento","classificação") or \
                item.get("animation") not in ("slide","fade","zoom") or \
                not re.fullmatch(r"#[0-9a-fA-F]{6}",str(item.get("accent",""))) or \
                not re.fullmatch(r"[a-z][a-z0-9_-]{0,48}",str(item.get("id",""))) or \
                any(type(item.get(k)) is not int for k in ("version","minSeconds","maxSeconds")) or \
                not 1<=item["minSeconds"]<=item["maxSeconds"]<=90:
            raise ValueError("Parâmetros de composição inválidos")
        if item["role"]=="classificação":
            rows=payload.get("standings")
            if not isinstance(rows,list) or not 1<=len(rows)<=5 or any(
                    not isinstance(row,dict) or not isinstance(row.get("team"),str) or
                    any(type(row.get(k)) is not int for k in ("games","points","difference")) for row in rows):
                raise ValueError("Classificação ausente")
    if narrated:
        credits(payload.get("track"),payload.get("effects"))
        voice=payload["voice"]
        if not isinstance(voice,dict) or voice_jobs.identify(voice)!=payload.get("voiceId"):
            raise ValueError("Narração divergente")
        plan=voice["plan"]
        if len(plan["scenes"])!=6 or len(payload.get("previous",[]))!=(0 if news else 2):
            raise ValueError("Plano incompleto")
        for scene,template in zip(plan["scenes"],templates):
            if (scene["template"],scene["role"],scene["version"])!=(
                    template["id"],template["role"],template["version"]):
                raise ValueError("Versão incompatível")


def inspect(path: Path, duration: float, narrated: bool) -> dict:
    probe=json.loads(subprocess.check_output(["ffprobe","-v","error","-show_format","-show_streams",
        "-of","json",str(path)],timeout=25))
    video=next(s for s in probe["streams"] if s["codec_type"]=="video")
    audio=next((s for s in probe["streams"] if s["codec_type"]=="audio"),None)
    if "mp4" not in probe["format"]["format_name"].split(",") or \
            (video["codec_name"],video["width"],video["height"],video["avg_frame_rate"]) != \
            ("h264",1080,1920,"30/1") or abs(float(video["duration"])-duration)>.04:
        raise ValueError("Perfil de vídeo inválido")
    if narrated and (not audio or audio["codec_name"]!="aac" or abs(float(audio["duration"])-duration)>.05):
        raise ValueError("Áudio fora de sincronia")
    return {"seconds":float(video["duration"]),"frames":int(video["nb_frames"]),"narrated":narrated}


def encode(folder: Path, duration: float, draw, audio=None) -> None:
    path=folder/"video.mp4"
    cmd=["ffmpeg","-nostdin","-v","error","-f","rawvideo","-pix_fmt","rgb24","-s","1080x1920",
         "-r","30","-i","pipe:0"]
    if audio:
        cmd += ["-i",str(audio),"-af","loudnorm=I=-16:TP=-1.5:LRA=9",
                "-c:a","aac","-b:a","160k","-ar","48000"]
    cmd += ["-filter_threads","1","-c:v","libx264","-threads","2","-preset","ultrafast",
            "-crf","19","-pix_fmt","yuv420p","-movflags","+faststart",str(path)]
    frames=math.ceil(30*duration)
    with subprocess.Popen(cmd,stdin=subprocess.PIPE) as proc:
        try:
            for n in range(frames):
                proc.stdin.write(draw(n/30).tobytes())
                if n%30==0:
                    (folder/"progress").write_text(str(int(n*100/frames)))
            proc.stdin.close()
            if proc.wait(timeout=60):
                raise RuntimeError("Falha na codificação")
        finally:
            if proc.poll() is None:
                proc.kill()
    info=inspect(path,duration,audio is not None)
    (folder/"profile.json").write_text(json.dumps(info))


def render(folder: Path, payload: dict) -> None:
    from composition import frame
    validate(payload)
    if "voice" in payload:
        from sound import mix_voice
        source=voice_jobs.ROOT/payload["voiceId"]
        voice_jobs.validate_audio(source,payload["voice"]["plan"])
        scenes=json.loads((source/"scenes.json").read_text(encoding="utf8"))
        audio=folder/"mix.wav"
        rights=mix_voice(source/"voice.wav",scenes,audio,payload["track"],payload["effects"])
        (folder/"credits.json").write_text(json.dumps(rights))

        def draw(t):
            i=max(index for index,scene in enumerate(scenes) if scene["start"]<=t)
            scene=scenes[i]
            previous=payload["previous"][i-2] if payload["previous"] and i in (2,3) else None
            return frame(payload["game"],payload["templates"][i],t-scene["start"],
                         scene["end"]-scene["start"],previous=previous,news=payload.get("appointment"),index=i,
                         start=scene["start"],words=scene["words"],preview=False)
        encode(folder,scenes[-1]["end"],draw,audio)
        audio.unlink()
        return
    item=payload["templates"][0]
    seconds=min(item["maxSeconds"],max(4,item["minSeconds"]))
    encode(folder,seconds,lambda t:frame(payload["game"],item,t,seconds,
        standings=payload.get("standings"),partial=payload.get("partial")))


def run(job: str,payload: dict) -> None:
    global _running
    try:
        with tempfile.TemporaryDirectory(dir=ROOT) as tmp:
            folder=Path(tmp)/"export"
            folder.mkdir()
            with _lock:
                _running=(job,folder)
            subprocess.run([sys.executable,str(Path(__file__).resolve()),str(folder)],
                           input=json.dumps(payload).encode(),timeout=1800,check=True)
            (folder/"manifest.json").write_text(json.dumps(payload))
            folder.rename(ROOT/job)
    except (OSError,subprocess.SubprocessError) as exc:
        print(f"film {job[:8]} failed: {type(exc).__name__}",file=sys.stderr,flush=True)
        (ROOT/(job+".failed")).touch()
    finally:
        with _lock:
            _running=None


def identifier(payload: dict) -> str:
    return hashlib.sha256(b"film.v1:"+json.dumps(payload,sort_keys=True,allow_nan=False).encode()).hexdigest()


def licensed(folder: Path, job: str) -> bool:
    try:
        data=json.loads((folder/"manifest.json").read_text())
        validate(data)
        if identifier(data)!=job:
            return False
        if not data.get("appointment") and not re.fullmatch(
                r"https://raw\.githubusercontent\.com/openfootball/football\.json/master/20\d\d/br\.1\.json",
                data["source"]):
            return False
        if "voice" not in data:
            return True
        urls=[urlsplit(url) for url in data["references"]]
        if len({u.hostname for u in urls if u.scheme=="https" and u.hostname})<2:
            return False
        return json.loads((folder/"credits.json").read_text())==credits(data["track"],data["effects"])
    except (OSError,ValueError,TypeError,KeyError,AttributeError,IndexError):
        return False


def start(payload: dict) -> tuple[int,dict]:
    global _running
    validate(payload)
    if "voice" in payload:
        source=voice_jobs.ROOT/payload["voiceId"]
        if not (source/"voice.wav").is_file():
            return 409,{"state":"missing_voice"}
        scenes=json.loads((source/"scenes.json").read_text(encoding="utf8"))
        if any(not style["minSeconds"]<=scene["end"]-scene["start"]<=style["maxSeconds"]
               for scene,style in zip(scenes,payload["templates"])):
            return 422,{"state":"duration"}
    job=identifier(payload)
    with _lock:
        ROOT.mkdir(parents=True,exist_ok=True)
        if (ROOT/job/"video.mp4").is_file():
            if not licensed(ROOT/job,job):
                return 422,{"id":job,"state":"rejected"}
            return 200,{"id":job,"state":"ready"}
        if _running and _running[0]!=job:
            return 429,{"state":"busy"}
        if not _running:
            if shutil.disk_usage(ROOT).free<512*1024**2:
                return 507,{"state":"storage"}
            (ROOT/(job+".failed")).unlink(missing_ok=True)
            _running=(job,None)
            threading.Thread(target=run,args=(job,payload),daemon=True).start()
        return 202,{"id":job,"state":"running"}


def status(job: str) -> tuple[int,dict]:
    with _lock:
        if (ROOT/job/"video.mp4").is_file():
            if not licensed(ROOT/job,job):
                return 200,{"id":job,"state":"rejected","licensed":False}
            profile=json.loads((ROOT/job/"profile.json").read_text())
            return 200,{**profile,"id":job,"state":"ready","progress":100,"licensed":True}
        if _running and _running[0]==job:
            progress=0
            if _running[1]:
                try:
                    progress=int((_running[1]/"progress").read_text())
                except (OSError,ValueError):
                    pass
            return 200,{"id":job,"state":"running","progress":progress}
        if (ROOT/(job+".failed")).exists():
            return 200,{"id":job,"state":"failed"}
        return 404,{"state":"missing"}


if __name__=="__main__":
    render(Path(sys.argv[1]),json.load(sys.stdin))
