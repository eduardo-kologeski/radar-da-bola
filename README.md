# Radar da Bola

Produção local de vídeos verticais sobre futebol brasileiro. MVP em desenvolvimento na branch dev.

## Execução local

Use Docker Desktop em modo Linux com Compose v2. Na raiz, copie .env.example para .env e preencha POSTGRES_PASSWORD e ADMIN_TOKEN com valores aleatórios distintos de pelo menos 32 caracteres. Não compartilhe o arquivo. Execute `docker compose up --build -d`. Abra http://127.0.0.1:5080 e informe ADMIN_TOKEN. O painel verifica API, PostgreSQL e ferramentas do worker. Por padrão, só a porta 5080 no próprio computador é publicada. O perfil móvel é opcional.

Use `docker compose ps` e `docker compose logs --tail 50 api worker db` para diagnóstico. Verifique o Docker com `docker info`. A senha do banco é aplicada ao inicializar o volume. Parar com `docker compose down` preserva os dados.

## Validação

- SDK .NET 10 na raiz com `dotnet test tests`. A API exige Authorization Bearer também em /openapi/v1.json.
- Node 24 em frontend com `npm ci`, `npm run build` e `npm test -- --watch=false`.
- Python 3.11+ na raiz com `python -m unittest discover -s worker`. Com FFprobe no PATH, execute `python worker/media.py storage/demo.mp4` para conferir o perfil técnico. Código 1 indica divergência. A inspeção de metadados não avalia sincronismo ou qualidade editorial.

