---
name: adicionar-regra
description: >-
  Adiciona uma nova regra de negócio, restrição de segurança ou especificação técnica de forma modular e versionada no projeto. Use quando o usuário invocar /adicionar-regra ou pedir para registrar uma nova regra ou ideia.
---

# Skill (`/adicionar-regra`): Registrar Nova Regra de Negócio

Quando o usuário acionar `/adicionar-regra` com uma nova ideia ou restrição:

1. **Classificar o Domínio:**
   Identifique a qual domínio a regra pertence:
   - `FMT` — Formatação e validação `.docx`/ATS
   - `SEC` — Segurança, Anti-Injection e LGPD
   - `RAG` — Busca híbrida, embeddings e isolamento Redis
   - `JOB` — Coleta de vagas, deduplicação e filtros temporais
   - `STO` — Armazenamento temporário, cofre TTL e envio
   - `ARC` — Arquitetura, contratos JSON e Config-as-Markdown
   - `DEV` — Padrões de desenvolvimento e entrega
2. **Definir o Próximo ID Único:**
   Leia os arquivos em `.agents/rules/` e `specs/` para evitar duplicação de IDs e localizar o próximo número sequencial do domínio.
3. **Redigir no Padrão Verificável:**
   Estruture a nova regra obrigatoriamente como:
   `- **[DOM-XX] Título Curto:** Condição ➔ Ação obrigatória. **Verificação:** Como testar automaticamente.`
4. **Atualizar o Local Certo:**
   - Se for regra transversal/crítica ➔ inserir em `.agents/rules/00-contrato-core-ats.md`.
   - Se for regra específica de módulo ➔ inserir no arquivo `.agents/rules/` correspondente com ativação `glob`.
   - Se envolver parâmetro ajustável (ex.: número de dias, limiar de score, TTL) ➔ atualizar também o bloco YAML do respectivo arquivo em `specs/agents/` ou `specs/tools/`.
5. **Gerar Resumo de Auditoria:**
   Mostrar ao usuário exatamente qual arquivo foi alterado, o novo ID criado, o mapa mental da regra no sistema e se algum componente em `src/` ficou fora de conformidade com a nova regra.
