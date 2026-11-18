from __future__ import annotations
import re
import xml.etree.ElementTree as ET
import zipfile
from pathlib import Path
from typing import Tuple, List
from src.tools.security_guard import sanitize_untrusted_text, validate_safe_file_path

ALLOWED_RESUME_EXTENSIONS = (".pdf", ".docx", ".txt", ".md")
MAX_FILE_SIZE_BYTES = 10 * 1024 * 1024  # 10 MB


def _extract_pdf_with_fallback(path: Path) -> str:
    """Extrai texto de PDF via pypdf (isolando erros por página) com fallback para extração de streams brutos."""
    pages_text: List[str] = []
    try:
        from pypdf import PdfReader
        reader = PdfReader(str(path))
        for page in reader.pages:
            try:
                pages_text.append(page.extract_text() or "")
            except Exception:
                continue
    except Exception:
        pass

    combined = "\n".join(t for t in pages_text if t.strip())
    if combined.strip():
        return combined

    # Fallback binário/regex para PDFs malformados onde a árvore de objetos falha
    raw_bytes = path.read_bytes()
    ascii_chunks = re.findall(rb"\(([^\(\)\\]{3,200})\)", raw_bytes)
    decoded_chunks = [c.decode("latin-1", errors="ignore") for c in ascii_chunks]
    return "\n".join(decoded_chunks)


def _extract_docx_with_fallback(path: Path) -> str:
    """Extrai texto de DOCX via python-docx (parágrafos + tabelas) com fallback nativo via zipfile + XML."""
    parts: List[str] = []
    try:
        from docx import Document
        doc = Document(str(path))
        parts.extend(p.text for p in doc.paragraphs if p.text and p.text.strip())
        for table in doc.tables:
            for row in table.rows:
                row_text = " | ".join(cell.text.strip() for cell in row.cells if cell.text and cell.text.strip())
                if row_text:
                    parts.append(row_text)
    except Exception:
        pass

    if parts:
        return "\n".join(parts)

    # Fallback nativo OpenXML (sem depender da API do python-docx)
    try:
        with zipfile.ZipFile(path, "r") as zf:
            if "word/document.xml" in zf.namelist():
                xml_bytes = zf.read("word/document.xml")
                root = ET.fromstring(xml_bytes)
                texts = [elem.text.strip() for elem in root.iter() if elem.text and elem.text.strip()]
                return "\n".join(texts)
    except Exception:
        pass

    return ""


def _extract_text_file_with_fallback(path: Path) -> str:
    """Lê arquivos TXT/MD com cadeia de fallback de codificação (UTF-8 -> UTF-8-SIG -> CP1252 -> Latin-1)."""
    for enc in ("utf-8", "utf-8-sig", "cp1252", "latin-1"):
        try:
            return path.read_text(encoding=enc)
        except Exception:
            continue
    return path.read_text(encoding="utf-8", errors="replace")


def extract_text_from_file(file_path: str, max_chars: int = 10000) -> Tuple[str, List[str]]:
    """
    Lê currículos (PDF, DOCX, TXT, MD) com:
    - Validação de extensão, Path Traversal e limite de tamanho (10 MB)
    - Cadeia de fallback em todas as APIs de leitura (PDF, DOCX e encodings de texto)
    - Sanitização contra Prompt Injection, bloqueio de fuga de contexto e minimização LGPD
    """
    path = validate_safe_file_path(file_path, ALLOWED_RESUME_EXTENSIONS)
    if not path.exists() or not path.is_file():
        raise FileNotFoundError(f"Arquivo não encontrado: {file_path}")
    if path.stat().st_size > MAX_FILE_SIZE_BYTES:
        raise ValueError("Arquivo excede o tamanho máximo permitido de 10 MB.")

    suffix = path.suffix.lower()
    if suffix == ".pdf":
        raw_text = _extract_pdf_with_fallback(path)
    elif suffix == ".docx":
        raw_text = _extract_docx_with_fallback(path)
    else:
        raw_text = _extract_text_file_with_fallback(path)

    return sanitize_untrusted_text(raw_text, source_label="pdf_reader", max_chars=max_chars)
