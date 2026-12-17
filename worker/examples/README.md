# Retrospectiva da Libertadores

Na raiz, com Python 3.11 em Windows x64 e Docker Compose ativo, execute em PowerShell

```powershell
python -m venv .venv
.venv/Scripts/python -m pip install -r worker/requirements-demo.txt
.venv/Scripts/python worker/demo_voice.py
.venv/Scripts/python worker/demo.py
docker compose cp storage/gremio.mp4 worker:/tmp/gremio.mp4
docker compose exec -T worker python /media.py /tmp/gremio.mp4
```

A execução substitui os artefatos de demonstração em storage. Confira a voz, a cadência e os destaques no celular. Este protótipo tem oito cenas específicas para lanus.json e não aceita roteiros arbitrários. As referências são duas publicações do mesmo clube. O diagrama é uma hipótese editorial.

- Voz sintética pt-br e eventos de palavras do [eSpeak NG](https://github.com/espeak-ng/espeak-ng) (GPLv3+, via espeakng-loader). O fim do destaque usa o próximo início ou o fim do áudio da cena.
- Tema do quarto movimento da Sinfonia nº 9 de Beethoven (Schott, 1826), duas frases transpostas e repetidas, sintetizadas localmente. Sem fonograma de terceiros. Efeitos de transição de ruído gerados em NumPy.
- Ilustrações geométricas desenhadas em Pillow. Roboto Bold do pacote font-roboto (Apache 2.0). FFmpeg via imageio-ffmpeg. Não redistribuir o ambiente ou os binários sem revisar as obrigações da build.
- Uso local para avaliação. A aprovação editorial e a revisão de direitos para publicação comercial permanecem separadas.

## Segundo corte com Kokoro

Use o mesmo ambiente Windows x64 com Python 3.11. Este corte precisa da folha de ilustrações gerada para o projeto e mantida localmente em storage/v2/art.png. São quatro quadros em uma grade 2 × 2 de 1024 × 1536 pixels, na ordem estádio, torcida, chute e taça. SHA-256 da folha usada na prévia E42E5179B46AE81410FBE5A29337A9290A7AC2E2BB38F6E60497203A5A2FA6DA. A cópia pública do código não contém a folha, o MP4 nem os pesos.

```powershell
.venv/Scripts/python -m pip install -r worker/requirements-report.txt
.venv/Scripts/python worker/report_models.py
.venv/Scripts/python -X utf8 worker/neural.py
.venv/Scripts/python worker/report_tests.py
.venv/Scripts/python worker/report.py
.venv/Scripts/python worker/check_report.py
docker compose cp storage/v2/gremio-v2.mp4 worker:/tmp/gremio-v2.mp4
docker compose exec -T worker python /media.py /tmp/gremio-v2.mp4
```

O download confere os hashes de [Kokoro](https://huggingface.co/hexgrad/Kokoro-82M) e da [conversão ONNX com a voz pm_alex](https://huggingface.co/onnx-community/Kokoro-82M-v1.0-ONNX), Apache 2.0. O eSpeak NG realiza a conversão fonética e o Kokoro sintetiza a voz. A saída intermediária CumSum do modelo quantizado fornece a duração por fonema em unidades de 25 ms. A versão do grafo é relevante. Os dois pacotes ONNX são usados sob [Apache 2.0](https://github.com/onnx/onnx/blob/main/LICENSE) e [MIT](https://github.com/microsoft/onnxruntime/blob/main/LICENSE).

A recriação usa o [relato do clube](https://gremio.net/noticias/detalhes/21017/). Trajetórias, posição dos jogadores e ângulos são esquemáticos. A torcida é uma ilustração de IA com composição animada. O som ambiente é ruído filtrado e efeitos sintéticos. A trilha repete a adaptação de Beethoven da primeira prévia. Nenhum registro de transmissão foi incluído.

O teste de áudio compara blocos de 250 ms da mixagem com o AAC decodificado. Ignora blocos de energia muito baixa e sinaliza correlação inferior a 0,85. Detecta perdas na exportação, sem avaliar pronúncia ou substituir a escuta humana. Confira o arquivo completo antes de publicar.
