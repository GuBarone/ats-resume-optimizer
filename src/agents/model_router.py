from __future__ import annotations
import json
import os
from dataclasses import dataclass
from typing import Any, Callable, Dict, List
from openai import OpenAI
from src.models.state import TokenBudgetLedger, TokenUsageStep


@dataclass(frozen=True)
class LLMProviderEndpoint:
    name: str
    base_url: str
    api_key: str
    models_by_tier: Dict[str, List[str]]


def get_available_llm_endpoints() -> List[LLMProviderEndpoint]:
    """
    Descobre dinamicamente todas as APIs de LLM configuradas no ambiente e monta
    uma cadeia de failover multi-provedor e multi-modelo por Tier (`fast_extraction` vs `ats_writer`).
    """
    endpoints: List[LLMProviderEndpoint] = []

    # 1. Google Gemini API (OpenAI-compatible endpoint)
    if os.getenv("GEMINI_API_KEY"):
        endpoints.append(
            LLMProviderEndpoint(
                name="gemini-api",
                base_url="https://generativelanguage.googleapis.com/v1beta/openai/",
                api_key=os.environ["GEMINI_API_KEY"],
                models_by_tier={
                    "fast_extraction": ["gemini-2.0-flash", "gemini-1.5-flash"],
                    "ats_writer": ["gemini-2.0-flash", "gemini-1.5-pro"],
                },
            )
        )

    # 2. Groq Cloud API
    if os.getenv("GROQ_API_KEY"):
        endpoints.append(
            LLMProviderEndpoint(
                name="groq-api",
                base_url="https://api.groq.com/openai/v1",
                api_key=os.environ["GROQ_API_KEY"],
                models_by_tier={
                    "fast_extraction": ["llama-3.1-8b-instant", "llama-3.3-70b-versatile"],
                    "ats_writer": ["llama-3.3-70b-versatile", "llama-3.1-8b-instant"],
                },
            )
        )

    # 3. OpenAI API
    if os.getenv("OPENAI_API_KEY"):
        endpoints.append(
            LLMProviderEndpoint(
                name="openai-api",
                base_url=os.getenv("OPENAI_BASE_URL", "https://api.openai.com/v1"),
                api_key=os.environ["OPENAI_API_KEY"],
                models_by_tier={
                    "fast_extraction": [os.getenv("ATS_FAST_MODEL", "gpt-4o-mini")],
                    "ats_writer": [os.getenv("ATS_WRITER_MODEL", "gpt-4o"), "gpt-4o-mini"],
                },
            )
        )

    # 4. OpenRouter API
    if os.getenv("OPENROUTER_API_KEY"):
        endpoints.append(
            LLMProviderEndpoint(
                name="openrouter-api",
                base_url="https://openrouter.ai/api/v1",
                api_key=os.environ["OPENROUTER_API_KEY"],
                models_by_tier={
                    "fast_extraction": ["google/gemini-2.0-flash-001", "meta-llama/llama-3.3-70b-instruct"],
                    "ats_writer": ["anthropic/claude-3.5-sonnet", "openai/gpt-4o-mini"],
                },
            )
        )

    # 5. Gateway/Proxy Customizado ou Local (ex: Ollama / LiteLLM / OpenAI-compatible local)
    custom_url = os.getenv("LLM_BASE_URL") or os.getenv("OMNIROUTE_BASE_URL")
    if custom_url:
        endpoints.append(
            LLMProviderEndpoint(
                name="custom-gateway",
                base_url=custom_url,
                api_key=os.getenv("LLM_API_KEY", os.getenv("OMNIROUTE_API_KEY", "local-gateway")),
                models_by_tier={
                    "fast_extraction": [os.getenv("ATS_FAST_MODEL", "gpt-4o-mini"), "gemini-2.0-flash", "llama-3.3-70b-versatile"],
                    "ats_writer": [os.getenv("ATS_WRITER_MODEL", "gpt-4o"), "claude-3-5-sonnet", "gemini-2.0-flash"],
                },
            )
        )

    return endpoints


