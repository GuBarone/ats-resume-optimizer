from __future__ import annotations
from pathlib import Path
from src.models.state import ATSWorkflowState, WorkflowStage
from src.tools.pdf_reader import extract_text_from_file
from src.tools.security_guard import sanitize_filename_component, sanitize_untrusted_text
from src.tools.docx_exporter import export_ats_docx
from src.agents.specialists import AgenteLeitor, AgentePesquisador, AgenteRedator

DEFAULT_QUESTIONNAIRE = [
    "1. Qual é o título exato da vaga ou cargo alvo desejado? (Nunca deduzimos a vaga sem sua confirmação)",
    "2. Quais são suas principais experiências profissionais (empresas, cargos, períodos e resultados alcançados)?",
    "3. Quais ferramentas, linguagens e tecnologias você utiliza no dia a dia?",
    "4. Qual é a sua formação acadêmica e o seu nível de fluência em idiomas?",
]


class ATSOrchestrator:
    """
    Orquestrador Central (LLM Roteador) do ATS Resume Optimizer.
    Garante:
    - Verificação mandatória do cargo alvo (Nunca deduz a vaga)
    - Modo Questionário enxuto quando faltam dados essenciais
    - Sanitização contra Prompt Injection, Context Escape e remoção de dados sensíveis LGPD
    - Filtragem de modelos e controle de gasto de tokens (TokenBudgetLedger)
    - Exportação automática e obrigatória em `.docx` (padrão ATS linear)
    """

    def __init__(self) -> None:
        self.leitor = AgenteLeitor()
        self.pesquisador = AgentePesquisador()
        self.redator = AgenteRedator()

    def execute(self, state: ATSWorkflowState) -> ATSWorkflowState:
        try:
            # Regra 1 (SKILL.md): Verificação Mandatória da Vaga Alvo (Nunca deduzir)
            if not state.target_role or not state.target_role.strip():
                state.stage = WorkflowStage.NEEDS_CLARIFICATION
                state.questionnaire_questions = [DEFAULT_QUESTIONNAIRE[0]]
                return state

            # Regra 3 e 4 (SKILL.md): Integração de Memória + Modo Questionário se faltarem dados
            if not state.resume_path and not state.raw_resume_text.strip() and not state.user_memory_context.strip():
                state.stage = WorkflowStage.NEEDS_CLARIFICATION
                state.questionnaire_questions = DEFAULT_QUESTIONNAIRE[1:]
                return state

            # Transição 1: IDLE -> EXTRACTING_RESUME (com Guardrails LGPD + Anti-Injection)
            state.stage = WorkflowStage.EXTRACTING_RESUME
            if state.resume_path:
                clean_text, warnings = extract_text_from_file(state.resume_path)
            else:
                clean_text, warnings = sanitize_untrusted_text(
                    state.raw_resume_text, source_label="raw_resume_input", max_chars=10000
                )

            if state.user_memory_context.strip():
                clean_mem, mem_warnings = sanitize_untrusted_text(
                    state.user_memory_context, source_label="user_memory", max_chars=3000
                )
                warnings.extend(mem_warnings)
                clean_text = f"{clean_text}\n\n[MEMORIA_PERFIL_USUARIO]\n{clean_mem}".strip()

            state.raw_resume_text = clean_text
            state.security_audit_log.extend(warnings)
            state.candidate_profile = self.leitor.run(clean_text, warnings, state.token_ledger)

            if not state.candidate_profile.dados_suficientes:
                state.stage = WorkflowStage.NEEDS_CLARIFICATION
                state.questionnaire_questions = DEFAULT_QUESTIONNAIRE[1:]
                return state

            # Transição 2: EXTRACTING_RESUME -> RESEARCHING_MARKET (LinkedIn + Web Search seguro)
            state.stage = WorkflowStage.RESEARCHING_MARKET
            market_intel, web_warnings = self.pesquisador.run(state.target_role, state.token_ledger)
            state.market_intel = market_intel
            state.security_audit_log.extend(web_warnings)

            # Transição 3: RESEARCHING_MARKET -> FORMATTING_ATS
            state.stage = WorkflowStage.FORMATTING_ATS
            state.final_output = self.redator.run(
                state.candidate_profile, state.market_intel, state.token_ledger
            )

            # Transição 4: FORMATTING_ATS -> EXPORTING_DOCX (Obrigatório conforme SKILL.md)
            state.stage = WorkflowStage.EXPORTING_DOCX
            safe_role_slug = sanitize_filename_component(state.target_role)
            docx_target = state.output_docx_path or str(
                Path("output") / f"Curriculo_ATS_{safe_role_slug}.docx"
            )
            state.output_docx_path = export_ats_docx(
                candidate=state.candidate_profile,
                ats_output=state.final_output,
                target_role=state.target_role,
                output_path=docx_target,
            )

            # Transição 5: EXPORTING_DOCX -> COMPLETED
            state.stage = WorkflowStage.COMPLETED
            return state

        except Exception as exc:
            state.stage = WorkflowStage.FAILED
            state.error_message = str(exc)
            return state
