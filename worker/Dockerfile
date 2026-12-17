FROM python:3.12-slim-bookworm
RUN apt-get update && apt-get install -y --no-install-recommends ffmpeg && rm -rf /var/lib/apt/lists/*
COPY requirements-voice.txt /
RUN pip install --no-cache-dir -r /requirements-voice.txt && mkdir /storage && chown 10001 /storage
RUN pip install --no-cache-dir pillow==13.0.0 font-roboto==0.0.1
COPY *.py /
USER 10001
ENTRYPOINT ["python","/media.py"]
