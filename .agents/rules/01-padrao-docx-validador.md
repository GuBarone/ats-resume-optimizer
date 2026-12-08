---
trigger: glob
globs: "**/backend/AtsResumeOptimizer.Api/Tools/Docx*, **/specs/tools/tool_docx_validator.md, **/specs/agents/04_redator_ats.md"
description: "Regras de layout ATS linear, perfis de compactação e validação determinística de 1 página via LibreOffice Headless + pypdf."
---

# Padrões Obrigatórios do Exportador e Validador DOCX (`TL-04`)

1. **[FMT-03] Validação Real de Renderização:** Nunca assumir que o documento cabe em 1 página apenas contando linhas ou caracteres no Markdown. Todo `.docx` gerado deve passar por renderização em PDF via LibreOffice Headless e contagem de páginas com `pypdf`.
2. **[FMT-04] Perfis Determinísticos de Compactação:** Caso a prova em PDF exceda 1 página, aplicar progressivamente os perfis de compactação definidos no YAML de `specs/tools/tool_docx_validator.md` (ajuste controlado de margens, espaçamento entre parágrafos e fonte dentro dos limites legíveis `10pt–11.5pt`) e executar no máximo `max_retries` ciclos de condensação com `AG-04`.
3. **[FMT-05] Restrição Tipográfica Estrita:** Utilizar exclusivamente fontes padrão ATS (`Calibri` ou `Arial`), cor preta (`#000000`) sobre fundo branco, sem tabelas, colunas duplas, cabeçalhos/rodapés com contatos essenciais, caixas de texto ou elementos gráficos.
4. **[FMT-06] Fallback Nativo OpenXML:** Em ambientes com bloqueio de arquivo no Windows ou falha de biblioteca de alto nível, preservar o fallback determinístico OpenXML sem violar o layout linear.
