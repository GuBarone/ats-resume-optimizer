---
manifest_version: "2.1.0"
project: "ats-resume-optimizer"
ide_environment: "Google Antigravity App"
architecture: "Multi-Agent Pipeline + Hybrid RAG (Redis Stack) + Deterministic Tools"
orchestration_pattern: "Blackboard State Machine (Strict JSON Envelopes)"
---

# SYSTEM_MANIFEST.md — Arquitetura Mestre e Fluxo de Dados

> **Linhagem do Projeto:** Evolução arquitetural do [GuBarone/ats-resume-optimizer](https://github.com/GuBarone/ats-resume-optimizer), originalmente inspirado e baseado na skill universal [GuBarone/ats-resume-ai-skill](https://github.com/GuBarone/ats-resume-ai-skill).

## Protocolo Obrigatório para Agentes do Antigravity App

1. **Planejamento Antes de Código:** Para qualquer nova feature, agente ou alteração em mais de 2 arquivos, gere primeiro um **Implementation Plan (Artifact)** listando arquivos impactados, contratos JSON e critérios de teste. Só escreva código após aprovação do usuário.
2. **Separação de Camadas:** `.agents/` governa o desenvolvimento no Antigravity (Rules e Skills); `specs/`, `knowledge_base/` e `src/` governam o produto SaaS em execução. Nunca misture prompts de runtime dentro de `.agents/rules/`.
3. **Spec como Fonte Única da Verdade:** Antes de alterar qualquer agente ou ferramenta em `src/`, leia o respectivo arquivo em `specs/agents/*.md` ou `specs/tools/*.md` e carregue os parâmetros ajustáveis do bloco YAML (não faça *hardcode* de limites, TTLs ou scores).
4. **Hierarquia de Regras:** Todo código e documentação deve obedecer às regras em `.agents/rules/00-contrato-core-ats.md` e às diretrizes de `AGENTS.md`.

---

## 1. Fluxo de Dados End-to-End (Runtime do SaaS)

```text
[Usuário: Currículo Base + Cargo Alvo + (Opcional) Projetos/Portfólio]
                                │
                                ▼
               ┌─────────────────────────────────┐
               │   AG-00: AGENTE ORQUESTRADOR    │ ◄── State Machine (trace_id, session_id, budget)
               └────────────────┬────────────────┘
                                │
          ┌─────────────────────┴─────────────────────┐
          ▼ (Execução Paralela A)                     ▼ (Execução Paralela B)
┌──────────────────────────┐                ┌──────────────────────────┐
│ AG-01: LEITOR & LGPD     │                │ AG-02: CAÇADOR DE VAGAS  │
│ Tool: TL-01 (Parser)     │                │ Tool: TL-02 (Aggregator) │
│ - Bloqueia Injection     │                │ - Consulta APIs/SERP     │
│ - Remove PII (LGPD)      │                │ - Filtra cargo/30 dias   │
│ - Emite CandidateJSON    │                │ - Emite JobListJSON      │
└────────────┬─────────────┘                └────────────┬─────────────┘
             │                                           │
             ▼ (Indexa Career Vault c/ TTL)              ▼ (Indexa Vagas c/ TTL)
      ┌────────────────────────────────────────────────────────┐
      │         CAMADA RAG HÍBRIDO (Redis Stack / Vector)      │
      │  [idx:global_ats]  +  [idx:session_vault (@session_id)]│
      └───────────────────────────┬────────────────────────────┘
                                  │ (Busca Híbrida: Vetorial + BM25)
                                  ▼
               ┌─────────────────────────────────┐
               │ AG-03: RAG MATCHER & ADAPTADOR  │ ◄── Executa em paralelo (1:N vagas)
               │ Tool: TL-03 (RAG Retriever)     │     Descarta vagas < min_match_score
               │ - Calcula Score Real (0-100)    │
               │ - Puxa Top-K projetos do Vault  │
               │ - Lista Gaps sem inventar nada  │
               └────────────────┬────────────────┘
                                │ (AdaptationPlanJSON por vaga)
                                ▼
               ┌─────────────────────────────────┐
               │ AG-04: REDATOR & EXPORTADOR     │ ◄── Loop determinístico (máx. 2 retries)
               │ Tool: TL-04 (DOCX Validator)    │     se LibreOffice + pypdf > 1 página
               │ - Redige copy linear ATS        │
               │ - Renderiza DOCX + prova PDF    │
               └────────────────┬────────────────┘
                                │ (ValidatedDocxArtifact — 1 página exata)
                                ▼
               ┌─────────────────────────────────┐
               │ AG-05: COFRE TEMPORÁRIO & ENVIO │
               │ Tool: TL-05 (Temp Vault TTL)    │
               │ - Grava com expiração 24h-72h   │
               │ - Entrega Dashboard / Extensão  │
               └─────────────────────────────────┘
```

---

## 2. Onde Aplicar RAG (e Onde Não Aplicar)

### Os 3 Índices RAG (Redis Stack — RediSearch + Vector Similarity)

1. **RAG de Inteligência ATS (`idx:global_ats` — Índice Global Somente Leitura):** armazena guias de parsers reais (Gupy, Workday, Greenhouse, LinkedIn), dicionário de sinônimos técnicos e banco de verbos de ação (fórmula XYZ/STAR), populados a partir de `knowledge_base/`.
2. **RAG de *Career Vault* (`idx:session_vault` — Efêmero com TTL 24h–72h):** indexa o histórico estendido do candidato (currículo base + projetos GitHub + pesquisas acadêmicas que não caberiam em 1 página) com isolamento obrigatório por `@session_id`. Na adaptação **1:N**, seleciona os 2 ou 3 projetos mais aderentes a cada vaga.
3. **Pré-Filtro Vetorial de Vagas (`idx:session_vault` — Efêmero com TTL 24h):** cruza os embeddings das vagas trazidas pelo Caçador com o embedding do Perfil Mestre, descartando vagas abaixo de `min_match_score` (ex.: < 45%) antes de acionar modelos LLM mais caros.

### Onde NÃO Usar RAG

- **Leitura inicial do currículo (`AG-01`):** nunca fragmentar (*chunk*) um currículo curto de 1–2 páginas na extração inicial; o parser determinístico (`TL-01`) extrai o documento inteiro para preservar a relação entre empresa, cargo e datas.
- **Guardrails de segurança e layout:** regras críticas (Anti-Prompt Injection, remoção LGPD e limite rígido de 1 página) nunca dependem de recuperação probabilística; permanecem fixas em código e nos contratos de `.agents/rules/` e `specs/`.

---

## 3. Catálogo de Skills de Runtime (Agentes do SaaS)

| ID | Agente / Skill | Spec Ajustável | Motor | Entrada | Saída | Usa RAG? |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `AG-00` | **Orquestrador** | [00_orquestrador.md](specs/agents/00_orquestrador.md) | Código + Flash | `UserRequest` | `SessionSummary` | Não |
| `AG-01` | **Leitor & Guardião LGPD** | [01_leitor_lgpd.md](specs/agents/01_leitor_lgpd.md) | Gemini Flash | `RawFile` / `RawText` | `CandidateProfileJSON` | Não |
| `AG-02` | **Caçador de Vagas** | [02_cacador_vagas.md](specs/agents/02_cacador_vagas.md) | Gemini Flash | `TargetRole` + `Filters` | `JobListJSON` | Não |
| `AG-03` | **RAG Matcher & Adaptador** | [03_rag_matcher.md](specs/agents/03_rag_matcher.md) | Gemini Pro | `Candidate` + `JobItem` | `AdaptationPlanJSON` | **Sim (Global + Sessão)** |
| `AG-04` | **Redator & Exportador** | [04_redator_ats.md](specs/agents/04_redator_ats.md) | Gemini Pro | `AdaptationPlanJSON` | `ValidatedDocxArtifact` | **Sim (Global ATS/Copy)** |
| `AG-05` | **Cofre Temporário & Envio** | [05_cofre_envio.md](specs/agents/05_cofre_envio.md) | Determinístico | `ValidatedDocxArtifact` | `DownloadKit` / `Autofill` | Não |

---

## 4. Catálogo de Ferramentas Determinísticas (Tools)

| ID | Tool | Spec Ajustável | Papel Determinístico (Nunca delegar ao LLM) |
| :--- | :--- | :--- | :--- |
| `TL-01` | `document_parser` | [tool_document_parser.md](specs/tools/tool_document_parser.md) | Extrai PDF/DOCX, aplica Regex LGPD e filtro heurístico Anti-Injection. |
| `TL-02` | `job_aggregator` | [tool_job_aggregator.md](specs/tools/tool_job_aggregator.md) | Consome APIs (JSearch/SerpAPI/Gupy), deduplica e descarta vagas > 30 dias. |
| `TL-03` | `rag_retriever` | [tool_rag_retriever.md](specs/tools/tool_rag_retriever.md) | Gera embeddings, executa busca híbrida (Vetorial + BM25) com RRF e impõe filtro `@session_id`. |
| `TL-04` | `docx_validator` | [tool_docx_validator.md](specs/tools/tool_docx_validator.md) | Aplica 3 perfis de densidade e valida página única real via LibreOffice Headless + `pypdf`. |
| `TL-05` | `temp_vault` | [tool_temp_vault.md](specs/tools/tool_temp_vault.md) | Salva arquivos com TTL automático (Redis/S3) e gera links temporários/payload da extensão. |

---

## 5. Contrato Inter-Agentes (`PipelineEnvelope`)

Nenhum agente recebe histórico de chat de outro agente. Toda transição ocorre via JSON validado por `specs/schemas/pipeline_contracts.json`:

```json
{
  "trace_id": "uuid-v4",
  "session_id": "uuid-v4",
  "source_agent": "AG-03",
  "target_agent": "AG-04",
  "status": "OK | RETRY_REQUIRED | LOW_FIT_SKIPPED | BLOCKED_SECURITY | FAILED",
  "token_usage": { "input": 1420, "output": 580 },
  "rag_context_refs": [
    { "index": "global_ats", "doc_id": "gupy_parser_v2", "score": 0.91 },
    { "index": "session_vault", "chunk_id": "proj_api_estoque_pzaas", "score": 0.88 }
  ],
  "warnings": ["GAP_REAL: Vaga exige Kubernetes (não consta no perfil mestre)."],
  "payload": {}
}
```

---

## 6. Topologia de Customizações e Especificações

- **Camada do Antigravity App (`.agents/`):**
  - `.agents/rules/`: regras persistentes (`00-contrato-core-ats.md`, `01-padrao-docx-validador.md`, `02-padrao-rag-redis.md`, `03-padrao-scraping-vagas.md`, `04-padrao-resposta.md`).
  - `.agents/skills/`: skills modulares sob demanda e comandos `/slash` (`criar-agente-runtime`, `auditar-conformidade`, `adicionar-regra`, `implementar-spec`, `validar-pipeline`).
- **Camada Spec-Driven (`specs/`):**
  - `specs/agents/`: especificações e parâmetros YAML dos agentes `AG-00` a `AG-05`.
  - `specs/tools/`: especificações e parâmetros YAML das ferramentas `TL-01` a `TL-05`.
  - `specs/schemas/`: contratos JSON (`pipeline_contracts.json` — a criar na Sprint 1).
- **Base de Conhecimento RAG (`knowledge_base/`):**
  - `knowledge_base/ats_parsers/`: guias de parsing (`gupy.md`, `workday.md`, `linkedin_ats.md`).
  - `knowledge_base/taxonomies/`: sinônimos técnicos e senioridades (`sinonimos_tech.md`, `senioridades.md`).
  - `knowledge_base/copywriting/`: verbos de ação e fórmulas XYZ/STAR (`verbos_acao_xyz.md`).
