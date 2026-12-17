"""Only for tests/voice-compose.yml, with local weights and Ollama available."""
import io
import json
import os
from pathlib import Path
import time
import wave
from urllib.error import HTTPError
from urllib.request import Request, urlopen


def call(path, data=None, *, raw=False):
    req = Request("http://127.0.0.1:5081/api/v1/"+path,
                  data=None if data is None else json.dumps(data).encode(),
                  headers={"Authorization":"Bearer "+os.environ["ADMIN_TOKEN"],
                           "Content-Type":"application/json"})
    with urlopen(req, timeout=240) as response:
        return response.read() if raw else json.load(response)


def run():
    for attempt in range(40):
        try:
            if call("status")["worker"]:
                break
        except OSError:
            pass
        time.sleep(3)
    else:
        raise RuntimeError("API ou worker indisponível")
    plan = call("articles/1/storyboard", {})
    print("Cenas",len(plan["scenes"]),flush=True)
    params = {"scenes":plan["scenes"], "speed":.85, "pauseMs":240,
              "pronunciations":{"Flamengo":"flamˈẽɡʊ"}}
    line = params["scenes"][0]["narration"]
    params["scenes"][0]["narration"] = "Conteúdo trocado"
    try:
        call("articles/1/voice",params)
        raise AssertionError("Texto adulterado aceito")
    except HTTPError as error:
        assert error.code == 400
    params["scenes"][0]["narration"] = line
    job = call("articles/1/voice",params)
    assert call("articles/1/voice",params)["id"] == job["id"]
    path = "voice/"+job["id"]
    print("Síntese",job["state"],flush=True)
    for index in range(310):
        state = call(path)["state"]
        if state != "running":
            break
        time.sleep(3)
    assert state == "ready",state
    scenes = call(path+"/timeline")
    assert len(scenes) == len(plan["scenes"]) == 6
    for scene, planned in zip(scenes,plan["scenes"]):
        assert [w["text"] for w in scene["words"]] == planned["narration"].split()
    with wave.open(io.BytesIO(call(path+"/audio",raw=True))) as audio:
        seconds = audio.getnframes()/audio.getframerate()
        assert audio.getframerate()==24000 and abs(seconds-scenes[-1]["end"])<.001
    print("WAV",seconds,"s",sum(len(s["words"]) for s in scenes),"palavras",flush=True)
    if os.environ.get("RADAR_TEST_FILM")=="1":
        folder=Path("storage")/("film-test-"+str(time.time_ns()))
        folder.mkdir(parents=True)
        print("Destino",folder,flush=True)
        (folder/"timeline.json").write_text(json.dumps(scenes))
        (folder/"plan.json").write_text(json.dumps(plan))
        (folder/"voice.wav").write_bytes(call(path+"/audio",raw=True))
        request={"voice":params,"voiceId":job["id"],"track":"beethoven-9","effects":True}
        try:
            call("articles/1/films",dict(request,track="custom"))
            raise AssertionError("Trilha desconhecida aceita")
        except HTTPError as error:
            assert error.code==400
        film=call("articles/1/films",request)
        assert call("articles/1/films",request)["id"]==film["id"]
        route="films/"+film["id"]
        for attempt in range(620):
            status=call(route)
            if status["state"]!="running":
                break
            if attempt%10==0:
                print("MP4",status["progress"],flush=True)
            time.sleep(3)
        assert status["state"]=="ready" and status["narrated"],status
        assert abs(status["seconds"]-seconds)<.04
        data=call(route+"/mp4",raw=True)
        assert data[4:8]==b"ftyp"
        (folder/"report.mp4").write_bytes(data)
        print("MP4",status,flush=True)


if __name__ == "__main__":
    run()
