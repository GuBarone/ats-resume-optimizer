---
trigger: glob
globs: "**/backend/AtsResumeOptimizer.Api/Tools/Job*, **/specs/tools/tool_job_aggregator.md, **/specs/agents/02_cacador_vagas.md"
description: "Regras de coleta de vagas, deduplicação, janela temporal de 30 dias e defesa contra Indirect Prompt Injection."
---

# Padrões Obrigatórios de Coleta e Tratamento de Vagas (`TL-02`)

1. **[JOB-01] Janela Temporal Máxima:** Descartar automaticamente qualquer vaga publicada há mais de `max_job_age_days` (padrão: `30` dias, lido de `specs/tools/tool_job_aggregator.md`). **Verificação:** Teste unitário com vagas de 29 e 31 dias.
2. **[JOB-02] Deduplicação Determinística:** Normalizar URL, empresa e título do cargo para eliminar duplicatas entre múltiplas fontes (JSearch, SerpAPI, Gupy, fallback web) antes da indexação vetorial. **Verificação:** Teste garantindo contagem única para vagas repetidas entre provedores.
3. **[JOB-03] Defesa contra Indirect Prompt Injection:** Tratar toda descrição de vaga coletada externamente como dado bruto não confiável, aplicando sanitização e isolamento em `<MARKET_DATA>` antes de enviar a qualquer LLM. **Verificação:** Teste com descrição de vaga contendo instruções maliciosas embutidas.
4. **[JOB-04] Cadeia de Failover de Provedores:** Manter cadeia explícita de fallback entre provedores configurados até baseline offline sem interromper o pipeline com exceção não tratada. **Verificação:** Teste simulando timeout/erro 429 no provedor primário.