O painel permite acompanhar a fila e produzir vídeos após configurar os modelos locais. Os testes básicos não exigem esses modelos. Acompanhe o [roadmap](https://github.com/eduardo-kologeski/radar-da-bola/milestone/1).

## Dependências

Consulte as condições de [Angular](https://github.com/angular/angular/blob/main/LICENSE), [Npgsql](https://www.npgsql.org/doc/licenses.html), [PostgreSQL](https://www.postgresql.org/about/licence/) e [FFmpeg](https://ffmpeg.org/legal.html). O worker chama os executáveis da distribuição Debian em subprocessos. Verificar a configuração da build e obrigações aplicáveis antes de redistribuir binários. Auditoria transitiva e direitos de mídia pendentes.

## Fontes e demonstração

Depois de verificar os serviços, cadastre no painel o nome e a URL HTTPS da fonte autorizada. Fontes novas começam inativas. A API permite listar e cadastrar em /api/v1/sources e editar por PUT em /api/v1/sources/{id}. O índice único rejeita URLs normalizadas repetidas. A migração é aplicada na inicialização da API. A coleta periódica depende do modo automático. O teste tests/sources_integration.py grava dados e deve rodar somente na base descartável da CI.

Para gerar a retrospectiva local do Grêmio, consulte o [guia da demonstração](worker/examples/README.md).

Prévia de RSS 2.0 e Atom via POST /api/v1/sources/{id}/preview com chave administrativa. Use somente fontes autorizadas e ativas com URL pública direta HTTPS na porta 443. O cliente rejeita redirects e destinos IPv6, limita o XML a 2 MB e considera até 100 entradas do mesmo host. O retorno é transitório e ainda não alimenta um acervo.

## Importação de notícias

No painel, cadastre uma fonte autorizada e ative-a. Selecione-a na área Notícias. Use Importar feed para RSS 2.0 ou Atom, ou cole a URL HTTPS de uma matéria do mesmo host e clique em Importar URL. O painel exibe os 100 registros mais recentes e mantém o link de referência. Os dados importados ainda não foram verificados editorialmente.

A API recebe POST /api/v1/sources/{id}/import com {"url":null} para feed ou {"url":"https://example.org/artigo"} para HTML. GET /api/v1/articles lista os resultados. O feed importa metadados. A URL complementa o registro com até 16 mil caracteres extraídos por [Html Agility Pack](https://github.com/zzzprojects/html-agility-pack/blob/master/LICENSE) (MIT). Páginas que exigem JavaScript podem não trazer texto. A chave de deduplicação é a URL sem fragmento e parâmetros utm_*, gclid e fbclid. URLs diferentes com a mesma pauta podem produzir registros distintos. Use links diretos. Redirecionamentos não são seguidos.

Para exercitar a persistência com dotnet test tests, configure RADAR_TEST_DATABASE com a conexão para um PostgreSQL descartável de nome radar_tests. Opcionalmente defina RADAR_LIVE_RSS para o endereço autorizado de um feed estável com matérias HTML no mesmo host, usando uma base vazia. A CI usa respostas controladas e PostgreSQL real.

## IA local

No Windows com Docker Desktop, inicie o Ollama no host em 127.0.0.1:11434 com OLLAMA_NO_CLOUD=1. Confira ollama list. Para obter o modelo padrão, revise os [termos do Gemma](https://gemma.ai/resources/terms) e execute ollama pull gemma3:1b. Selecione outro modelo local compatível com JSON Schema usando OLLAMA_MODEL no .env e recrie a API. Não publique a porta do Ollama. No Docker Desktop a API usa host.docker.internal. Sem contêiner usa loopback.

Expanda uma notícia e clique em Classificar com IA local. POST /api/v1/articles/{id}/classify envia o título e até 2200 caracteres ao Ollama. A categoria é uma sugestão transitória. O modelo não recebe ferramentas. O contrato permite cinco categorias e rejeita campos extras, saídas truncadas e valores fora da lista. Uma inferência por vez com limite de 90 segundos. Os códigos 429, 502, 503 e 504 indicam ocupação, saída inválida, indisponibilidade e tempo excedido. Para o teste local, defina RADAR_TEST_OLLAMA=1 antes de dotnet test tests.

## Resultados históricos

A seção Brasileirão consulta GET /api/v1/football/serie-a/2025?round=38&through=2025-12-31. As temporadas disponíveis nesta integração são 2025 e 2026. Dados [OpenFootball](https://github.com/openfootball/football.json) sob CC0. Consulte a URL de origem e a hora da consulta em cada resposta. O cache em memória vale 30 minutos por temporada e a espera após falha é 30 segundos.

A tabela inclui apenas partidas com placar final, data até o fim do dia selecionado e rodada até o limite informado. Inclui pontos, jogos, vitórias, empates, derrotas, gols pró, gols contra e saldo. A ordenação usa pontos, vitórias, saldo, gols marcados e nome. Não contempla punições, confronto direto ou critérios disciplinares. É uma reconstrução baseada nos dados disponíveis no momento da consulta, sujeita a correções posteriores. Consulte o indicador partial e não use um recorte de fim de dia para inferir a posição exata na hora da notícia. Para testar os dois anos com o serviço real defina RADAR_TEST_FOOTBALL=1 antes de dotnet test tests.

## Verificação de resultados da Série A

Importe por URL as matérias de ao menos dois veículos ativos. O feed por si só não oferece texto suficiente. Em Notícias, abra uma matéria e use Verificar resultado. POST /api/v1/articles/{id}/reviews consulta as notícias já importadas e o OpenFootball, registra o parecer no PostgreSQL e devolve referências, motivo, fato, retrospecto e opinião. GET na mesma rota mostra os dez pareceres mais recentes. GET /api/v1/articles/{id}/score-review recalcula sem gravar.

A versão br-score.v2 cobre placares explícitos e frases como “Grêmio venceu o Flamengo por 2 a 1” com identificação do Brasileirão no título ou corpo. Verifica jogos no dia da publicação ou na véspera, pelo horário de Brasília. Os dados são históricos, inclusive para as retrospectivas de 2025. A análise compara os pontos do jogo com até cinco partidas anteriores, com datas e rodadas menores.

A confirmação exige duas origens e concordância com o resultado esportivo. Subdomínios e textos com sobreposição elevada de sequências de quatro palavras não contam como confirmações extras. Essa heurística não garante independência societária ou editorial. Uma divergência identificada bloqueia mesmo com maioria favorável. Formatos que o extrator não reconhece não contam como evidência. Não há aprovação automática de transferências, declarações, notícias inteiras ou direitos de mídia. Revise as referências antes da publicação.

## Roteiro e planejamento

Após uma nova verificação positiva, escolha Planejar vídeo. POST /api/v1/articles/{id}/storyboard refaz a apuração e devolve 409 com as evidências se uma fonte for desativada ou se surgir divergência. Histórico antigo não libera um vídeo.

O contrato v1 usa duas chamadas ao Ollama. O roteirista escolhe o enfoque. O backend compõe a narração em português com os números validados e frases controladas. O diretor escolhe identificadores de backend/catalog.json conforme o papel de cada cena. O backend rejeita campos inesperados, opções fora do catálogo e duração incompatível. A resposta traz seis cenas, versão, texto, destaque e duração estimada a 2,2 palavras por segundo. Ainda não gera o MP4 nem substitui a medição da voz. Os planos são transitórios.

Para a integração local defina RADAR_TEST_DATABASE apontando para uma base PostgreSQL descartável radar_tests, RADAR_TEST_STORY=1 e execute dotnet test tests com Ollama local e gemma3:1b. O cenário insere duas notícias de teste em uma transação revertida, consulta o OpenFootball, gera o plano no modelo real e injeta uma terceira notícia contraditória para verificar o bloqueio. O modelo e a consulta externa não são requisitos da CI normal.

## Narração local de um plano

Etapa experimental da issue #9. Use o ambiente e os modelos descritos no [guia do segundo corte](worker/examples/README.md). Salve a resposta atual de POST /api/v1/articles/{id}/storyboard em storage/plano.json. Trabalhe apenas com planos locais de confiança. O comando não autentica arquivos nem refaz a apuração.

```powershell
.venv/Scripts/python worker/narrate.py storage/plano.json --options storage/voz.json
```

O arquivo opcional storage/voz.json aceita, por exemplo, {"speed":0.95,"pause_ms":260,"pronunciations":{"Grêmio":"ɡrˈemjʊ"}}. Use velocidade de 0,7 a 1,3 e pausas de 0 a 1500 ms. O mapa contém pronúncias por palavra em IPA. A voz é pm_alex. Cada execução bem-sucedida grava voice.wav e scenes.json em um novo diretório de storage/narrations. Corrija falhas e repita o comando sem substituir resultados anteriores. Para acionar pelo painel, siga as instruções abaixo.

## Voz pelo painel

Use os pesos locais descritos no guia do segundo corte. Com Python 3.11 na raiz, execute python worker/report_models.py para baixar ou verificar os pesos. A pasta models é montada somente para leitura no worker. Execute docker compose up -d --build e abra o painel em http://127.0.0.1:5080. O modelo local do Ollama precisa estar disponível para o planejamento.

Em Notícias, verifique o resultado e escolha Planejar vídeo. Após a geração, ajuste velocidade, pausas e substituições fonéticas. Clique em Gerar narração. A API reavalia as fontes e compara o roteiro com as versões permitidas, sem confiar em um sinal de aprovação do navegador. O worker usa CPU e a voz pm_alex. Não é necessário manter a conexão HTTP aberta durante a síntese. O painel consulta o estado a cada três segundos e disponibiliza o WAV quando validado.

POST /api/v1/articles/{id}/voice recebe scenes, speed, pauseMs e pronunciations. GET /api/v1/voice/{job} consulta o estado. Os sufixos /audio e /timeline dão acesso autenticado ao WAV e aos tempos. Cada combinação de roteiro e parâmetros tem um identificador. Repetir o pedido reutiliza a saída ou reinicia uma falha. Há um trabalho por vez, timeout de 15 minutos e reserva mínima de 256 MiB antes da execução. As saídas ficam no volume Docker voice. Não há limpeza automática ou retomada no meio de uma cena. O worker é interno e não deve ser publicado.

Para verificar a integração local com os modelos reais, execute pwsh -File tests/voice_integration.ps1 após compilar as imagens padrão com docker compose build. O teste usa a porta local 5081, uma base em memória, duas matérias controladas e consulta o OpenFootball. As imagens já precisam existir. O projeto de teste é removido ao final. A CI convencional usa testes sem inferência pesada.

## Legendas sincronizadas

O player de voz destaca a palavra ativa pelo relógio real do áudio, inclusive ao avançar ou voltar. A prévia agrupa até três palavras por cena e respeita as lacunas dos timestamps de síntese. O botão Baixar legendas exporta WebVTT com destaque em negrito. A aparência do destaque depende do player que abrir o VTT. O arquivo acompanha o WAV e não contém imagens. A validação dos tempos verifica a ordem das palavras e sua correspondência com o texto. Ela não mede a qualidade da pronúncia.

## Composições no painel

Em Brasileirão, consulte uma data com jogos, abra Prévia dos templates e escolha uma partida. A visualização 9:16 do navegador usa apenas resultados reais do recorte. Para comparar gols, escolha uma composição de retrospecto. A prévia usa dados da partida selecionada e não substitui a renderização final de uma cena.

O Compose monta backend/catalog.json em modo de leitura. GET /api/v1/templates, o planejamento e a validação do roteiro leem o arquivo atualizado a cada consulta. Acrescente uma variante ao array e clique em Atualizar catálogo. Use, por exemplo, {"id":"placar-ouro","name":"Placar ouro","role":"placar","version":1,"minSeconds":2,"maxSeconds":35,"animation":"zoom","accent":"#ffda49"}. O id precisa ser único. As animações permitidas são slide, zoom e fade. O campo accent aceita seis dígitos hexadecimais com #. O sistema suporta novas variantes dos papéis existentes. Desenhos inteiramente novos exigem implementação do respectivo renderizador. O catálogo não executa código nem permite URLs de recursos.

### Exportação isolada

Na prévia da Série A, Gerar prévia MP4 solicita uma composição silenciosa em 1080 × 1920 a 30 fps. O servidor exige correspondência exata entre a partida enviada e a base consultada. A variante top-five calcula a tabela até a rodada e a data da partida e mostra os cinco primeiros com jogos, saldo e pontos. Dados parciais são identificados na imagem. A prévia rápida da tabela no navegador é descritiva. Consulte o MP4 para ver os números animados.

POST /api/v1/templates/preview recebe templateId, version e game. Consulte GET /api/v1/films/{job} para ver progresso e acrescente /mp4 para baixar o resultado autenticado. O worker confere o arquivo com FFprobe antes de liberá-lo e armazena o MP4 e o manifesto no volume local. O perfil de prévia não exige áudio nem a duração de um vídeo completo.

### Áudio de reportagem

O mixer do worker permite apenas off ou beethoven-9 (tema do quarto movimento da Nona Sinfonia de Beethoven, edição Schott de 1826 em domínio público, adaptação sintetizada localmente). Não usa gravações externas. Os efeitos opcionais usam ruído filtrado. O sinal da voz controla a redução de trilha, com ganho de 0,24 durante a fala e recuperação gradual. Teste com .venv/Scripts/python worker/sound_check.py.

### Vídeo completo a partir da voz

Em Notícias, verifique a matéria, planeje o vídeo e gere a voz. Confira o tempo apresentado. Escolha a trilha (Beethoven ou sem música) e os efeitos, depois use Renderizar vídeo completo. O painel exibe o progresso, toca o MP4 e oferece o download. Use uma velocidade de voz menor se precisar aumentar a duração. Fora do intervalo preferido de 65 a 90 segundos o painel exibe um aviso e conserva a duração real. Cada cena precisa respeitar os limites do respectivo template.

POST /api/v1/articles/{id}/films recebe voice (as mesmas configurações e cenas da síntese), voiceId, track e effects. A API reavalia a notícia, confirma o roteiro e resolve as versões do catálogo. O worker exige o mesmo identificador calculado para a síntese e confere o WAV, cada palavra e os intervalos reais. A saída de 1080 × 1920 a 30 fps usa H.264 e AAC. O FFprobe verifica codecs, tamanho e duração antes da liberação. O worker registra a origem dos dados, configurações da renderização e créditos no volume privado. Não compartilhe esse volume. O progresso e o resultado final usam as rotas de vídeo descritas acima.

Para o teste completo local, compile as imagens com docker compose build, inicie o Ollama e habilite RADAR_TEST_FILM=1 antes de executar pwsh -File tests/voice_integration.ps1. Os artefatos do teste ficam em storage/film-test-* e utilizam matérias controladas. Não representam uma produção aprovada para publicação.

## Produção em segundo plano

No painel de Notícias, abra uma matéria já importada e escolha Produzir em segundo plano. O processamento usa PostgreSQL e [Hangfire Core](https://www.hangfire.io/licenses/) com [Hangfire.PostgreSql](https://github.com/hangfire-postgres/Hangfire.PostgreSql), sem painel Hangfire exposto, serviço pago ou Redis. A fila inicia na notícia importada, revalida evidências, planeja o roteiro, solicita voz e MP4 ao worker e verifica o resultado. As opções padrão são Alex a 0,85, pausas de 240 ms, trilha de Beethoven e efeitos. Para outras configurações use o modo por etapas.

Fechar a aba não cancela o trabalho. A execução requer o Docker Desktop e o Ollama local. A API mantém uma produção por notícia. Uma nova solicitação devolve a produção existente. Há um consumidor por instância, recuperação periódica de tarefas pendentes e retentativas após falhas transitórias. Após três falhas, Retomar repete a etapa interrompida. Uma rejeição exige nova verificação. Artefatos ausentes no worker podem exigir nova síntese. Os resultados intermediários e eventos são persistidos no PostgreSQL, os arquivos no volume do worker. Preserve os dois volumes. Não há publicação automática.

Rotas autenticadas

- POST /api/v1/articles/{id}/production inicia ou consulta a produção da notícia.
- GET /api/v1/productions lista os 100 trabalhos mais recentemente atualizados.
- GET /api/v1/productions/{id} mostra etapas, falhas, referências, análise e roteiro.
- POST /api/v1/productions/{id}/retry retoma uma falha ou reabre uma rejeição para nova análise.

Para testar recuperação em ambiente descartável, defina RADAR_TEST_PRODUCTION=1 e rode pwsh -File tests/voice_integration.ps1 depois de docker compose build. A prova reinicia a API do projeto temporário, interrompe o worker desse projeto, aguarda as tentativas e verifica se o identificador da voz e o plano sobrevivem à retomada. Não use serviços de produção no lugar desse ambiente.

### Acompanhamento

O painel de Produção mostra os 100 trabalhos mais recentes e permite filtrar por andamento, pronto, bloqueado ou falha. Os percentuais de voz indicam a etapa. Na renderização o percentual é atualizado pelo número de quadros processados no worker. Abra Ver etapas para conferir os horários, as referências, a leitura esportiva e o roteiro. Em um trabalho pronto, use Assistir para carregar o vídeo e baixar o MP4. Pronto para avaliação não implica aprovação editorial.

### Qualidade na fila de produção

Em "Ver etapas", a API apresenta a avaliação salva em `quality`. Cada critério vale 20 pontos e todos são obrigatórios para liberar a produção. A fila verifica referências corroborantes, consistência do placar e retrospecto, manifesto e créditos de áudio, perfil audiovisual e coincidências de 12 palavras consecutivas com as matérias corroborantes. Uma interrupção por falta de evidência antes da avaliação completa registra zero e o motivo. Produções anteriores à migração podem não ter nota.

O worker confere o identificador do manifesto, a origem esportiva e, para vídeos narrados, os domínios e créditos antes de servir o MP4. A nota completa se aplica à fila, não às prévias ou exportações manuais. A comparação textual não detecta paráfrases. A nota não certifica direitos de terceiros nem substitui a revisão de voz, imagens e conteúdo pelo responsável editorial.

### Vídeos com jogadores e leitura tática

Os roteiros `result.pt-BR.v2` usam o nome corrente do clube na fala, nas legendas e nas ilustrações. A apuração continua a comparar os nomes originais do provedor. A alteração de `visualVersion` separa os novos renders das versões anteriores em cache. Para atualizar um roteiro antigo, gere novamente o plano e a voz.

Os jogadores são desenhos articulados do próprio projeto. As cores e faixas são ilustrativas, sem reprodução de escudos, patrocinadores ou atletas identificáveis. A simulação explica uma possibilidade de ataque pelo lado e a cobertura do volante. Não há dados de rastreamento ou inferência da formação real dos times. A escolha do time que ataca serve à demonstração (vencedor ou mandante em empate). O campo usa as marcas de tempo da fala para iniciar os movimentos. Os testes de animação em `worker/test_action.py` exigem Pillow e font-roboto, presentes no ambiente de mídia.

### Produção automática por RSS

O padrão é manual. Em `.env`, configure `RADAR_DAILY_LIMIT=2`, por exemplo, e execute `docker compose up -d --build`. Valores entre 1 e 100 habilitam a consulta a cada 15 minutos. Zero ou valor inválido desativa novas consultas automáticas. A fila já criada segue normalmente.

Ao iniciar a API com limite positivo, a coleta é agendada imediatamente e se repete a cada 15 minutos. O painel consulta a fila mesmo quando ainda não há produções. Não exige colar links ou manter o navegador aberto. Mantenha os serviços Docker, o Ollama e a conexão ativos. Sem fontes ativas cadastradas a fila fica vazia.

A automação consulta feeds ativos e prioriza anúncios de contratação e títulos com placar explícito e menção à Série A. Considera publicações datadas dos últimos sete dias, até 100 matérias sem texto por fonte, oito leituras de páginas por fonte e 500 matérias com texto por ciclo. A coleta usa as mesmas restrições de rede do modo manual e orçamento de três minutos. Para placares, a verificação exige confirmação independente e dados de partida do OpenFootball antes de reservar uma vaga. Para contratações de técnicos, exige que título e abertura da matéria identifiquem o clube e o profissional em duas publicações distintas, sem republicação detectada. A cobertura é restrita às formas de anúncio e clubes reconhecidos em CoachNews.cs. O vídeo usa uma simulação tática ilustrativa, sem atribuir escalações, placares ou declarações ao técnico. Cada nova produção automática ocupa uma vaga no dia de Brasília, mesmo se falhar. A partida é deduplicada por data, mandante e visitante. Os anúncios de técnico são deduplicados por ano, clube e nome do técnico. Tentativas manuais não consomem cota automática. Nenhuma publicação externa é feita.

Os feeds são cadastros locais. Para a apuração jornalística, o sistema compara textos e registra links como evidência. O roteiro usa fatos extraídos, sem reutilizar imagens, gravações ou texto integral de terceiros no vídeo. Validar autorizações de uso comercial antes da publicação. RSS disponível não equivale a uma licença para republicar a matéria.

### Exportação para revisão

Em Produções, abra Ver etapas de uma produção pronta e aprovada tecnicamente pelo roteiro atual. Escolha TikTok, Reels ou Shorts. A rota autenticada `GET /api/v1/productions/{id}/export/{platform}` aceita `tiktok`, `reels` e `shorts`. O ZIP contém o MP4, sugestão de publicação em texto e JSON, roteiro, referências corroborantes e créditos. A exportação consulta o worker novamente para conferir o manifesto antes de copiar a mídia. Não há envio para redes sociais.

### Celular na rede local (#19)

O perfil normal continua em http://127.0.0.1:5080. A vista móvel inclui navegação por seção, saída da sessão e um manifesto para uso futuro como PWA. Não há modo offline nem cache de notícias por service worker. Sair limpa o estado local do painel. A chave administrativa compartilhada continua válida no servidor.

Para o teste em um aparelho físico, use uma rede privada e um certificado de servidor cujo endereço IP corresponda ao IPv4 privado do computador e cuja cadeia já seja confiável no telefone. Verifique a confiança antes de digitar a chave. Não prossiga diante de alertas de certificado. Não exponha a porta no roteador.

1. Defina `RADAR_CERT_PATH` com o caminho absoluto do arquivo PFX protegido por senha, fora de pastas sincronizadas e repositórios. O arquivo é montado somente para leitura. Defina `RADAR_LAN_IP` com o endereço privado da interface e `RADAR_CERT_PASSWORD` com a senha no ambiente local da sessão. Não use endereço curinga.
2. Execute `docker compose -f docker-compose.yml -f compose.mobile.yml up -d --build`. Confira em `docker compose ps` o IP da porta 5443. Restrinja o acesso ao aparelho no firewall.
3. No aparelho, abra `https://<IPv4-privado>:5443`, entre e confira serviços, fila, notícias, tabela e fontes. Confira a rolagem, os controles do vídeo e o download. Toque em Sair. Registre apenas resultado, modelo do aparelho e navegador, sem dados de acesso.
4. Para desligar o acesso móvel, execute `docker compose up -d --no-deps --force-recreate api` sem a sobreposição. Confirme que 5443 deixou de ser publicada.

Teste de interface reproduzível em loopback com a sobreposição acima, IP 127.0.0.1, certificado temporário e Chromium local. Instale `npm install --prefix storage/mobile-tools --no-audit --no-fund playwright-core@1.66.1`. Configure NODE_PATH para o diretório node_modules dessa instalação, CHROMIUM_PATH para o executável, RADAR_TEST_PEM para a parte pública do certificado e ADMIN_TOKEN no ambiente de teste. Execute `node tests/mobile.cjs`. O teste fixa a chave pública da instância de teste, restringe pedidos à origem de loopback e verifica a sessão em larguras de 320, 390 e 430 pixels. O aceite em celular físico é uma etapa separada.

Referências de configuração em [HTTPS no ASP.NET Core com Docker](https://learn.microsoft.com/en-us/aspnet/core/security/docker-https?view=aspnetcore-10.0) e [publicação de portas no Docker](https://docs.docker.com/engine/network/port-publishing/).
