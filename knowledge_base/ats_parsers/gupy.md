---
doc_id: "gupy_parser_v2"
index: "idx:global_ats"
parser: "Gupy"
region: "BR"
---

# Guia de Parser ATS: Gupy

## Como o Parser da Gupy Lê Currículos

- Prioriza **correspondência lexical exata** de termos técnicos da descrição da vaga (ex.: `ASP.NET Core 8`, `SQL Server`, `Python`, `FastAPI`, `Docker`) combinada com sinônimos de cargo e habilidades.
- Seções com títulos padronizados aumentam a taxa de extração correta de campos no perfil do candidato:
  - `Objetivo`
  - `Resumo Profissional` (ou `Resumo de Qualificações`)
  - `Experiência Profissional`
  - `Formação Acadêmica`
  - `Habilidades Técnicas` (ou `Competências`)
  - `Idiomas`

## Restrições Críticas de Layout

- **Evitar:** tabelas, colunas duplas, caixas de texto, ícones gráficos, barras de proficiência e cabeçalhos/rodapés com telefone ou e-mail.
- **Preferir:** arquivo `.docx` linear, fluxo vertical único de cima para baixo, datas padronizadas (`MM/AAAA – MM/AAAA` ou `MM/AAAA – Atual`) e fonte `Calibri` ou `Arial`.

## Boas Práticas de Otimização

- Inserir o **título exato da vaga** em `Objetivo` logo abaixo dos contatos.
- Repetir organicamente as principais palavras-chave tanto no `Resumo Profissional` quanto nos bullets de `Experiência Profissional` e na seção de `Habilidades Técnicas`.
