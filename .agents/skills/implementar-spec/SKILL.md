---
name: implementar-spec
description: >-
  Lê uma especificação em specs/, gera um Implementation Plan Artifact para revisão do usuário e só então orienta a implementação em src/ seguindo as regras de .agents/rules/. Use quando o usuário invocar /implementar-spec.
---

# Skill (`/implementar-spec`): Fluxo Spec-Driven para Implementação

Quando o usuário acionar `/implementar-spec` indicando um agente (`AG-XX`), ferramenta (`TL-XX`) ou sprint:

1. **Carregar Fonte Única da Verdade:**
   - Leia [SYSTEM_MANIFEST.md](../../../SYSTEM_MANIFEST.md).
   - Leia a spec alvo em `specs/agents/*.md` ou `specs/tools/*.md`, extraindo todos os parâmetros do bloco YAML (`ARC-01`).
   - Leia as regras aplicáveis em `.agents/rules/`.
2. **Gerar Implementation Plan (Artifact) Obrigatório:**
   - Liste os arquivos a serem criados ou modificados em `src/` e `tests/`.
   - Detalhe os contratos de entrada/saída (`PipelineEnvelope`), fallbacks obrigatórios e parâmetros lidos da spec.
   - Defina os critérios objetivos de aceite e testes automatizados (incluindo prova de 1 página, remoção LGPD e isolamento `@session_id` quando aplicável).
3. **Aguardar Aprovação Antes de Codificar:**
   - Nunca altere código de produção antes que o usuário aprove o plano quando a mudança impactar mais de 2 arquivos ou introduzir nova feature.
4. **Implementar e Auditar (`DEV-01`):**
   - Após aprovação, implemente lendo os parâmetros dinamicamente da spec, execute os testes e feche com o resumo estruturado e os IDs verificados.
