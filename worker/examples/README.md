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
