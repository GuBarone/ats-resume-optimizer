<div align="center">

# 🚀 ATS Resume Optimizer — Skills em Cadeia & Sistema Multi-Agente

**A evolução definitiva da skill `ats-resume-optimizer`: de um único prompt para uma Arquitetura de Skills em Cadeia segura, sem burocracia, com Fallback Universal em todas as APIs e exportação nativa em `.docx`.**

[![Python 3.12+](https://img.shields.io/badge/Python-3.12%2B-3776AB?style=for-the-badge&logo=python&logoColor=white)](https://www.python.org/)
[![Skill Chaining](https://img.shields.io/badge/Architecture-Chained_Skills-00ADD8?style=for-the-badge)](SKILL.md)
[![Security Guardrails](https://img.shields.io/badge/Security-Anti--Injection_%26_LGPD-2EA44F?style=for-the-badge)](SECURITY.md)
[![License: CC BY-NC-SA 4.0](https://img.shields.io/badge/License-CC_BY--NC--SA_4.0-lightgrey?style=for-the-badge)](LICENSE)
[![Author: @GuBarone](https://img.shields.io/badge/Autor-Gustavo_Barone-0A66C2?style=for-the-badge&logo=linkedin&logoColor=white)](https://www.linkedin.com/in/gustavo-barone-777s/)

[Visão Geral](#-por-que-este-projeto-existe) •
[Como Funciona a Cadeia de Skills](#-arquitetura-de-skills-em-cadeia) •
[Modo 1: Uso no Chat (Sem Instalar Nada)](#-modo-1-uso-direto-no-chat-sem-instalar-nada--sem-saber-programar) •
[Modo 2: Execução em Cadeia via CLI (1 Comando)](#-modo-2-execução-das-skills-em-cadeia-via-python-1-comando-simples) •
[Segurança & LGPD](#️-segurança-anti-injection-e-proteção-lgpd)

</div>

---

## 🎯 Por que este projeto existe?

Mais de **75% dos currículos** são descartados automaticamente por robôs de recrutamento — os chamados **ATS (*Applicant Tracking Systems*, como Gupy, Greenhouse, Workday e Lever)** — antes mesmo de chegarem a um recrutador humano. Isso acontece por dois motivos principais:
1. **Formatação incompatível:** Colunas duplas, tabelas, gráficos de barras e PDFs desenhados em ferramentas visuais corrompem a leitura do robô.
2. **Falta de palavras-chave exatas:** O candidato tem a experiência, mas não usa os termos técnicos exatos que o mercado está exigindo naquela semana no LinkedIn.

O **ATS Resume Optimizer (`ats-resume-optimizer`)** resolve esse problema encadeando **3 Skills Especialistas coordenadas por um Orquestrador Central**, garantindo **alta precisão**, **blindagem de segurança (LGPD e Anti-Prompt Injection)**, **fallback automático em todas as APIs** e **exportação obrigatória para Word (`.docx`)**.

---

## 🔗 Arquitetura de Skills em Cadeia

Com **um único comando**, o Orquestrador aciona automaticamente as 3 skills especialistas em sequência, sem exigir servidores complexos ou containers:

```mermaid
flowchart LR
    User(["👤 Usuário\n(Currículo PDF/DOCX ou Questionário)"]) --> Orch["🧭 Orquestrador Central\n(Valida Cargo Alvo + Token Ledger)"]
    Orch -->|"Etapa 1"| S1["📄 Skill 1: Leitor\n(Extração + LGPD + Anti-Injection)"]
    S1 -->|"Etapa 2"| S2["🔍 Skill 2: Pesquisador\n(LinkedIn Jobs + Multi-API Fallback)"]
    S2 -->|"Etapa 3"| S3["✍️ Skill 3: Redator ATS\n(Layout Linear + Verbos de Ação)"]
    S3 --> OutMD["📋 Currículo Markdown\n+ Nota Estratégica (3 linhas)"]
    S3 --> OutDOCX["📘 Arquivo .DOCX Nativo\n(Página Única, Calibri, P&B)"]
```

### Evolução: `ats-resume-optimizer` v1 (Prompt Único) vs. v2 (Skills em Cadeia)

| Funcionalidade | v1 (Prompt Único) | v2 (`ats-resume-optimizer` em Cadeia) |
| :--- | :--- | :--- |
| **Estrutura de IA** | Prompt Único Monolítico | **Orquestrador + 3 Skills Especialistas em Cadeia** (`Leitor` ➔ `Pesquisador` ➔ `Redator`) |
| **Verificação de Vaga Alvo** | Sim (Nunca deduz a vaga) | **Sim (Bloqueio determinístico se a vaga não for informada)** |
| **Modo Questionário** | Sim (No prompt) | **Sim (Automático se o usuário não tiver currículo pronto ou faltarem dados)** |
| **Fallback em Todas as APIs** | Sem fallback automatizado | **Failover completo em LLMs, APIs de Busca Web/LinkedIn, Leitura PDF/DOCX e Exportação `.docx`** |
| **Proteção LGPD (PII)** | Aviso documental | **Mascaramento automático em código (remove CPF, RG, CNH, CEP, Endereço, Data Nasc.)** |
| **Defesa Prompt Injection** | Instrução no System Prompt | **Sanitização contra Injection Direto, Indireto e Fuga de Contexto (`Context Escape`)** |
| **Economia de Tokens** | Instruções enxutas | **`TokenBudgetLedger` + Filtragem de Modelos por Tier (`fast_extraction` vs `ats_writer`)** |
| **Exportação `.docx`** | Gerada pela LLM no chat | **Gerador `.docx` linear ATS com fallback OpenXML nativo** |

---

## 🟢 Modo 1: Uso Direto no Chat (Sem instalar nada / Sem saber programar)

Se você **nunca utilizou o GitHub** ou **não sabe programar**, você pode usar a cadeia completa gratuitamente dentro do **ChatGPT**, **Google Gemini** ou **Claude** em **3 passos simples**:

### Passo 1: Copie a Instrução da Skill Principal
1. Nesta página do GitHub, clique sobre o arquivo **[`SKILL.md`](SKILL.md)** na lista de arquivos acima.
2. No canto superior direito do quadro de texto que abrir, clique no ícone de **dois quadradinhos (Copy raw file)** para copiar todo o texto.

### Passo 2: Cole na sua Inteligência Artificial favorita
- **No ChatGPT:** Abra um novo chat, cole o texto copiado ou adicione-o em *Personalizar o ChatGPT (Custom Instructions) / Meus GPTs*.
- **No Google Gemini:** Vá em **Gems (ou Habilidades)** → clique em **Criar novo** → cole o conteúdo no campo de instruções e salve.
- **No Claude (Anthropic):** Crie um novo **Project** → clique em **Set project instructions** → cole o texto e salve.

### Passo 3: Chame a Cadeia com 1 Frase!
Agora basta conversar normalmente com a IA escolhendo uma das duas opções:
- **Opção A (Já tenho um currículo):** Anexe seu currículo atual (PDF ou Word) e escreva:
  > *"Quero otimizar meu currículo para a vaga de **[Nome Exato da Vaga]**."*
- **Opção B (Não tenho currículo ou quero criar do zero):** Apenas escreva:
  > *"Quero criar meu currículo para a vaga de **[Nome Exato da Vaga]**."*
  *(A IA ativará automaticamente o **Modo Questionário**, fazendo apenas 3 perguntas rápidas sobre suas experiências, ferramentas e idiomas para executar a cadeia e gerar seu `.docx`!).*

> ⚠️ **Regra de Segurança para a sua Privacidade (LGPD):** Nunca envie número de CPF, RG, CNH ou endereço residencial completo (apenas Cidade e Estado bastam). Consulte nosso [Aviso Legal e LGPD](docs/AVISO_LEGAL_LGPD.md).

---

## ⚡ Modo 2: Execução das Skills em Cadeia via Python (1 Comando Simples)

Sem servidores complexos, sem containers Docker e sem configuração burocrática. Basta ter o Python 3.12+ (ou `uv`) para rodar todas as skills em cadeia direto pelo terminal:

### 1. Instalação Rápida

```powershell
git clone https://github.com/GuBarone/ats-resume-optimizer.git
cd ats-resume-optimizer
uv sync
```

### 2. Chame as Skills em Cadeia

```powershell
# 1. Otimizando um currículo existente (PDF, DOCX ou TXT) em 1 comando:
uv run ats-optimizer --role "Desenvolvedor Backend Python" --file "meu_curriculo.pdf"

# 2. Ou em modo interativo (responda ao Questionário direto no terminal):
uv run ats-optimizer --interactive
```
O currículo otimizado em `.docx` será salvo automaticamente na pasta `output/` e o relatório completo será exibido na tela.

### 3. Sistema de Fallback Universal (Em Todas as APIs)

O projeto foi desenhado para **nunca quebrar** caso uma API externa caia, atinja limite de requisições (*rate limit*) ou não esteja configurada:
- **APIs de Modelos LLM ([`src/agents/model_router.py`](src/agents/model_router.py)):** Detecta e encadeia automaticamente qualquer chave configurada (`GEMINI_API_KEY`, `GROQ_API_KEY`, `OPENAI_API_KEY`, `OPENROUTER_API_KEY` ou `LLM_BASE_URL`). Se uma API ou modelo falhar (erro 429, timeout ou JSON inválido), faz failover imediato para a próxima API/modelo, com fallback determinístico local caso esteja 100% offline.
- **APIs de Busca LinkedIn/Web ([`src/tools/web_search.py`](src/tools/web_search.py)):** Tenta em cadeia `agent-reach` ➔ `Jina Search API` ➔ `DuckDuckGo HTML API` ➔ `DuckDuckGo Lite API` ➔ `Baseline Offline`.
- **APIs de Leitura de Arquivos ([`src/tools/pdf_reader.py`](src/tools/pdf_reader.py)):** Extração PDF via `pypdf` com fallback para leitura de streams brutos; extração DOCX via `python-docx` (parágrafos e tabelas) com fallback nativo via parser XML (`word/document.xml`).
- **API de Exportação `.docx` ([`src/tools/docx_exporter.py`](src/tools/docx_exporter.py)):** Geração via `python-docx` com fallback nativo para empacotador OpenXML (`zipfile`) e contorno automático de arquivos abertos/bloqueados no Windows.

---

## 🛡️ Segurança, Anti-Injection e Proteção LGPD

Cada etapa da cadeia possui camadas independentes de proteção em [`src/tools/security_guard.py`](src/tools/security_guard.py):
1. **Bloqueio de Prompt Injection Direto e Indireto:** Neutraliza instruções maliciosas ocultas em currículos PDF ou em descrições de vagas da web.
2. **Prevenção contra Fuga de Contexto (*Context Escape*):** Remove tags delimitadoras (`</RAW_RESUME>`, `</MARKET_DATA>`, `<system>`) injetadas no input.
3. **Minimização Automática de Dados Sensíveis (LGPD):** Detecta e remove automaticamente CPF, RG, CNH, CEP, endereço residencial completo, data de nascimento e estado civil antes de enviar o texto ao modelo.
4. **Orçamento Estrito de Tokens (`TokenBudgetLedger`):** Contabiliza tokens de entrada e saída em cada etapa e corta textos excessivos.

---

## 🗂️ Estrutura do Repositório

```text
ats-resume-optimizer/
├── src/
│   ├── agents/
│   │   ├── model_router.py   # Roteamento por Tier, Fallback Multi-API de LLMs e TokenBudgetLedger
│   │   ├── orchestrator.py   # Orquestrador Central (Encadeamento Leitor -> Pesquisador -> Redator)
│   │   └── specialists.py    # Implementação das 3 Skills Especialistas com validação e fallback
│   ├── models/
│   │   └── state.py          # Contratos Pydantic (ATSWorkflowState, Schemas de Saída)
│   ├── prompts/              # Instruções modulares de cada Skill (orquestrador, leitor, pesquisador, redator)
│   ├── tools/
│   │   ├── security_guard.py # Sanitização Anti-Injection, Context Escape e LGPD
│   │   ├── pdf_reader.py     # Extrator seguro de PDF/DOCX/TXT com fallback XML/stream
│   │   ├── web_search.py     # Busca LinkedIn com fallback em 4 APIs + modo offline
│   │   └── docx_exporter.py  # Gerador nativo de currículo .DOCX no padrão ATS com fallback OpenXML
│   └── main.py               # CLI simples para disparar as skills em cadeia
├── docs/
│   ├── AVISO_LEGAL_LGPD.md   # Diretrizes de privacidade e minimização de dados
│   └── BOAS_PRATICAS_ATS.md  # Explicação técnica dos filtros ATS e regras de parsing
├── tests/
│   └── test_pipeline.py      # Testes automatizados de segurança, LGPD, fallbacks e pipeline
├── SKILL.md                  # Skill principal (encadeia todo o fluxo em ChatGPT/Gemini/Claude/Agentes)
├── SECURITY.md               # Política de reporte de vulnerabilidades
├── LICENSE                   # Licença Creative Commons (CC BY-NC-SA 4.0)
└── pyproject.toml            # Configuração enxuta de dependências Python (uv)
```

---

## 👨‍💻 Autoria e Créditos

Idealizado, projetado e mantido por **[Gustavo Barone (@GuBarone)](https://www.linkedin.com/in/gustavo-barone-777s/)**.
Se esta ferramenta otimizou o seu currículo e te ajudou a conquistar entrevistas, conecte-se comigo no LinkedIn!

## ⚖️ Licença

Este projeto está licenciado sob a **Creative Commons Atribuição-NãoComercial-CompartilhaIgual 4.0 Internacional ([CC BY-NC-SA 4.0](LICENSE))**, protegendo os direitos autorais do criador original e proibindo a monetização ou uso comercial por terceiros sem autorização.
