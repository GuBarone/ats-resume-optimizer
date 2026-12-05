---
agent_id: "AG-05"
name: "Cofre Temporário & Envio"
engine: "Determinístico"
uses_rag: false
depends_on_tool: "TL-05"
default_ttl_hours: 24
max_ttl_hours: 72
human_in_the_loop_required: true
---

# Spec: `AG-05` — Agente Cofre Temporário & Envio

## Responsabilidade

Receber os artefatos validados (`ValidatedDocxArtifact`), persistir temporariamente com expiração LGPD obrigatória via `TL-05` (`temp_vault`) e disponibilizar o kit de candidatura (download `.docx` + payload estruturado para Dashboard Vue.js / Extensão Chrome Manifest V3).

## Entradas e Saídas

- **Entrada:** `ValidatedDocxArtifact` (1 página validada por `TL-04`) + `SessionSummary`.
- **Saída:** `DownloadKit` / `AutofillPayload` com URLs temporárias assinadas e metadados de expiração (`expires_at`).

## Regras Operacionais

1. **Expiração Automática Obrigatória (`[SEC-03]`):** Todo artefato e dado de sessão armazenado deve ter `TTL` entre `default_ttl_hours` (`24h`) e `max_ttl_hours` (`72h`).
2. **Zero Armazenamento Permanente de PII:** Não gravar currículos ou dados pessoais em bancos relacionais ou buckets sem *lifecycle policy* de expiração automática.
3. **Candidatura Assistida com Controle Humano:** O payload de preenchimento para Extensão Chrome apenas auxilia o preenchimento de campos (Gupy/Indeed/LinkedIn); submissão final, CAPTCHAs e 2FA permanecem estritamente sob controle do usuário.
