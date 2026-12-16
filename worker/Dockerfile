FROM python:3.12-slim-bookworm
RUN apt-get update && apt-get install -y --no-install-recommends ffmpeg && rm -rf /var/lib/apt/lists/*
COPY media.py /media.py
USER 10001
ENTRYPOINT ["python","/media.py"]
