from __future__ import annotations
from enum import Enum
from typing import List, Optional
from pydantic import BaseModel, Field


class WorkflowStage(str, Enum):
    IDLE = "IDLE"
    NEEDS_CLARIFICATION = "NEEDS_CLARIFICATION"
    EXTRACTING_RESUME = "EXTRACTING_RESUME"
    RESEARCHING_MARKET = "RESEARCHING_MARKET"
    FORMATTING_ATS = "FORMATTING_ATS"
    EXPORTING_DOCX = "EXPORTING_DOCX"
    COMPLETED = "COMPLETED"
    FAILED = "FAILED"


class TokenUsageStep(BaseModel):
    agent_name: str
    model_used: str
    prompt_tokens: int = 0
    completion_tokens: int = 0
    total_tokens: int = 0
    fallback_triggered: bool = False


class TokenBudgetLedger(BaseModel):
    max_budget_tokens: int = 12000
    total_prompt_tokens: int = 0
    total_completion_tokens: int = 0
    total_tokens_spent: int = 0
    steps: List[TokenUsageStep] = Field(default_factory=list)

    @property
    def remaining_tokens(self) -> int:
        return max(0, self.max_budget_tokens - self.total_tokens_spent)

    def record(self, step: TokenUsageStep) -> None:
        self.steps.append(step)
        self.total_prompt_tokens += step.prompt_tokens
        self.total_completion_tokens += step.completion_tokens
        self.total_tokens_spent += step.total_tokens


class ExperienceItem(BaseModel):
    empresa: str
    cargo: str
    periodo: str
    conquistas: List[str] = Field(default_factory=list)


class EducationItem(BaseModel):
    instituicao: str
    curso: str
    periodo: str


class CandidateProfileOutput(BaseModel):
    nome: str
    contato: List[str] = Field(default_factory=list)
    resumo_atual: str = ""
    hard_skills: List[str] = Field(default_factory=list)
    experiencias: List[ExperienceItem] = Field(default_factory=list)
    formacao: List[EducationItem] = Field(default_factory=list)
    idiomas: List[str] = Field(default_factory=list)
    alertas_seguranca: List[str] = Field(default_factory=list)
    dados_suficientes: bool = True


class MarketIntelligenceOutput(BaseModel):
    cargo_alvo: str
    top_5_keywords_linkedin: List[str] = Field(default_factory=list)
    hard_skills_obrigatorias: List[str] = Field(default_factory=list)
    hard_skills_diferenciais: List[str] = Field(default_factory=list)
    verbos_acao_recomendados: List[str] = Field(default_factory=list)
    fontes_consultadas: List[str] = Field(default_factory=list)


class ATSFormattedResumeOutput(BaseModel):
    curriculo_markdown_ats: str
    nota_estrategica_keywords: str
    keywords_incorporadas: List[str] = Field(default_factory=list)
    missing_keywords: List[str] = Field(default_factory=list)
    score_aderencia_estimado: int = Field(ge=0, le=100)


class ATSWorkflowState(BaseModel):
    """Memória compartilhada e estado de transição entre o Orquestrador e os Especialistas."""
    target_role: str = ""
    resume_path: Optional[str] = None
    raw_resume_text: str = ""
    user_memory_context: str = ""
    output_docx_path: Optional[str] = None
    stage: WorkflowStage = WorkflowStage.IDLE
    questionnaire_questions: List[str] = Field(default_factory=list)
    security_audit_log: List[str] = Field(default_factory=list)
    token_ledger: TokenBudgetLedger = Field(default_factory=TokenBudgetLedger)
    candidate_profile: Optional[CandidateProfileOutput] = None
    market_intel: Optional[MarketIntelligenceOutput] = None
    final_output: Optional[ATSFormattedResumeOutput] = None
    error_message: Optional[str] = None
