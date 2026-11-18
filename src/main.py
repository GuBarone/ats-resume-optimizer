from __future__ import annotations
import argparse
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

from src.models.state import ATSWorkflowState, WorkflowStage
from src.agents.orchestrator import ATSOrchestrator


def main() -> None:
    parser = argparse.ArgumentParser(
        description="ATS Resume Optimizer — Execução de Skills em Cadeia (Leitor -> Pesquisador -> Redator -> DOCX)"
    )
    parser.add_argument("--role", required=False, default="", help="Cargo alvo exato para otimização ATS")
    parser.add_argument("--file", required=False, help="Caminho para o currículo (PDF/DOCX/TXT/MD)")
    parser.add_argument("--text", required=False, default="", help="Texto bruto do currículo ou respostas do questionário")
    parser.add_argument("--interactive", action="store_true", help="Preenche perguntas faltantes no terminal caso necessário")
    args = parser.parse_args()

    orchestrator = ATSOrchestrator()
    state = ATSWorkflowState(
        target_role=args.role,
        resume_path=args.file,
        raw_resume_text=args.text or "",
    )
    result = orchestrator.execute(state)

    # Se estiver em modo interativo e faltar vaga ou currículo, coleta as respostas e encadeia automaticamente
    if result.stage == WorkflowStage.NEEDS_CLARIFICATION and args.interactive and sys.stdin.isatty():
        if not state.target_role.strip():
            state.target_role = input(f"{result.questionnaire_questions[0]}\n> ").strip()
            result = orchestrator.execute(state)
        if result.stage == WorkflowStage.NEEDS_CLARIFICATION:
            answers = []
            for q in result.questionnaire_questions:
                ans = input(f"{q}\n> ").strip()
                if ans:
                    answers.append(ans)
            state.raw_resume_text = "\n".join(answers)
            result = orchestrator.execute(state)

    print(result.model_dump_json(indent=2))
    if result.error_message:
        sys.exit(1)


if __name__ == "__main__":
    main()
