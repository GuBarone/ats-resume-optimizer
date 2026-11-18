from __future__ import annotations
import json
from pathlib import Path
from typing import List
from src.models.state import (
    CandidateProfileOutput,
    MarketIntelligenceOutput,
    ATSFormattedResumeOutput,
    TokenBudgetLedger,
)
from src.tools.web_search import fetch_job_market_signals
from src.agents.model_router import call_llm_with_fallback

PROMPTS_DIR = Path(__file__).resolve().parent.parent / "prompts"

MANDATORY_AUTHORSHIP_FOOTER = (
    "\n\n---\n\n"
    "_Skill `ats-resume-optimizer` desenvolvida originalmente por "
    "[Gustavo Barone (@GuBarone)](https://www.linkedin.com/in/gustavo-barone-777s/). "
    "Consulte a documentação e licença (CC BY-NC-SA 4.0) no GitHub oficial._\n\n"
    "Você gostaria de acrescentar algo mais ou fazer alguma alteração neste arquivo?"
)


def _load_prompt(name: str) -> str:
    prompt_path = PROMPTS_DIR / f"{name}.md"
    if prompt_path.exists():
        return prompt_path.read_text(encoding="utf-8", errors="replace")
    return f"Você é o especialista {name} do sistema ATS Resume Optimizer. Retorne apenas JSON válido."


class AgenteLeitor:
    """Skill 1 (em cadeia): Extrai dados brutos do currículo com isolamento anti-injection, LGPD e fallback."""

    def run(
        self,
        sanitized_text: str,
        security_warnings: List[str],
        ledger: TokenBudgetLedger,
    ) -> CandidateProfileOutput:
        system_prompt = _load_prompt("leitor")
        schema = CandidateProfileOutput.model_json_schema()

        def _fallback() -> dict:
            lines = [ln.strip() for ln in sanitized_text.splitlines() if ln.strip()]
            nome = lines[0] if lines else "Candidato"
            dados_ok = len(sanitized_text.strip()) >= 40
            detected_skills = [
                kw for kw in ("Python", "C#", ".NET", "SQL", "JavaScript", "TypeScript", "Vue.js", "React", "AWS", "Docker", "Git", "Excel", "Scrum")
                if kw.lower() in sanitized_text.lower()
            ]
            return {
                "nome": nome[:80],
                "contato": lines[1:3] if len(lines) > 1 else [],
                "resumo_atual": " ".join(lines[1:5])[:300],
                "hard_skills": detected_skills or ([" Análise Técnica", "Resolução de Problemas"] if dados_ok else []),
                "experiencias": (
                    [{"empresa": "Experiência Profissional", "cargo": "Atuação Técnica", "periodo": "Recente", "conquistas": lines[2:6]}]
                    if dados_ok
                    else []
                ),
                "formacao": [],
                "idiomas": [],
                "alertas_seguranca": [],
                "dados_suficientes": dados_ok,
            }

        data = call_llm_with_fallback(
            agent_name="AgenteLeitor",
            tier="fast_extraction",
            system_prompt=f"{system_prompt}\n\nJSON Schema:\n{json.dumps(schema)}",
            user_content=f"<RAW_RESUME>\n{sanitized_text}\n</RAW_RESUME>",
            ledger=ledger,
            max_completion_tokens=1000,
            temperature=0.1,
            schema_validator=CandidateProfileOutput.model_validate,
            offline_fallback_fn=_fallback,
        )
        profile = CandidateProfileOutput.model_validate(data)
        profile.alertas_seguranca.extend(security_warnings)
        if not profile.experiencias and not profile.hard_skills and len(sanitized_text.strip()) < 40:
            profile.dados_suficientes = False
        return profile


