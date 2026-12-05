---
doc_id: "workday_parser_v1"
index: "idx:global_ats"
parser: "Workday"
region: "Global"
---

# Guia de Parser ATS: Workday

## Como o Parser do Workday Indexa Candidatos

- O Workday extrai blocos sequenciais de experiência associando **Cargo**, **Empresa**, **Localidade** e **Período** em linhas adjacentes.
- Quebras visuais em múltiplas colunas ou tabelas frequentemente invertem a ordem de leitura e separam o cargo da empresa correspondente.

## Padrão Recomendado de Bloco de Experiência

```text
Cargo Exato | Nome da Empresa — Cidade/UF (ou Remoto)
MM/AAAA – MM/AAAA
- Verbo de ação + contexto técnico + impacto mensurável.
```

## Recomendações de Compatibilidade

- Usar `.docx` simples sem seções aninhadas ou caracteres decorativos como marcadores especiais.
- Manter nomes de tecnologias e siglas em formato padrão de mercado (ex.: `Kubernetes (K8s)`, `CI/CD`, `REST API`) para cobrir tanto busca exata quanto extração por taxonomia.