def call_llm_with_fallback(
    agent_name: str,
    tier: str,
    system_prompt: str,
    user_content: str,
    ledger: TokenBudgetLedger,
    max_completion_tokens: int = 1200,
    temperature: float = 0.2,
    schema_validator: Callable[[Dict[str, Any]], Any] | None = None,
    offline_fallback_fn: Callable[[], Dict[str, Any]] | None = None,
) -> Dict[str, Any]:
    """
    Executa chamada LLM com Fallback Universal em Cadeia:
    1. Verifica orçamento prévio no TokenBudgetLedger.
    2. Percorre todas as APIs de LLM disponíveis e seus modelos por Tier (`fast_extraction` vs `ats_writer`).
    3. Em caso de timeout, rate-limit (429), erro HTTP (5xx), queda de conexão ou JSON fora do schema Pydantic,
       faz failover automático para o próximo modelo/API da cadeia.
    4. Se nenhuma API externa responder ou estiver configurada, aciona o fallback determinístico local.
    """
    if ledger.remaining_tokens <= 0:
        raise RuntimeError(
            f"Orçamento máximo de tokens atingido ({ledger.max_budget_tokens} tokens). Execução bloqueada."
        )

    capped_max_tokens = min(max_completion_tokens, ledger.remaining_tokens)
    endpoints = get_available_llm_endpoints()
    attempt_count = 0

    for ep in endpoints:
        client = OpenAI(base_url=ep.base_url, api_key=ep.api_key, timeout=6.0, max_retries=0)
        models = ep.models_by_tier.get(tier, ep.models_by_tier.get("fast_extraction", []))

        for model_name in models:
            attempt_count += 1
            try:
                response = client.chat.completions.create(
                    model=model_name,
                    response_format={"type": "json_object"},
                    messages=[
                        {"role": "system", "content": system_prompt},
                        {"role": "user", "content": user_content},
                    ],
                    max_tokens=capped_max_tokens,
                    temperature=temperature,
                )
                raw_json = response.choices[0].message.content or "{}"
                parsed = json.loads(raw_json)

                if schema_validator is not None:
                    schema_validator(parsed)

                usage = response.usage
                p_tok = usage.prompt_tokens if usage else max(1, len(system_prompt + user_content) // 4)
                c_tok = usage.completion_tokens if usage else max(1, len(raw_json) // 4)
                ledger.record(
                    TokenUsageStep(
                        agent_name=agent_name,
                        model_used=f"{ep.name}:{model_name}",
                        prompt_tokens=p_tok,
                        completion_tokens=c_tok,
                        total_tokens=p_tok + c_tok,
                        fallback_triggered=(attempt_count > 1),
                    )
                )
                return parsed
            except Exception as exc:
                # Se o endpoint inteiro estiver inacessível (erro de rede/conexão/autenticação), pula para a próxima API
                exc_name = type(exc).__name__
                if any(err in exc_name or err in str(exc) for err in ("Connection", "ConnectError", "AuthenticationError", "401", "403")):
                    break
                continue

    if offline_fallback_fn is not None:
        fallback_data = offline_fallback_fn()
        if schema_validator is not None:
            schema_validator(fallback_data)
        est_prompt = max(1, len(system_prompt + user_content) // 4)
        est_comp = max(1, len(json.dumps(fallback_data)) // 4)
        ledger.record(
            TokenUsageStep(
                agent_name=agent_name,
                model_used="deterministic-local-fallback",
                prompt_tokens=est_prompt,
                completion_tokens=est_comp,
                total_tokens=est_prompt + est_comp,
                fallback_triggered=True,
            )
        )
        return fallback_data

    raise RuntimeError(f"Todas as APIs e modelos do tier '{tier}' falharam para '{agent_name}'.")
