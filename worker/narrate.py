"""Local storyboard-to-WAV adapter. Output files are published together."""
import argparse
import json
from pathlib import Path
import re
import tempfile
import uuid


def parse(plan: dict, options: dict) -> tuple[list, dict]:
    if not isinstance(plan, dict) or plan.get("version") != 1 or not isinstance(plan.get("review"),dict):
        raise ValueError("Contrato incompatível")
    if plan["review"].get("confirmed") is not True:
        raise ValueError("Revisão não confirmada")
    scenes = plan.get("scenes")
    if not isinstance(scenes, list) or not 1 <= len(scenes) <= 20:
        raise ValueError("Quantidade de cenas inválida")
    result = []
    for item in scenes:
        if not isinstance(item,dict):
            raise ValueError("Cena inválida")
        template, title, line = (item.get(key) for key in ("template","role","narration"))
        if not all(isinstance(x,str) and x.strip() for x in (template,title,line)):
            raise ValueError("Texto ou composição ausente")
        if len(line)>600 or len(title)>80 or not re.fullmatch("[a-z][a-z0-9_-]{0,48}",template):
            raise ValueError("Parâmetros de cena inválidos")
        result.append((template,title,line.strip()))
    if not isinstance(options,dict) or options.keys()-{"speed","pause_ms","pronunciations"}:
        raise ValueError("Configuração desconhecida")
    speed=options.get("speed",.92)
    pause=options.get("pause_ms",200)
    overrides=options.get("pronunciations",{})
    if type(speed) not in (int,float) or not .7<=speed<=1.3 or type(pause) is not int or not 0<=pause<=1500:
        raise ValueError("Velocidade ou pausa inválida")
    if not isinstance(overrides,dict) or len(overrides)>300 or any(
        not isinstance(v,str) or not 0<len(v.strip())<=100 for v in overrides.values()):
        raise ValueError("Pronúncias inválidas")
    return result,dict(speed=speed,pause_ms=pause,pronunciations={k.casefold():v for k,v in overrides.items()})


def produce(plan: dict, options: dict, synth, root: Path) -> Path:
    scenes,settings=parse(plan,options)
    root.mkdir(parents=True,exist_ok=True)
    destination=root/uuid.uuid4().hex
    with tempfile.TemporaryDirectory(dir=root) as temp:
        work=Path(temp)/"audio"
        synth(scenes_input=scenes,output=work,**settings)
        for name in ("voice.wav","scenes.json"):
            if not (work/name).is_file() or (work/name).stat().st_size==0:
                raise ValueError("Saída incompleta")
        work.rename(destination)
    return destination


def read(path: Path) -> dict:
    if not path.is_file() or path.stat().st_size>1_000_000:
        raise ValueError("Arquivo inválido")
    return json.loads(path.read_text(encoding="utf-8-sig"))


if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("plan",type=Path)
    parser.add_argument("--options",type=Path)
    args=parser.parse_args()
    try:
        from neural import render
        print(produce(read(args.plan),read(args.options) if args.options else {},render,Path("storage/narrations")))
    except (ImportError,OSError,ValueError,RuntimeError,KeyError) as exc:
        parser.exit(1,f"Narração interrompida. Verifique o plano e os modelos e tente novamente. {exc}\n")
