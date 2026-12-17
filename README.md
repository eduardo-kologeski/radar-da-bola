# Radar da Bola

Produção local de vídeos verticais sobre futebol brasileiro. MVP em desenvolvimento na branch dev.

## Execução local

Use Docker Desktop em modo Linux com Compose v2. Na raiz, copie .env.example para .env e preencha POSTGRES_PASSWORD e ADMIN_TOKEN com valores aleatórios distintos de pelo menos 32 caracteres. Não compartilhe o arquivo. Execute `docker compose up --build -d`. Abra http://127.0.0.1:5080 e informe ADMIN_TOKEN. O painel verifica API, PostgreSQL e ferramentas do worker. Apenas a porta local 5080 é publicada. Não há acesso móvel nesta etapa.

Use `docker compose ps` e `docker compose logs --tail 50 api worker db` para diagnóstico. Verifique o Docker com `docker info`. A senha do banco é aplicada ao inicializar o volume. Parar com `docker compose down` preserva os dados.

## Validação

- SDK .NET 10 na raiz com `dotnet test tests`. A API exige Authorization Bearer também em /openapi/v1.json.
- Node 24 em frontend com `npm ci`, `npm run build` e `npm test -- --watch=false`.
- Python 3.11+ na raiz com `python -m unittest discover -s worker`. Com FFprobe no PATH, execute `python worker/media.py storage/demo.mp4` para conferir o perfil técnico. Código 1 indica divergência. A inspeção de metadados não avalia sincronismo ou qualidade editorial.

O painel ainda não produz vídeos. Nenhum modelo, GPU ou serviço pago é necessário para esta etapa. Acompanhe o [roadmap](https://github.com/eduardo-kologeski/radar-da-bola/milestone/1).

## Dependências

Consulte as condições de [Angular](https://github.com/angular/angular/blob/main/LICENSE), [Npgsql](https://www.npgsql.org/doc/licenses.html), [PostgreSQL](https://www.postgresql.org/about/licence/) e [FFmpeg](https://ffmpeg.org/legal.html). O worker chama os executáveis da distribuição Debian em subprocessos. Verificar a configuração da build e obrigações aplicáveis antes de redistribuir binários. Auditoria transitiva e direitos de mídia pendentes.

## Fontes e demonstração

Depois de verificar os serviços, cadastre no painel o nome e a URL HTTPS da fonte autorizada. Fontes novas começam inativas. A API permite listar e cadastrar em /api/v1/sources e editar por PUT em /api/v1/sources/{id}. O índice único rejeita URLs normalizadas repetidas. A migração é aplicada na inicialização da API. Ativar uma fonte ainda não inicia coleta. O teste tests/sources_integration.py grava dados e deve rodar somente na base descartável da CI.

Para gerar a retrospectiva local do Grêmio, consulte o [guia da demonstração](worker/examples/README.md).

Prévia de RSS 2.0 e Atom via POST /api/v1/sources/{id}/preview com chave administrativa. Use somente fontes autorizadas e ativas com URL pública direta HTTPS na porta 443. O cliente rejeita redirects e destinos IPv6, limita o XML a 2 MB e considera até 100 entradas do mesmo host. O retorno é transitório e ainda não alimenta um acervo.
