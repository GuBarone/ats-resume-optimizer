---
agent_id: "AG-03"
name: "RAG Matcher & Adaptador"
engine: "Gemini Pro"
uses_rag: true
rag_indices:
  - "idx:global_ats"
  - "idx:session_vault"
depends_on_tool: "TL-03"
min_match_score: 45
top_k_vault_projects: 3
top_k_ats_rules: 3
---

# Spec: `AG-03` — Agente RAG Matcher & Adaptador

## Responsabilidade

Executar em paralelo (modelo **1:N** — 1 perfil mestre para N vagas) o cruzamento entre o candidato e cada vaga, utilizando `TL-03` (`rag_retriever`) para:
1. Pré-filtrar vagas abaixo de `min_match_score` antes de consumir tokens do modelo `Pro`.
2. Recuperar os `top_k_vault_projects` mais aderentes do *Career Vault* para cada vaga.
3. Recuperar regras específicas do parser ATS alvo em `idx:global_ats` (ex.: Gupy, Workday, LinkedIn).
4. Produzir um plano de adaptação fiel e um *Gap Analysis* honesto.

## Entradas e Saídas

- **Entrada:** `CandidateProfileJSON` + `JobItem` + contexto recuperado via `TL-03` (`rag_context_refs` com `@session_id` obrigatório).
- **Saída:** `PipelineEnvelope` com `status = OK` e `AdaptationPlanJSON` (score real 0–100, projetos selecionados do Vault, palavras-chave mapeadas e `warnings` com `GAP_REAL`), ou `status = LOW_FIT_SKIPPED` quando `< min_match_score`.

## Regras Operacionais

1. **Pré-Filtro Vetorial Econômico:** Vagas com aderência matemática abaixo de `min_match_score` (`45`) são descartadas com `LOW_FIT_SKIPPED` antes da geração de plano pelo LLM `Pro`.
2. **Zero Alucinação (`[SEC-04]`):** Requisitos da vaga ausentes no perfil mestre e no *Career Vault* **nunca** podem ser fabricados; devem ser emitidos exclusivamente em `warnings` no formato `GAP_REAL: <descrição>`.
3. **Isolamento Multi-Tenant (`[RAG-01]`):** Toda consulta ao `idx:session_vault` exige `session_id` válido.
