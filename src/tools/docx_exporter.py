from __future__ import annotations
from html import escape
from pathlib import Path
import zipfile
from src.models.state import ATSFormattedResumeOutput, CandidateProfileOutput
from src.tools.security_guard import validate_safe_file_path


ROOT_OUTPUT_DIR = Path(__file__).resolve().parent.parent.parent / "output"


def _save_minimal_openxml_docx_fallback(lines: list[str], target_path: Path) -> str:
    """
    Fallback nativo OpenXML (usando apenas a biblioteca padrão `zipfile`) caso a API `python-docx`
    apresente qualquer erro em tempo de execução.
    """
    content_types = (
        '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
        '<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">'
        '<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>'
        '<Default Extension="xml" ContentType="application/xml"/>'
        '<Override PartName="/word/document.xml" '
        'ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>'
        "</Types>"
    )
    rels = (
        '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
        '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
        '<Relationship Id="rId1" '
        'Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" '
        'Target="word/document.xml"/>'
        "</Relationships>"
    )
    paragraphs_xml = "".join(
        f"<w:p><w:r><w:t>{escape(line)}</w:t></w:r></w:p>" for line in lines if line.strip()
    )
    document_xml = (
        '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
        '<w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">'
        f"<w:body>{paragraphs_xml}</w:body></w:document>"
    )
    with zipfile.ZipFile(target_path, "w", compression=zipfile.ZIP_DEFLATED) as zf:
        zf.writestr("[Content_Types].xml", content_types)
        zf.writestr("_rels/.rels", rels)
        zf.writestr("word/document.xml", document_xml)
    return str(target_path)


def export_ats_docx(
    candidate: CandidateProfileOutput,
    ats_output: ATSFormattedResumeOutput,
    target_role: str,
    output_path: str,
) -> str:
    """
    Gera o arquivo .docx obrigatório seguindo as regras de BOAS_PRATICAS_ATS.md:
    - Página única e linear (sem tabelas, colunas, gráficos ou cores)
    - Tipografia simples (Calibri 10.5pt / títulos 12pt), preto e branco
    - Fallback automático para gerador OpenXML nativo e fallback contra bloqueio de arquivo (PermissionError)
    """
    safe_path = validate_safe_file_path(output_path, (".docx",), base_dir=ROOT_OUTPUT_DIR)
    safe_path.parent.mkdir(parents=True, exist_ok=True)
    clean_body = ats_output.curriculo_markdown_ats.split("---\n\n_Skill `ats-resume-optimizer`")[0].strip()

    try:
        from docx import Document
        from docx.shared import Pt, Inches, RGBColor

        doc = Document()
        for section in doc.sections:
            section.top_margin = Inches(0.6)
            section.bottom_margin = Inches(0.6)
            section.left_margin = Inches(0.6)
            section.right_margin = Inches(0.6)

        style = doc.styles["Normal"]
        style.font.name = "Calibri"
        style.font.size = Pt(10.5)
        style.font.color.rgb = RGBColor(0, 0, 0)

        header_p = doc.add_paragraph()
        name_run = header_p.add_run(candidate.nome.upper())
        name_run.bold = True
        name_run.font.size = Pt(14)

        if candidate.contato:
            contact_p = doc.add_paragraph(" | ".join(candidate.contato))
            contact_p.paragraph_format.space_after = Pt(6)

        obj_p = doc.add_paragraph()
        obj_run = obj_p.add_run(f"OBJETIVO: {target_role}")
        obj_run.bold = True
        obj_run.font.size = Pt(11)

        for line in clean_body.splitlines():
            stripped = line.strip()
            if not stripped:
                continue
            if stripped.startswith("#"):
                heading_text = stripped.lstrip("#").strip().upper()
                p = doc.add_paragraph()
                run = p.add_run(heading_text)
                run.bold = True
                run.font.size = Pt(11.5)
            elif stripped.startswith(("- ", "* ", "• ")):
                p = doc.add_paragraph(stripped[2:].strip(), style="List Bullet")
                p.paragraph_format.space_after = Pt(2)
            else:
                p = doc.add_paragraph(stripped.replace("**", ""))
                p.paragraph_format.space_after = Pt(3)

        try:
            doc.save(str(safe_path))
            return str(safe_path)
        except PermissionError:
            # Fallback se o arquivo .docx estiver aberto no Microsoft Word durante a execução
            alt_path = safe_path.with_name(f"{safe_path.stem}_novo.docx")
            doc.save(str(alt_path))
            return str(alt_path)
    except Exception:
        fallback_lines = [
            candidate.nome.upper(),
            " | ".join(candidate.contato),
            f"OBJETIVO: {target_role}",
            *clean_body.splitlines(),
        ]
        return _save_minimal_openxml_docx_fallback(fallback_lines, safe_path)
