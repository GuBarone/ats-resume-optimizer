from __future__ import annotations
import json
import re
import shutil
import subprocess
from typing import Dict, Any, List
from urllib.parse import quote
import httpx
from src.tools.security_guard import sanitize_untrusted_text


def fetch_job_market_signals(target_role: str, max_results: int = 5) -> Dict[str, Any]:
    """
    Busca vagas recentes (foco em LinkedIn Jobs) para o cargo alvo.
    Protegido contra Indirect Prompt Injection, fuga de contexto e excesso de tokens.
    Possui cadeia de fallback em todas as APIs de busca:
      1. API/CLI `agent-reach` (canal LinkedIn/web pública)
      2. API Jina Reader Search (`https://s.jina.ai/`) focada em `site:linkedin.com/jobs`
      3. API DuckDuckGo HTML (`https://html.duckduckgo.com/html/`)
      4. API DuckDuckGo Lite (`https://lite.duckduckgo.com/lite/`)
      5. Fallback determinístico offline para nunca interromper o encadeamento das skills
    """
    safe_role, role_warnings = sanitize_untrusted_text(target_role, source_label="target_role", max_chars=150)
    safe_role = safe_role.lstrip("-").strip()
    sources: List[str] = []
    snippets: List[str] = []
    security_warnings: List[str] = list(role_warnings)

    # 1. API/CLI Agent-Reach
    agent_reach_bin = shutil.which("agent-reach")
    if agent_reach_bin and safe_role:
        try:
            proc = subprocess.run(
                [agent_reach_bin, "linkedin", "search", safe_role, "--limit", str(max_results), "--backend", "public-web"],
                capture_output=True,
                text=True,
                timeout=4,
            )
            if proc.returncode == 0 and proc.stdout.strip():
                data = json.loads(proc.stdout.strip().splitlines()[-1])
                if data.get("ok") and data.get("items"):
                    for item in data["items"][:max_results]:
                        raw_item = f"{item.get('title', '')}: {item.get('text', '')}"
                        clean_item, w = sanitize_untrusted_text(raw_item, source_label="agent_reach_linkedin", max_chars=600)
                        security_warnings.extend(w)
                        if clean_item:
                            sources.append(item.get("url", "https://www.linkedin.com/jobs"))
                            snippets.append(clean_item)
        except Exception:
            pass

    # 2. Fallback API: Jina Reader Search (site:linkedin.com/jobs)
    if not snippets and safe_role:
        jina_query = quote(f'site:linkedin.com/jobs "{safe_role}" requisitos skills')
        try:
            with httpx.Client(timeout=5.0, follow_redirects=True) as client:
                resp = client.get(
                    f"https://s.jina.ai/{jina_query}",
                    headers={"Accept": "application/json", "X-Return-Format": "text"},
                )
                if resp.status_code == 200 and resp.text.strip():
                    blocks = [b.strip() for b in resp.text.split("\n\n") if len(b.strip()) > 40]
                    for b in blocks[:max_results]:
                        clean_b, w = sanitize_untrusted_text(b, source_label="jina_search_api", max_chars=500)
                        security_warnings.extend(w)
                        if clean_b:
                            snippets.append(clean_b)
                    if snippets:
                        sources.append("https://www.linkedin.com/jobs (via Jina Search API)")
        except Exception:
            pass

    # 3. Fallback API: DuckDuckGo HTML Search
    if not snippets and safe_role:
        query = f'site:linkedin.com/jobs "{safe_role}" requisitos skills'
        try:
            with httpx.Client(timeout=5.0, follow_redirects=True) as client:
                resp = client.get(
                    "https://html.duckduckgo.com/html/",
                    params={"q": query},
                    headers={"User-Agent": "Mozilla/5.0"},
                )
                if resp.status_code == 200:
                    matches = re.findall(r'class="result__snippet"[^>]*>(.*?)</a>', resp.text, flags=re.S)
                    for m in matches[:max_results]:
                        raw_snippet = re.sub(r"<[^>]+>", "", m).strip()
                        clean_snippet, w = sanitize_untrusted_text(raw_snippet, source_label="ddg_html_api", max_chars=500)
                        security_warnings.extend(w)
                        if clean_snippet:
                            snippets.append(clean_snippet)
                    if snippets:
                        sources.append("https://www.linkedin.com/jobs (via DuckDuckGo HTML API)")
        except Exception:
            pass

    # 4. Fallback API: DuckDuckGo Lite Search
    if not snippets and safe_role:
        query = f'site:linkedin.com/jobs "{safe_role}" requisitos skills'
        try:
            with httpx.Client(timeout=5.0, follow_redirects=True) as client:
                resp = client.post(
                    "https://lite.duckduckgo.com/lite/",
                    data={"q": query},
                    headers={"User-Agent": "Mozilla/5.0"},
                )
                if resp.status_code == 200:
                    matches = re.findall(r"<td class=['\"]result-snippet['\"][^>]*>(.*?)</td>", resp.text, flags=re.S)
                    for m in matches[:max_results]:
                        raw_snippet = re.sub(r"<[^>]+>", "", m).strip()
                        clean_snippet, w = sanitize_untrusted_text(raw_snippet, source_label="ddg_lite_api", max_chars=500)
                        security_warnings.extend(w)
                        if clean_snippet:
                            snippets.append(clean_snippet)
                    if snippets:
                        sources.append("https://www.linkedin.com/jobs (via DuckDuckGo Lite API)")
        except Exception:
            pass

    # 5. Fallback Determinístico Local (Offline Baseline)
    if not snippets:
        sources.append("fallback://market-baseline")
        snippets.append(
            f"Cargo alvo: {safe_role}. Priorizar hard skills técnicas do domínio, "
            "metodologias ágeis, resolução de problemas, arquitetura limpa, testes automatizados e impacto mensurável."
        )

    return {
        "target_role": safe_role,
        "sources": sources,
        "sanitized_market_snippets": snippets,
        "security_warnings": security_warnings,
    }
