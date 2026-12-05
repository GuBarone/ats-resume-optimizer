---
tool_id: "TL-02"
name: "job_aggregator"
owner_agent: "AG-02"
deterministic: true
max_job_age_days: 30
max_results_per_query: 20
provider_chain:
  - "jsearch"
  - "serpapi"
  - "gupy_endpoint"
  - "agent_reach"
  - "jina_search"
  - "duckduckgo_html"
  - "duckduckgo_lite"
  - "offline_baseline"
dedup_keys:
  - "normalized_url"
  - "company_title_pair"
sanitize_market_data: true
---

# Spec: `TL-02` — `job_aggregator`

## Papel Determinístico (Nunca Delegar ao LLM)

Consultar APIs agregadoras e fontes públicas de vagas em cadeia de failover, eliminar duplicatas, descartar anúncios publicados há mais de `max_job_age_days` (`30` dias) e sanitizar descrições contra *Indirect Prompt Injection* antes do processamento por `AG-02`.

## Pipeline Interno da Tool

1. **Failover Multi-API (`[JOB-04]`):** Percorrer `provider_chain` até obter resultados válidos ou acionar `offline_baseline`.
2. **Filtro Temporal (`[JOB-01]`):** Descartar vagas com idade superior a `max_job_age_days`.
3. **Deduplicação (`[JOB-02]`):** Normalizar URL, nome da empresa e título do cargo usando `dedup_keys`.
4. **Sanitização Web (`[JOB-03]`):** Aplicar limpeza de tags e padrões de *Indirect Prompt Injection* encapsulando o conteúdo em `<MARKET_DATA>`.

## Critérios de Verificação

- Vagas com > 30 dias são descartadas automaticamente.
- Vagas repetidas entre dois provedores geram apenas 1 item na lista final.
- Falha (timeout/HTTP 429) no provedor primário aciona automaticamente o próximo provedor da cadeia.
