# Run from repository root after docker compose build and provisioning the local models.
$ErrorActionPreference = 'Stop'
$env:VOICE_WORKER_IMAGE = (docker image inspect radardabola-worker --format '{{.Id}}')
$env:VOICE_API_IMAGE = (docker image inspect radardabola-api --format '{{.Id}}')
if (!$env:VOICE_WORKER_IMAGE -or !$env:VOICE_API_IMAGE) { throw 'Compile as imagens antes do teste.' }
$env:POSTGRES_PASSWORD = [guid]::NewGuid().ToString()
$env:ADMIN_TOKEN = [guid]::NewGuid().ToString()
$project = 'radar-voice-' + [guid]::NewGuid().ToString('N').Substring(0,8)
$compose = @('compose','-p',$project,'-f','tests/voice-compose.yml')
try {
    docker @compose up -d --pull never
    if ($LASTEXITCODE) { throw 'Falha ao iniciar serviços de teste.' }
    $headers = @{Authorization="Bearer $env:ADMIN_TOKEN"}
    $ready = $false
    foreach ($attempt in 1..50) {
        try {
            $status = Invoke-RestMethod 'http://127.0.0.1:5081/api/v1/status' -Headers $headers -TimeoutSec 20
            if ($status.database -and $status.worker) { $ready = $true; break }
        } catch { Start-Sleep 2 }
    }
    if (!$ready) { throw 'Ambiente de teste indisponível.' }
    @"
INSERT INTO "Sources" ("Name","Url","Enabled") VALUES
('A','https://example.com/feed',TRUE),('B','https://example.org/feed',TRUE);
INSERT INTO "Articles" ("SourceId","Origin","Url","Title","Content","Published","Collected") VALUES
(1,'https://example.com/feed','https://example.com/game','Flamengo 1 x 0 Ceará','O Brasileirão chegou à penúltima rodada.','2025-12-04T10:00:00Z',NOW()),
(2,'https://example.org/feed','https://example.org/game','Flamengo venceu por 1 a 0 o Ceará','Resultado da partida no Campeonato Brasileiro.','2025-12-04T10:00:00Z',NOW());
"@ | docker @compose exec -T db psql -v ON_ERROR_STOP=1 -U postgres radar
    if ($LASTEXITCODE) { throw 'Falha ao preparar dados.' }
    if ($env:RADAR_TEST_PRODUCTION -eq "1") {
        python tests/production_integration.py $project
    } else {
        python tests/voice_integration.py
    }
    if ($LASTEXITCODE) { throw 'Integração falhou.' }
} catch {
    docker @compose logs --tail 12 api worker
    throw
} finally {
    docker @compose down
}
