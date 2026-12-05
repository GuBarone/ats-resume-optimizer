---
tool_id: "TL-03"
name: "rag_retriever"
owner_agent: "AG-03"
deterministic: true
backend: "redis_stack"
global_index: "idx:global_ats"
session_index: "idx:session_vault"
hybrid_alpha: 0.6
rrf_k: 60
top_k_global: 3
top_k_session: 3
min_match_score: 45
session_ttl_hours: 24
max_ttl_hours: 72
require_session_id: true
---

# Spec: `TL-03` — `rag_retriever`

## Papel Determinístico (Nunca Delegar ao LLM)

Gerar embeddings, indexar documentos de conhecimento global (`idx:global_ats`) e chunks efêmeros de sessão (`idx:session_vault`) no **Redis Stack** (*RediSearch + Vector Similarity*), executar busca híbrida (Vetorial Cosseno + BM25 via *Reciprocal Rank Fusion* — RRF) e impor isolamento multi-tenant obrigatório por `@session_id`.

## Pipeline Interno da Tool

1. **Bloqueio Multi-Tenant (`[RAG-01]`):** Validar que `session_id` é não nulo e não vazio antes de qualquer leitura/escrita em `idx:session_vault`; lançar `SecurityError` caso contrário.
2. **Expiração Atômica (`[RAG-03]`):** Aplicar `EX` (`session_ttl_hours * 3600`, sempre `<= max_ttl_hours * 3600`) na mesma transação/pipeline de gravação no Redis.
3. **Busca Híbrida RRF (`[RAG-02]`):** Combinar ranking vetorial (Cosseno) e lexical (BM25) usando `hybrid_alpha` (`0.6`) e constante `rrf_k` (`60`).
4. **Pré-Filtro de Aderência:** Calcular score de aderência vaga × perfil mestre e sinalizar descarte se `< min_match_score` (`45`).

## Critérios de Verificação

- Teste automatizado comprovando que `session_id="B"` recebe zero resultados de `session_id="A"` (`[RAG-04]`).
- Chamada sem `session_id` lança `SecurityError`.
- Chaves gravadas em `idx:session_vault` possuem `TTL > 0` e `<= 72h`.
