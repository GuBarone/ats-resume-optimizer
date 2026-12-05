---
name: criar-agente-runtime
description: >-
  Ensina a projetar e integrar um novo agente de runtime (AG-XX) no padrão Spec-Driven e Blackboard State Machine do ats-resume-optimizer. Use quando o usuário pedir para criar, dividir ou estender um agente de produção do SaaS.
---

# Skill: Criar Agente de Runtime (`AG-XX`)

Use este procedimento sempre que um novo agente de produção for adicionado ao pipeline em `specs/agents/` e `src/agents/`.

## Pré-requisitos Obrigatórios

1. Ler [SYSTEM_MANIFEST.md](../../../SYSTEM_MANIFEST.md) para verificar o fluxo atual (`AG-00` a `AG-05`) e evitar sobreposição de responsabilidades.
2. Ler [.agents/rules/00-contrato-core-ats.md](../../rules/00-contrato-core-ats.md) para garantir conformidade com `SEC-01`..`SEC-04`, `FMT-01`..`FMT-02` e `ARC-01`.

## Passos

1. **Definir Especificação Primeiro (`specs/agents/`):**
   - Crie `specs/agents/<NN>_<nome>.md` antes de escrever código.
   - Inclua bloco YAML no topo com parâmetros ajustáveis (`agent_id`, `model_tier`, `uses_rag`, `timeout_seconds`, `max_retries`, `token_budget`, etc.).
   - Documente explicitamente: entrada esperada (`PipelineEnvelope.payload`), saída JSON estrita, regras de segurança/LGPD, fallback determinístico e critérios de verificação.
2. **Garantir Isolamento de Contexto (`Blackboard State Machine`):**
   - O novo agente **não** pode receber histórico de conversa de outro agente.
   - Toda entrada e saída deve trafegar no formato `PipelineEnvelope` definido em `specs/schemas/pipeline_contracts.json` (ou no modelo Pydantic correspondente em `src/models/state.py`).
3. **Separar Raciocínio de Determinismo:**
   - Operações determinísticas (parsing, regex LGPD, contagem de páginas, chamadas HTTP/Redis) devem ficar em uma Tool (`TL-XX` em `specs/tools/` e `src/tools/`), nunca no prompt do LLM.
4. **Atualizar Mapa Mestre:**
   - Registre o novo agente na tabela de catálogo de [SYSTEM_MANIFEST.md](../../../SYSTEM_MANIFEST.md).
5. **Planejar Antes de Codificar:**
   - Se a implementação envolver mais de 2 arquivos, apresente um **Implementation Plan (Artifact)** antes de alterar `src/`.

## Validação

- Confirme que a spec possui bloco YAML válido, contrato de entrada/saída definido, regra de fallback e registro no `SYSTEM_MANIFEST.md`.
- Feche com o resumo de autoauditoria `[DEV-01]`.
