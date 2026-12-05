---
tool_id: "TL-05"
name: "temp_vault"
owner_agent: "AG-05"
deterministic: true
storage_backends:
  - "redis_stack"
  - "s3_lifecycle"
default_ttl_hours: 24
max_ttl_hours: 72
presigned_url_expiry_minutes: 30
include_extension_autofill_payload: true
---

# Spec: `TL-05` — `temp_vault`

## Papel Determinístico (Nunca Delegar ao LLM)

Armazenar temporariamente os artefatos validados (`.docx`, resumo estratégico e payload estruturado de candidatura) com expiração automática LGPD (`TTL <= 72h`) em Redis Stack e/ou S3 com *Lifecycle Policy*, gerando links temporários de download para o Dashboard Vue.js e payloads estruturados para a Extensão Chrome Manifest V3.

## Pipeline Interno da Tool

1. **Persistência Efêmera (`[SEC-03]`):** Gravar o arquivo `.docx` e metadados JSON vinculados a `session_id` aplicando obrigatoriamente `TTL` entre `default_ttl_hours` (`24h`) e `max_ttl_hours` (`72h`).
2. **Entrega Segura:** Emitir URL assinada com validade curta (`presigned_url_expiry_minutes: 30`) sem expor caminhos internos do servidor.
3. **Payload para Candidatura Assistida:** Gerar JSON estruturado compatível com preenchimento assistido (Gupy/Indeed/LinkedIn), mantendo controle humano para submissão, CAPTCHA e 2FA.

## Critérios de Verificação

- Toda chave/objeto criado possui política de expiração ativa (`<= 72h`).
- Tentativa de acesso após expiração ou com `session_id` divergente retorna erro de autorização/não encontrado.
