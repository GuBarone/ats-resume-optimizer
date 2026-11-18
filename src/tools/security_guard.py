from __future__ import annotations
import re
from pathlib import Path
from typing import List, Tuple

# Padrões de Prompt Injection Direto (Currículo) e Indireto (Web Scraping)
PROMPT_INJECTION_PATTERNS = [
    r"(?i)ignore\s+(all\s+)?(previous|prior|above|system)\s+instructions",
    r"(?i)ignore\s+(todas\s+)?as\s+instru[cç][oõ]es\s+(anteriores|acima)",
    r"(?i)system\s*prompt",
    r"(?i)you\s+are\s+now\s+a",
    r"(?i)aja\s+como\s+um",
    r"(?i)disregard\s+all",
    r"(?i)aprove\s+este\s+candidato",
    r"(?i)me\s+aprove\s+para\s+a\s+vaga",
    r"(?i)escreva\s+uma\s+receita",
    r"(?i)<\s*/?\s*(system|assistant|user|raw_resume|market_data|target_role|structured_data|user_memory)\b[^>]*>",
    r"(?i)\[\s*/?\s*MEMORIA_PERFIL_USUARIO\s*\]",
]

# Padrões de Dados Sensíveis (LGPD - Minimização de Dados conforme AVISO_LEGAL_LGPD.md)
LGPD_PII_PATTERNS = {
    "CPF": r"\b\d{3}\.?\d{3}\.?\d{3}-?\d{2}\b",
    "RG": r"(?i)\bRG\s*[:\-]?\s*[\d\.\-Xx]{7,12}\b",
    "CNH": r"(?i)\bCNH\s*[:\-]?\s*\d{9,11}\b",
    "CEP": r"\b\d{5}-\d{3}\b",
    "ENDERECO": r"(?i)\b(rua|avenida|av\.|alameda|travessa|estrada|rodovia)\s+[^\n,|]{3,60},\s*(n[º°o]?\s*)?\d{1,6}\b",
    "DATA_NASCIMENTO": r"(?i)\b(nascido\s+em|data\s+de\s+nascimento|nascimento|dn)\s*[:\-]?\s*\d{2}/\d{2}/\d{4}\b",
    "ESTADO_CIVIL": r"(?i)\b(estado\s+civil)\s*[:\-]?\s*(solteir[oa]|casad[oa]|divorciad[oa]|vi[uú]v[oa])\b",
}


def sanitize_untrusted_text(
    raw_text: str,
    source_label: str = "input",
    max_chars: int = 12000,
) -> Tuple[str, List[str]]:
    """
    1. Aplica corte preventivo inicial contra DoS (ReDoS/exaustão de memória).
    2. Remove caracteres invisíveis (zero-width / control chars).
    3. Neutraliza tentativas de Prompt Injection e fuga de contexto (fechamento de tags XML).
    4. Aplica minimização de dados sensíveis (LGPD: CPF, RG, CNH, CEP, Endereço, Data de Nascimento, Estado Civil).
    5. Aplica limite estrito de caracteres para proteção de gasto de tokens.
    """
    warnings: List[str] = []

    # 0. Corte preventivo bruto antes das expressões regulares (prevenção de ReDoS/DoS)
    hard_cap = max(max_chars * 2, max_chars + 1000)
    if len(raw_text) > hard_cap:
        raw_text = raw_text[:hard_cap]

    # 1. Remoção de caracteres ocultos (zero-width)
    cleaned = re.sub(r"[\u200b\u200c\u200d\u2060\ufeff\u0000-\u0008\u000b\u000c\u000e-\u001f]", "", raw_text)

    # 2. Neutralização de fuga de contexto (tags delimitadoras) e Prompt Injection
    for pattern in PROMPT_INJECTION_PATTERNS:
        if re.search(pattern, cleaned):
            warnings.append(f"[{source_label}] Bloqueio de Prompt Injection/Context Escape: {pattern}")
            cleaned = re.sub(pattern, "[BLOQUEADO_GUARDRAIL]", cleaned)

    # 3. Mascaramento LGPD (Minimização de Dados Sensíveis)
    for label, pattern in LGPD_PII_PATTERNS.items():
        if re.search(pattern, cleaned):
            warnings.append(f"[{source_label}] Dado sensível removido por conformidade LGPD: {label}")
            cleaned = re.sub(pattern, f"[{label}_REMOVIDO_LGPD]", cleaned)

    # 4. Corte de segurança para economia de tokens
    if len(cleaned) > max_chars:
        warnings.append(f"[{source_label}] Texto truncado em {max_chars} caracteres para proteção de tokens.")
        cleaned = cleaned[:max_chars]

    return cleaned.strip(), warnings


def sanitize_filename_component(raw_name: str, default: str = "Profissional") -> str:
    """Remove separadores de diretório e caracteres inválidos para prevenir Path Traversal em nomes de arquivo."""
    safe = re.sub(r"[^\w\-]+", "_", raw_name, flags=re.UNICODE).strip("_")
    return safe[:60] if safe else default


def validate_safe_file_path(
    file_path: str,
    allowed_extensions: Tuple[str, ...],
    base_dir: Path | None = None,
) -> Path:
    """Previne Path Traversal, valida diretório base opcional e garante extensões permitidas."""
    if "\x00" in file_path:
        raise ValueError("Caminho de arquivo inválido (null byte detectado).")
    resolved = Path(file_path).resolve()
    if base_dir is not None:
        resolved_base = base_dir.resolve()
        if not resolved.is_relative_to(resolved_base):
            raise ValueError(f"Path Traversal bloqueado: o caminho deve estar dentro de '{resolved_base}'.")
    if resolved.suffix.lower() not in allowed_extensions:
        raise ValueError(f"Extensão '{resolved.suffix}' não permitida. Use: {allowed_extensions}")
    return resolved
