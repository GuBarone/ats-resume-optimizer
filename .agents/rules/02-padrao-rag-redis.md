---
trigger: glob
globs: "**/backend/AtsResumeOptimizer.Api/Rag/**, **/specs/tools/tool_rag_retriever.md, **/specs/agents/03_rag_matcher.md"
description: "Regras de segurança multi-tenant e busca híbrida para a camada RAG sobre Redis Stack."
---

# Padrões Obrigatórios da Camada RAG

1. **[RAG-01] Isolamento Multi-Tenant Obrigatório:** Toda consulta ao índice `idx:session_vault` exige o filtro `@session_id:{session_id}`. Se `session_id` for nulo ou vazio, lançar `SecurityError` imediatamente. **Verificação:** Teste unitário validando exceção para `session_id` vazio/nulo.
2. **[RAG-02] Busca Híbrida (Vetorial + Lexical):** Combinar similaridade vetorial (Cosseno) com busca lexical (BM25) usando *Reciprocal Rank Fusion* (RRF), respeitando o peso `hybrid_alpha` definido em `specs/tools/tool_rag_retriever.md`. **Verificação:** Teste comparativo de ranking híbrido com termos literais e sinônimos.
3. **[RAG-03] Expiração LGPD no Redis:** Toda gravação de chunk de candidato ou vaga no Redis deve aplicar `EX` (TTL <= 72h, conforme `specs/tools/tool_rag_retriever.md`) na mesma transação/pipeline. **Verificação:** Checagem de `TTL` nas chaves gravadas em teste de integração.
4. **[RAG-04] Teste de Isolamento Entre Sessões:** Toda alteração em `src/rag/` deve passar por teste automatizado comprovando que `session_id="B"` recebe zero resultados de `session_id="A"`. **Verificação:** Suite automatizada de isolamento multi-tenant executada antes de concluir a entrega.
5. **[RAG-05] Escopo Proibido de RAG:** Nunca usar RAG para fragmentar a leitura inicial do currículo (`AG-01`) nem para recuperar guardrails de segurança/layout (`.agents/rules/00-contrato-core-ats.md`). **Verificação:** Auditoria do fluxo confirmando extração integral em `TL-01`.
