---
agent_id: "AG-00"
name: "Orquestrador Central"
engine: "Código Determinístico + Gemini Flash"
uses_rag: false
orchestration_pattern: "Blackboard State Machine"
max_token_budget: 12000
parallel_branches:
  - "AG-01"
  - "AG-02"
max_parallel_jobs_per_session: 10
session_ttl_hours: 24
---

# Spec: `AG-00` — Agente Orquestrador

## Responsabilidade

Gerenciar a máquina de estados da sessão (`trace_id`, `session_id`, `TokenBudgetLedger`) e coordenar o pipeline entre os agentes `AG-01` a `AG-05` exclusivamente via envelopes JSON (`PipelineEnvelope`), sem compartilhar histórico de chat entre agentes.

## Entradas e Saídas

- **Entrada:** `UserRequest` (currículo base em PDF/DOCX/TXT ou questionário, `cargo_alvo` obrigatório e portfólio/projetos opcionais para o *Career Vault*).
- **Saída:** `SessionSummary` consolidando status por vaga, `warnings` (`GAP_REAL`), consumo de tokens e links/artefatos entregues por `AG-05`.

## Regras Operacionais

1. **Bloqueio de Cargo Alvo:** Nunca deduzir `cargo_alvo`. Se ausente, transicionar para `NEEDS_CLARIFICATION` e solicitar o título exato.
2. **Execução Paralela Inicial:** Disparar em paralelo o ramo A (`AG-01` + `TL-01`) e o ramo B (`AG-02` + `TL-02`).
3. **Gate de Orçamento e Aderência:** Controlar `max_token_budget` no `TokenBudgetLedger` e encaminhar apenas vagas aprovadas pelo pré-filtro vetorial (`AG-03`) para o redator (`AG-04`).
4. **Loop Determinístico de Exportação:** Coordenar até `max_retries` de `AG-04` quando `TL-04` indicar mais de 1 página.
5. **Fallback:** Em falha de provedor LLM ou API externa, acionar cadeia de failover definida em `src/agents/model_router.py` e registrar em `warnings`.
