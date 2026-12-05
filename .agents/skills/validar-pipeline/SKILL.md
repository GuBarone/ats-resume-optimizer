---
name: validar-pipeline
description: >-
  Executa e verifica a bateria de validação do pipeline: testes unitários, conformidade LGPD/Anti-Injection, isolamento de sessão RAG e prova determinística de página única DOCX. Use quando o usuário invocar /validar-pipeline.
---

# Skill (`/validar-pipeline`): Validação Completa do Pipeline

Quando o usuário acionar `/validar-pipeline`:

1. **Verificar Ambiente e Dependências:**
   - Confirme o ambiente Python gerenciado via `uv` e a disponibilidade dos serviços necessários conforme o escopo atual (ex.: `pytest`, LibreOffice Headless, Redis Stack se a camada RAG já estiver implementada).
2. **Executar Suite de Testes:**
   - Rode os testes existentes em `tests/` (ex.: `uv run pytest`).
   - Quando implementados, execute também os testes de:
     - **Segurança/LGPD (`SEC-01`, `SEC-02`):** neutralização de *Prompt Injection* e remoção de PII.
     - **Isolamento RAG (`RAG-01`, `RAG-04`):** prova de que `session_id="B"` recebe zero resultados de `session_id="A"`.
     - **Prova Real de 1 Página (`FMT-01`):** conversão do `.docx` gerado via LibreOffice Headless e verificação `pages == 1` via `pypdf`.
3. **Emitir Relatório Estruturado (`DEV-01` & `DEV-02`):**
   - Liste o comando exato executado, quantidade de testes aprovados/falhos ou ignorados e feche com a matriz de conformidade `[FMT-01]`, `[SEC-01]`, `[SEC-02]`, `[RAG-01]`, `[ARC-01]`.
