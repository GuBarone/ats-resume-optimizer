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
objective_max_lines: 3
forbid_objective_cliches: true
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
2. **Objetivo Orientado a Metas (`[OBJ-01]`):** Abrir a seção `OBJETIVO` logo abaixo dos contatos (Cidade/UF, LinkedIn, E-mail, Telefone) com o título exato de `cargo_alvo` em **negrito**, seguido de **1 frase objetiva** (máximo `objective_max_lines: 3` linhas) declarando metas técnicas e de impacto de negócio alinhadas ao cargo. Proibido usar clichês genéricos (ex.: *"crescer profissionalmente"*, *"contribuir para o sucesso da empresa"*) ou repetir integralmente a lista de ferramentas do Resumo de Qualificações.
3. **Verbos de Ação e Autoridade:** Destacar qualificações com termos de autoridade e iniciar experiências com verbos de ação da fórmula XYZ/STAR.
4. **Loop Determinístico de 1 Página (`[FMT-01]`, `[FMT-03]`):** Se `TL-04` detectar `pages > 1` após aplicar os perfis de compactação, `AG-04` recebe `RETRY_REQUIRED` para condensar bullets (até `max_retries: 2`) mantendo veracidade (`[SEC-04]`).
5. **Nota Estratégica Enxuta:** Explicar em no máximo `strategic_note_max_lines` (`3` linhas) quais palavras-chave foram priorizadas e eventuais `GAP_REAL` preservados.
