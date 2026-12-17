"""Run only against a disposable Compose database."""
import json
import os
import subprocess
import time
from urllib.request import Request, urlopen
from urllib.error import HTTPError


def call(method, path="", data=None, expected=200):
    route = path if path.startswith(("/articles/", "/productions")) else "/sources" + path
    request = Request("http://127.0.0.1:5080/api/v1" + route,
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

    # The source is disabled. The queue must stop before using any external service.
    sql = """
        INSERT INTO "Articles" ("SourceId","Origin","Url","Title","Collected")
        SELECT "Id","Url",'https://example.org/rejected','Sem evidência',NOW()
        FROM "Sources" WHERE "Url"='https://example.org/rss'
        RETURNING "Id";
    """
    article = subprocess.check_output(
        ["docker","compose","exec","-T","db","psql","-U","postgres","radar",
         "-v","ON_ERROR_STOP=1","-Atq","-c",sql],text=True,timeout=20).strip()
    assert article.isdigit()
    start = f"/articles/{article}/production"
    job = call("POST", start, expected=202)
    assert call("POST", start, expected=202)["id"] == job["id"]
    for _ in range(40):
        status = call("GET", f"/productions/{job['id']}")
        if status["phase"] == "Rejected":
            break
        time.sleep(2)
    assert status["phase"] == "Rejected" and not status["filmId"], status
    assert status["quality"]["score"] == 0 and not status["quality"]["approved"]
    assert status["quality"]["reasons"]
    assert len(call("GET","/productions")) == 1
    print("Fila idempotente e rejeição de fonte inativa validadas.")
