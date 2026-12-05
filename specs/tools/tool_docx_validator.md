---
tool_id: "TL-04"
name: "docx_validator"
owner_agent: "AG-04"
deterministic: true
target_pages: 1
max_retries: 2
allowed_fonts:
  - "Calibri"
  - "Arial"
forbid_tables: true
forbid_columns: true
forbid_textboxes: true
forbid_colors: true
pdf_renderer: "libreoffice_headless"
page_counter: "pypdf"
compaction_profiles:
  - name: "standard"
    font_size_pt: 11.0
    margin_cm: 1.8
    line_spacing: 1.15
    paragraph_space_after_pt: 4
  - name: "compact"
    font_size_pt: 10.5
    margin_cm: 1.5
    line_spacing: 1.08
    paragraph_space_after_pt: 3
  - name: "ultra_compact"
    font_size_pt: 10.0
    margin_cm: 1.25
    line_spacing: 1.02
    paragraph_space_after_pt: 2
---

# Spec: `TL-04` — `docx_validator`

## Papel Determinístico (Nunca Delegar ao LLM)

Renderizar o `.docx` linear ATS (com fallback nativo OpenXML se necessário), aplicar progressivamente os 3 perfis de compactação (`standard`, `compact`, `ultra_compact`) e provar de forma determinística via **LibreOffice Headless + `pypdf`** que o documento final possui exatamente **1 página**.

## Pipeline Interno da Tool

1. **Verificação Estrutural ATS (`[FMT-02]`, `[FMT-05]`):** Garantir ausência de tabelas (`<w:tbl>`), múltiplas colunas, caixas de texto e cores fora do preto/branco, restringindo fonte a `Calibri`/`Arial`.
2. **Ciclo de Compactação Determinística (`[FMT-04]`):** Gerar `.docx` com `standard`; se `pages > 1` na prova PDF, tentar `compact` e depois `ultra_compact`.
3. **Prova Real em PDF (`[FMT-01]`, `[FMT-03]`):** Converter via LibreOffice Headless para PDF temporário e validar `len(PdfReader(...).pages) == 1`.
4. **Sinalização de Condensação:** Se mesmo em `ultra_compact` resultar em `pages > 1`, retornar `status = RETRY_REQUIRED` para `AG-04` condensar o conteúdo (máximo `max_retries: 2`).

## Critérios de Verificação

- Currículo propositalmente extenso gera saída `.docx` cujo PDF convertido no LibreOffice possui exatamente `1` página.
- Inspeção XML confirma layout estritamente linear sem tabelas ou caixas de texto.
