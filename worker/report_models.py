"""Fetch the pinned public Kokoro weights for the local CPU demo."""
import hashlib
from pathlib import Path
import shutil
from urllib.request import urlopen

ROOT = "https://huggingface.co/onnx-community/Kokoro-82M-v1.0-ONNX/resolve/main/"
FILES = {
    "voice.json": ("https://huggingface.co/hexgrad/Kokoro-82M/resolve/main/config.json",
                   "5abb01e2403b072bf03d04fde160443e209d7a0dad49a423be15196b9b43c17f"),
    "pm_alex.bin": (ROOT + "voices/pm_alex.bin",
                    "0175c753f59c54e7fd5a995bedef0c5ff2fb67e0043dd3dcb2ae74ec2acbeb2a"),
    "model_quantized.onnx": (ROOT + "onnx/model_quantized.onnx",
                             "fbae9257e1e05ffc727e951ef9b9c98418e6d79f1c9b6b13bd59f5c9028a1478")
}


def verify(path: Path, digest: str) -> None:
    with path.open("rb") as source:
        if hashlib.file_digest(source, "sha256").hexdigest() != digest:
            raise ValueError(f"SHA-256 divergente em {path}")


if __name__ == "__main__":
    directory = Path("models")
    directory.mkdir(exist_ok=True)
    for name, (url, expected) in FILES.items():
        dest = directory/name
        if not dest.exists():
            temp = dest.with_suffix(".part")
            with urlopen(url, timeout=90) as remote, temp.open("wb") as output:
                shutil.copyfileobj(remote, output)
            verify(temp, expected)
            temp.rename(dest)
        verify(dest, expected)
        print(name, "OK")
