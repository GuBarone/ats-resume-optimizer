---
agent_id: "AG-02"
name: "Caçador de Vagas"
engine: "Gemini Flash"
uses_rag: false
depends_on_tool: "TL-02"
max_job_age_days: 30
max_jobs_collected: 20
top_keywords_count: 5
session_ttl_hours: 24
---

# Spec: `AG-02` — Agente Caçador de Vagas

## Responsabilidade

Orquestrar `TL-02` (`job_aggregator`) para coletar vagas recentes e relevantes ao `cargo_alvo`, normalizar requisitos técnicos e preparar a lista `JobListJSON` para indexação temporária no pré-filtro vetorial.

## Entradas e Saídas

- **Entrada:** `TargetRole` (`cargo_alvo` exato) + `Filters` (localidade, senioridade, modalidade, `max_job_age_days`).
- **Saída:** `PipelineEnvelope` contendo `JobListJSON` (lista deduplicada de vagas com `job_id`, título, empresa, origem, data de publicação, requisitos obrigatórios, diferenciais e `top_5_keywords_linkedin`).

## Regras Operacionais

1. **Filtro Temporal (`[JOB-01]`):** Garantir que nenhuma vaga com mais de `max_job_age_days` (`30` dias) avance no pipeline.
2. **Defesa contra Indirect Prompt Injection (`[SEC-01]`, `[JOB-03]`):** Toda descrição obtida da web deve chegar delimitada em `<MARKET_DATA>` após limpeza determinística de `TL-02`.
3. **Extração Estruturada de Requisitos:** Separar `hard_skills_obrigatorias`, `hard_skills_diferenciais` e `verbos_acao_recomendados` sem inventar requisitos ausentes na vaga.
4. **Fallback Multi-Fonte:** Caso todas as APIs externas falhem, utilizar o baseline consolidado do mercado via `TL-02` mantendo sinalização explícita em `warnings`.
