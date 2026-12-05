---
name: auditar-conformidade
description: >-
  Executa auditoria completa de conformidade LGPD, Anti-Prompt Injection, layout ATS de 1 página, isolamento RAG e aderência Config-as-Markdown. Use quando o usuário pedir revisão, auditoria ou verificação de qualidade no repositório.
---

# Skill: Auditar Conformidade (`ats-resume-optimizer`)

Execute este checklist ao auditar alterações, specs ou código do projeto.

## Checklist de Auditoria

1. **Formatação ATS (`FMT-01`, `FMT-02`):**
   - O exportador/validador garante **estritamente 1 página** via LibreOffice Headless + `pypdf` (não apenas heurística de caracteres)?
   - O layout é estritamente linear, sem tabelas, colunas, caixas de texto, ícones ou cores, usando apenas `Arial`/`Calibri` preto sobre branco?
2. **Segurança e Privacidade (`SEC-01`, `SEC-02`, `SEC-03`, `SEC-04`):**
   - Textos de currículo e descrições de vaga são tratados como dado não confiável e isolados em delimitadores explícitos (`<RAW_RESUME>`, `<MARKET_DATA>`)?
   - Dados sensíveis (CPF, RG, CNH, CEP, endereço completo, data de nascimento, estado civil) são removidos antes de qualquer indexação RAG ou chamada a LLM?
   - Toda persistência em Redis/Storage aplica `TTL <= 72h`?
   - Ausência de requisitos do candidato é registrada apenas em `warnings` como `GAP_REAL`, sem alucinação de skills?
3. **Camada RAG (`RAG-01`..`RAG-05`):**
   - Consultas ao `idx:session_vault` exigem `@session_id:{session_id}` e lançam `SecurityError` quando ausente?
   - Há teste automatizado comprovando isolamento entre `session_id="A"` e `session_id="B"`?
   - A leitura inicial (`AG-01`) e os guardrails continuam fora do RAG?
4. **Arquitetura Spec-Driven (`ARC-01`):**
   - Limites, TTLs, `min_match_score`, `hybrid_alpha` e perfis de compactação estão externalizados no YAML das specs em `specs/` e não *hardcoded* em `src/`?

## Formato de Saída

Apresente os achados classificados por severidade e conclua com o status de autoauditoria `[DEV-01]`:
- `[FMT-01: OK | FALHA]` `[FMT-02: OK | FALHA]` `[SEC-01: OK | FALHA]` `[SEC-02: OK | FALHA]` `[SEC-03: OK | FALHA]` `[SEC-04: OK | FALHA]` `[RAG-01: OK | N/A | FALHA]` `[ARC-01: OK | FALHA]`
