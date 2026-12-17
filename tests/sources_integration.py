"""Run only against a disposable Compose database."""
import json
import os
from urllib.request import Request, urlopen
from urllib.error import HTTPError


def call(method, path="", data=None, expected=200):
    request = Request("http://127.0.0.1:5080/api/v1/sources" + path,
                      method=method, headers={
                          "Authorization": "Bearer " + os.environ["ADMIN_TOKEN"],
                          "Content-Type": "application/json"},
                      data=json.dumps(data).encode() if data else None)
    try:
        with urlopen(request, timeout=10) as response:
            assert response.status == expected
            return json.load(response)
    except HTTPError as error:
        if error.code != expected:
            raise


if __name__ == "__main__":
    source = dict(name="Teste", url="https://example.org/rss", enabled=True)
    call("POST", data=dict(source, url="http://localhost"), expected=400)
    created = call("POST", data=source, expected=201)
    call("POST", data=dict(source, url="https://EXAMPLE.org:443/rss"), expected=409)
    path = "/" + str(created["id"])
    call("PUT", path, dict(source, name="Revisada", enabled=False))
    saved = next(item for item in call("GET") if item["id"] == created["id"])
    assert saved["name"] == "Revisada" and saved["enabled"] is False
    print("Cadastro, normalização, edição e desativação validados.")
    call("POST", path + "/preview", expected=400)
