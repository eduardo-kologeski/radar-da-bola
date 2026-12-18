"""Exercise recovery only inside the temporary project created by voice_integration.ps1."""
from pathlib import Path
from io import BytesIO
from zipfile import ZipFile
import re
import subprocess
import sys
import time
from urllib.error import URLError
from voice_integration import call


def main(project):
    if not re.fullmatch(r"radar-voice-[0-9a-f]{8}",project):
        raise ValueError("Isolated project required")
    def compose(*args):
        return subprocess.check_output(["docker","compose","-p",project,"-f","tests/voice-compose.yml",*args],
                                       text=True,timeout=100).strip()
    def voice():
        return compose("exec","-T","db","psql","-U","postgres","radar","-Atc",
                       'SELECT "VoiceId" FROM "Productions" WHERE "ArticleId"=1')
    job=call("articles/1/production",{})
    assert call("articles/1/production",{})["id"]==job["id"]
    path="productions/"+str(job["id"])
    stopped=False
    resumed=False
    restarted=False
    last=None
    for _ in range(1150):
        time.sleep(3)
        try:
            data=call(path)
        except (URLError,ConnectionError):
            continue
        phase=data["phase"]
        if last!=(phase,data["progress"],data["error"]):
            last=(phase,data["progress"],data["error"])
            print(last,flush=True)
        if phase=="Narrating" and data["progress"]==35 and not restarted:
            original=voice()
            assert len(original)==64
            original_plan=data["plan"]
            compose("restart","api")
            restarted=True
        elif phase=="Rendering" and not stopped:
            assert restarted and voice()==original
            compose("stop","worker")
            stopped=True
        elif phase=="Failed":
            assert stopped and not resumed,data["error"]
            compose("start","worker")
            time.sleep(5)
            assert call(path+"/retry",{})["phase"]=="Rendering"
            resumed=True
        elif phase=="Rejected":
            raise AssertionError(data["error"])
        elif phase=="Ready":
            assert restarted and stopped and resumed
            assert data["quality"]["approved"] and data["quality"]["score"]==100
            assert voice()==original and original_plan==data["plan"]
            assert sum(x["phase"]=="Planning" for x in data["events"])==1
            mp4=call("films/"+data["filmId"]+"/mp4",raw=True)
            assert mp4[4:8]==b"ftyp"
            for platform in ("tiktok","shorts","reels"):
                with ZipFile(BytesIO(call(path+"/export/"+platform,raw=True))) as package:
                    assert package.read("video.mp4")==mp4
                    assert len(package.read("referencias.txt").splitlines())>=3
            output=Path("storage")/("production-"+str(time.time_ns())+".mp4")
            output.write_bytes(mp4)
            print("Retomada validada", output,len(mp4))
            return
    raise TimeoutError("Produção incompleta")


if __name__=="__main__":
    main(sys.argv[1])
