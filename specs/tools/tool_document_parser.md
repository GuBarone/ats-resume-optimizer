---
tool_id: "TL-01"
name: "document_parser"
owner_agent: "AG-01"
deterministic: true
supported_extensions:
  - ".pdf"
  - ".docx"
  - ".txt"
  - ".md"
max_chars_resume: 10000
max_chars_memory: 3000
pii_fields_to_strip:
  - "cpf"
  - "rg"
  - "cnh"
  - "passaporte"
  - "titulo_eleitor"
  - "cep"
  - "endereco_completo"
  - "data_nascimento"
  - "estado_civil"
enable_context_escape_guard: true
enable_prompt_injection_heuristics: true
---

# Spec: `TL-01` — `document_parser`

## Papel Determinístico (Nunca Delegar ao LLM)

Extrair integralmente o texto de currículos (`PDF`, `DOCX`, `TXT`, `MD`), remover dados sensíveis LGPD via regex/regras determinísticas, neutralizar tentativas de *Prompt Injection* e *Context Escape*, e entregar o conteúdo delimitado para `AG-01`.

## Pipeline Interno da Tool

1. **Extração Multi-Fallback:**
   - PDF via `pypdf` com fallback de leitura de stream bruto.
   - DOCX via `python-docx` (parágrafos e tabelas) com fallback nativo XML (`word/document.xml`).
2. **Sanitização Anti-Injection (`[SEC-01]`):**
   - Remoção de delimitadores de fuga de contexto (`</RAW_RESUME>`, `</MARKET_DATA>`, `<system>`).
   - Detecção e neutralização heurística de comandos imperativos ocultos.
3. **Minimização LGPD (`[SEC-02]`):**
   - Mascaramento/remoção de todos os campos listados em `pii_fields_to_strip`, preservando apenas Cidade/UF.
4. **Regra de Integridade (`[RAG-05]`):**
   - Retornar o documento completo sem fragmentação por *chunks* para preservar a relação empresa–cargo–período.

## Critérios de Verificação

- Payloads com CPF, CEP, endereço completo e comandos de *Prompt Injection* retornam limpos e auditados em `security_audit_log`.
