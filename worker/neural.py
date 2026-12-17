"""Local Kokoro synthesis with cumulative phoneme boundaries from ONNX."""
import ctypes as c
import json

import wave
from pathlib import Path

import espeakng_loader
import numpy as np
import onnx
import onnxruntime as ort

from timeline import timeline

OUT = Path("storage/v2")
MODELS = Path("models")
LINES = [
    "Uma arrancada e uma bola por cobertura. Foi assim que o Grêmio conquistou a América pela terceira vez.",
    "Vinte e nove de novembro de dois mil e dezessete. Na Argentina, o Grêmio enfrenta o Lanús na volta da final da Libertadores.",
    "Aos vinte e sete minutos, Fernandinho rouba a bola ainda no campo de defesa. Ele acelera, vê o goleiro sair e bate forte. Um a zero pro Grêmio!",
    "Catorze minutos depois, Jailson encontra Luan pelo meio. Olha a diferença. Luan passa por três marcadores e toca por cima do goleiro. Dois a zero!",
    "Dois gols, duas escolhas. Fernandinho usa a velocidade pra ganhar espaço. Luan espera o goleiro se adiantar e escolhe o toque por cima.",
    "No segundo tempo, aos vinte e sete minutos, José Sand desconta de pênalti. O Lanús volta a pressionar, mas o placar não muda mais.",
    "Fim de jogo. Lanús, um. Grêmio, dois. Em plena Argentina, o time de Porto Alegre levanta a taça da Libertadores pela terceira vez.",
    "E agora eu quero saber. Qual gol você veria de novo? A arrancada do Fernandinho ou a cobertura do Luan?"
]


def engine():
    model = onnx.load(MODELS / "model_quantized.onnx")
    name = "/encoder/CumSum_output_0"
    model.graph.output.append(onnx.helper.make_tensor_value_info(name, onnx.TensorProto.INT64, None))
    options = ort.SessionOptions()
    options.intra_op_num_threads = 2
    session = ort.InferenceSession(model.SerializeToString(), options, providers=["CPUExecutionProvider"])
    return session


def phonemizer():
    lib = espeakng_loader.load_library()
    lib.espeak_Initialize(2, 0, espeakng_loader.get_data_path().encode(), 0)
    if lib.espeak_SetVoiceByName(b"pt-br"):
        raise ValueError("pt-br")
    lib.espeak_TextToPhonemes.restype = c.c_char_p

    def convert(word):
        text = c.c_char_p(word.encode())
        value = lib.espeak_TextToPhonemes(c.byref(text), 1, 2).decode()
        return value.replace("tʃ","ʧ").replace("dʒ","ʤ").strip()
    return convert


def render(speed=0.92, *, scenes_input=None, output=OUT, pronunciations=None, pause_ms=200):
    if not .7 <= speed <= 1.3 or not 0 <= pause_ms <= 1500:
        raise ValueError("Velocidade ou pausa fora do intervalo")
    source = scenes_input if scenes_input is not None else [
        (str(i), str(i), line) for i, line in enumerate(LINES)]
    pronunciations = pronunciations or {}
    session = engine()
    convert = phonemizer()
    vocab = json.loads((MODELS/"voice.json").read_text(encoding="utf8"))["vocab"]
    voices = np.fromfile(MODELS/"pm_alex.bin", np.float32).reshape(-1,256)
    rate = 24000
    pcm = [np.zeros(6000)]
    script = {"version":1,"scenes":[]}
    words = []
    for index, (template, title, line) in enumerate(source):
        script["scenes"].append([template, title, line])
        text = ""
        offsets = []
        for word in line.split():
            if text:
                text += " "
            offsets.append(len(text)+1)
            raw = word.rstrip(".,?!")
            ipa = {"e":"i", "o":"ʊ", "a":"a", "os":"ʊs", "um":"ũ", "por":"poɾ",
                   "que":"ki", "de":"ʤi", "pro":"pɾʊ", "pra":"pɾa",
                   "jailson":"ʒˈaɪwsõ", "lanús":"lanˈus"}.get(raw.lower(), convert(raw.lower()))
            ipa = pronunciations.get(raw.casefold(), ipa).replace("ũ", "ũ").replace("õ", "õ")
            if not any(ch in vocab and ch != " " for ch in ipa):
                raise ValueError(f"Pronúncia inválida na cena {index+1}")
            text += "".join(ch for ch in ipa if ch in vocab) + word[len(raw):]
        if len(text) > min(510,len(voices)-1):
            raise ValueError(f"Cena {index+1} longa demais para o modelo")
        ids = [0]+[vocab[ch] for ch in text]+[0]
        audio, bounds = session.run(None, {"input_ids": np.array([ids],np.int64),
            "style": voices[len(text)].reshape(1,-1), "speed": np.array([speed],np.float32)})
        audio = audio.ravel()
        bounds = bounds.ravel()
        print(index, len(audio)/rate, flush=True)
        if not np.isfinite(audio).all() or np.max(np.abs(audio)) < 1e-6:
            raise ValueError(f"Áudio inválido na cena {index+1}")
        if len(bounds) != len(ids) or abs(len(audio)-600*bounds[-1])>600:
            raise ValueError("Durações incompatíveis")
        audio[:240] *= np.linspace(0,1,240)
        audio[-240:] *= np.linspace(1,0,240)
        base = sum(map(len,pcm))/rate
        for word, a, b in zip(line.split(),offsets,offsets[1:]+[len(ids)-1]):
            words.append(dict(text=word,start=base+float(bounds[a-1])/40,
                              end=base+float(bounds[b-1])/40))
        pcm.extend([audio,np.zeros(round(rate*pause_ms/1000))])
    pcm.append(np.zeros(14000))
    sound = np.concatenate(pcm)
    duration = len(sound)/rate
    print("seconds", duration)
    scenes = timeline(script,words,duration)
    output.mkdir(parents=True, exist_ok=True)
    (output/"scenes.json").write_text(json.dumps(scenes),encoding="utf8")
    with wave.open(str(output/"voice.wav"),"wb") as dest:
        dest.setparams((1,2,rate,0,"NONE",""))
        dest.writeframes((sound*26000/np.max(np.abs(sound))).astype("<i2").tobytes())


if __name__ == "__main__":
    render()
