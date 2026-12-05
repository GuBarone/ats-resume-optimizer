---
agent_id: "AG-04"
name: "Redator & Exportador"
engine: "Gemini Pro"
uses_rag: true
rag_indices:
  - "idx:global_ats"
depends_on_tool: "TL-04"
max_retries: 2
target_pages: 1
strategic_note_max_lines: 3
allowed_fonts:
  - "Calibri"
  - "Arial"
---

# Spec: `AG-04` — Agente Redator & Exportador

## Responsabilidade

Redigir o currículo linear otimizado para ATS a partir do `AdaptationPlanJSON` e das referências de copywriting/parsers recuperadas de `idx:global_ats`, e coordenar a geração e validação determinística do `.docx` via `TL-04` (`docx_validator`).

## Entradas e Saídas

- **Entrada:** `AdaptationPlanJSON` + trechos de copywriting/ATS de `idx:global_ats` (`verbos_acao_xyz`, regras do parser alvo).
- **Saída:** `PipelineEnvelope` contendo `ValidatedDocxArtifact` (Markdown ATS linear, nota estratégica de no máximo 3 linhas, score estimado, caminho/artefato `.docx` validado com **1 página exata** e prova de contagem de páginas).

## Regras Operacionais

1. **Layout ATS Linear (`[FMT-02]`):** Sem tabelas, colunas, caixas de texto, ícones, gráficos ou cores; apenas `Calibri`/`Arial` preto sobre branco.
2. **Objetivo e Autoridade:** Inserir o título exato de `cargo_alvo` logo abaixo dos contatos (Cidade/UF, LinkedIn, E-mail, Telefone) e iniciar experiências com verbos de ação da fórmula XYZ/STAR.
3. **Loop Determinístico de 1 Página (`[FMT-01]`, `[FMT-03]`):** Se `TL-04` detectar `pages > 1` após aplicar os perfis de compactação, `AG-04` recebe `RETRY_REQUIRED` para condensar bullets (até `max_retries: 2`) mantendo veracidade (`[SEC-04]`).
4. **Nota Estratégica Enxuta:** Explicar em no máximo `strategic_note_max_lines` (`3` linhas) quais palavras-chave foram priorizadas e eventuais `GAP_REAL` preservados.