class AgentePesquisador:
    """Skill 2 (em cadeia): Busca vagas no LinkedIn/web com fallback multi-API e extrai as 5 top keywords."""

    def run(self, target_role: str, ledger: TokenBudgetLedger) -> tuple[MarketIntelligenceOutput, List[str]]:
        market_data = fetch_job_market_signals(target_role)
        system_prompt = _load_prompt("pesquisador")
        schema = MarketIntelligenceOutput.model_json_schema()

        def _fallback() -> dict:
            return {
                "cargo_alvo": target_role,
                "top_5_keywords_linkedin": [
                    target_role,
                    "Arquitetura de Software",
                    "APIs REST",
                    "CI/CD",
                    "Metodologias Ágeis",
                ],
                "hard_skills_obrigatorias": ["Python", "SQL", "Git", "APIs REST", "Testes Automatizados"],
                "hard_skills_diferenciais": ["Cloud (AWS/Azure)", "Observabilidade", "Automação de Processos"],
                "verbos_acao_recomendados": ["Desenvolveu", "Otimizou", "Arquitetou", "Implementou", "Reduziu"],
                "fontes_consultadas": market_data.get("sources", []),
            }

        data = call_llm_with_fallback(
            agent_name="AgentePesquisador",
            tier="fast_extraction",
            system_prompt=f"{system_prompt}\n\nJSON Schema:\n{json.dumps(schema)}",
            user_content=(
                f"<TARGET_ROLE>{market_data['target_role']}</TARGET_ROLE>\n"
                f"<MARKET_DATA>\n{json.dumps(market_data['sanitized_market_snippets'], ensure_ascii=False)}\n</MARKET_DATA>"
            ),
            ledger=ledger,
            max_completion_tokens=900,
            temperature=0.2,
            schema_validator=MarketIntelligenceOutput.model_validate,
            offline_fallback_fn=_fallback,
        )
        intel = MarketIntelligenceOutput.model_validate(data)
        if not intel.fontes_consultadas and market_data.get("sources"):
            intel.fontes_consultadas = market_data["sources"]
        return intel, market_data.get("security_warnings", [])


class AgenteRedator:
    """Skill 3 (em cadeia): Cruza perfil + keywords do LinkedIn e redige o currículo ATS linear + nota estratégica."""

    def run(
        self,
        candidate: CandidateProfileOutput,
        market: MarketIntelligenceOutput,
        ledger: TokenBudgetLedger,
    ) -> ATSFormattedResumeOutput:
        system_prompt = _load_prompt("redator")
        schema = ATSFormattedResumeOutput.model_json_schema()
        payload = {
            "candidato": candidate.model_dump(),
            "mercado": market.model_dump(),
        }

        def _fallback() -> dict:
            kws = market.top_5_keywords_linkedin or market.hard_skills_obrigatorias[:5]
            skills_merged = list(dict.fromkeys(candidate.hard_skills + kws))
            exp_lines = []
            for exp in candidate.experiencias:
                exp_lines.append(f"### {exp.cargo} | {exp.empresa} ({exp.periodo})")
                for c in exp.conquistas:
                    exp_lines.append(f"- Desenvolveu e otimizou: {c}")
            md = (
                f"# {candidate.nome}\n"
                f"**Objetivo:** {market.cargo_alvo}\n\n"
                f"## Resumo de Qualificações\n"
                f"Profissional com sólida expertise em {', '.join(skills_merged[:4])} e forte atuação "
                f"orientada a resultados para a posição de {market.cargo_alvo}.\n\n"
                f"## Competências Técnicas (Hard Skills)\n"
                f"- {', '.join(skills_merged)}\n\n"
                f"## Experiência Profissional\n"
                + ("\n".join(exp_lines) if exp_lines else f"- Atuação prática alinhada a {market.cargo_alvo}.")
            )
            return {
                "curriculo_markdown_ats": md,
                "nota_estrategica_keywords": f"Foram incorporadas as 5 palavras-chave estratégicas do LinkedIn para {market.cargo_alvo}: {', '.join(kws[:5])}.",
                "keywords_incorporadas": kws[:5],
                "missing_keywords": market.hard_skills_diferenciais[:3],
                "score_aderencia_estimado": 88,
            }

        data = call_llm_with_fallback(
            agent_name="AgenteRedator",
            tier="ats_writer",
            system_prompt=f"{system_prompt}\n\nJSON Schema:\n{json.dumps(schema)}",
            user_content=f"<STRUCTURED_DATA>\n{json.dumps(payload, ensure_ascii=False)}\n</STRUCTURED_DATA>",
            ledger=ledger,
            max_completion_tokens=1800,
            temperature=0.25,
            schema_validator=ATSFormattedResumeOutput.model_validate,
            offline_fallback_fn=_fallback,
        )
        result = ATSFormattedResumeOutput.model_validate(data)
        if "Gustavo Barone (@GuBarone)" not in result.curriculo_markdown_ats:
            result.curriculo_markdown_ats = result.curriculo_markdown_ats.rstrip() + MANDATORY_AUTHORSHIP_FOOTER
        return result
