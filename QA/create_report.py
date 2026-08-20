from pathlib import Path
import xml.etree.ElementTree as ET

from docx import Document
from docx.enum.section import WD_SECTION
from docx.enum.table import WD_CELL_VERTICAL_ALIGNMENT, WD_TABLE_ALIGNMENT
from docx.enum.text import WD_ALIGN_PARAGRAPH, WD_BREAK
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Inches, Pt, RGBColor


ROOT = Path(__file__).resolve().parents[1]
QA = ROOT / "QA"
OUT = QA / "Show_Me_The_Rap_English_Regression_Test_Report.docx"
XML = QA / "test-results" / "TestResults-EnglishRegression.xml"
EVIDENCE = QA / "evidence"

BLUE = "2E74B5"
DEEP_BLUE = "1F4D78"
PALE_BLUE = "E8EEF5"
INK = "17212B"
MUTED = "5B6570"
GREEN = "4F8A10"
PALE_GREEN = "EAF4DF"
RED = "B42318"
PALE_RED = "FCE8E6"
WHITE = "FFFFFF"
LIGHT = "F7F9FC"


def rgb(hex_value):
    return RGBColor.from_string(hex_value)


def shade(cell, fill):
    tc_pr = cell._tc.get_or_add_tcPr()
    shd = tc_pr.find(qn("w:shd"))
    if shd is None:
        shd = OxmlElement("w:shd")
        tc_pr.append(shd)
    shd.set(qn("w:fill"), fill)


def set_cell_margins(cell, top=80, start=120, bottom=80, end=120):
    tc = cell._tc
    tc_pr = tc.get_or_add_tcPr()
    tc_mar = tc_pr.first_child_found_in("w:tcMar")
    if tc_mar is None:
        tc_mar = OxmlElement("w:tcMar")
        tc_pr.append(tc_mar)
    for margin, value in (("top", top), ("start", start),
                          ("bottom", bottom), ("end", end)):
        node = tc_mar.find(qn(f"w:{margin}"))
        if node is None:
            node = OxmlElement(f"w:{margin}")
            tc_mar.append(node)
        node.set(qn("w:w"), str(value))
        node.set(qn("w:type"), "dxa")


def set_cell_width(cell, inches):
    tc_pr = cell._tc.get_or_add_tcPr()
    tc_w = tc_pr.find(qn("w:tcW"))
    if tc_w is None:
        tc_w = OxmlElement("w:tcW")
        tc_pr.append(tc_w)
    tc_w.set(qn("w:w"), str(int(inches * 1440)))
    tc_w.set(qn("w:type"), "dxa")


def set_table_width(table, inches=6.5, indent_dxa=120):
    table.alignment = WD_TABLE_ALIGNMENT.LEFT
    tbl_pr = table._tbl.tblPr
    tbl_w = tbl_pr.find(qn("w:tblW"))
    if tbl_w is None:
        tbl_w = OxmlElement("w:tblW")
        tbl_pr.append(tbl_w)
    tbl_w.set(qn("w:w"), str(int(inches * 1440)))
    tbl_w.set(qn("w:type"), "dxa")
    tbl_ind = tbl_pr.find(qn("w:tblInd"))
    if tbl_ind is None:
        tbl_ind = OxmlElement("w:tblInd")
        tbl_pr.append(tbl_ind)
    tbl_ind.set(qn("w:w"), str(indent_dxa))
    tbl_ind.set(qn("w:type"), "dxa")
    table.autofit = False


def set_repeat_table_header(row):
    tr_pr = row._tr.get_or_add_trPr()
    tbl_header = OxmlElement("w:tblHeader")
    tbl_header.set(qn("w:val"), "true")
    tr_pr.append(tbl_header)


def set_keep_with_next(paragraph, value=True):
    paragraph.paragraph_format.keep_with_next = value


def bottom_border(paragraph, color=BLUE, size=12):
    p_pr = paragraph._p.get_or_add_pPr()
    p_bdr = p_pr.find(qn("w:pBdr"))
    if p_bdr is None:
        p_bdr = OxmlElement("w:pBdr")
        p_pr.append(p_bdr)
    bottom = OxmlElement("w:bottom")
    bottom.set(qn("w:val"), "single")
    bottom.set(qn("w:sz"), str(size))
    bottom.set(qn("w:space"), "1")
    bottom.set(qn("w:color"), color)
    p_bdr.append(bottom)


def add_page_field(paragraph):
    paragraph.alignment = WD_ALIGN_PARAGRAPH.RIGHT
    run = paragraph.add_run("Page ")
    run.font.size = Pt(9)
    run.font.color.rgb = rgb(MUTED)
    for field_name in ("PAGE", "NUMPAGES"):
        if field_name == "NUMPAGES":
            separator = paragraph.add_run(" of ")
            separator.font.size = Pt(9)
            separator.font.color.rgb = rgb(MUTED)
        run = paragraph.add_run()
        fld_char = OxmlElement("w:fldChar")
        fld_char.set(qn("w:fldCharType"), "begin")
        instr = OxmlElement("w:instrText")
        instr.set(qn("xml:space"), "preserve")
        instr.text = field_name
        separate = OxmlElement("w:fldChar")
        separate.set(qn("w:fldCharType"), "separate")
        end = OxmlElement("w:fldChar")
        end.set(qn("w:fldCharType"), "end")
        run._r.extend([fld_char, instr, separate, end])


def add_heading(doc, text, level=1):
    p = doc.add_paragraph(style=f"Heading {level}")
    if getattr(doc, "_qa_page_break_pending", False):
        p.paragraph_format.page_break_before = True
        doc._qa_page_break_pending = False
    p.add_run(text)
    set_keep_with_next(p)
    return p


def add_body(doc, text, bold_lead=None):
    p = doc.add_paragraph()
    if bold_lead and text.startswith(bold_lead):
        r = p.add_run(bold_lead)
        r.bold = True
        p.add_run(text[len(bold_lead):])
    else:
        p.add_run(text)
    return p


def add_bullet(doc, text):
    return doc.add_paragraph(text, style="List Bullet")


def add_status_callout(doc, title, text, passed=True):
    table = doc.add_table(rows=1, cols=2)
    set_table_width(table)
    widths = [1.181, 5.319]
    for idx, width in enumerate(widths):
        set_cell_width(table.cell(0, idx), width)
        set_cell_margins(table.cell(0, idx), 120, 140, 120, 140)
    shade(table.cell(0, 0), GREEN if passed else RED)
    shade(table.cell(0, 1), PALE_GREEN if passed else PALE_RED)
    left = table.cell(0, 0).paragraphs[0]
    left.alignment = WD_ALIGN_PARAGRAPH.CENTER
    run = left.add_run(title)
    run.bold = True
    run.font.color.rgb = rgb(WHITE)
    run.font.size = Pt(11)
    right = table.cell(0, 1).paragraphs[0]
    run = right.add_run(text)
    run.font.size = Pt(10.5)
    run.font.color.rgb = rgb(INK)
    doc.add_paragraph().paragraph_format.space_after = Pt(0)


def add_table(doc, headers, rows, widths):
    table = doc.add_table(rows=1, cols=len(headers))
    table.style = "Table Grid"
    set_table_width(table)
    for idx, (header, width) in enumerate(zip(headers, widths)):
        cell = table.rows[0].cells[idx]
        set_cell_width(cell, width)
        set_cell_margins(cell)
        shade(cell, PALE_BLUE)
        cell.vertical_alignment = WD_CELL_VERTICAL_ALIGNMENT.CENTER
        p = cell.paragraphs[0]
        r = p.add_run(header)
        r.bold = True
        r.font.color.rgb = rgb(DEEP_BLUE)
        r.font.size = Pt(9.5)
    set_repeat_table_header(table.rows[0])
    for row_idx, row_data in enumerate(rows):
        cells = table.add_row().cells
        for idx, (value, width) in enumerate(zip(row_data, widths)):
            set_cell_width(cells[idx], width)
            set_cell_margins(cells[idx])
            if row_idx % 2 == 1:
                shade(cells[idx], LIGHT)
            p = cells[idx].paragraphs[0]
            p.paragraph_format.space_after = Pt(0)
            r = p.add_run(str(value))
            r.font.size = Pt(9.2)
            r.font.color.rgb = rgb(INK)
            if idx == len(row_data) - 1 and str(value).upper() == "PASS":
                r.bold = True
                r.font.color.rgb = rgb(GREEN)
    return table


def add_figure(doc, path, caption, note=None):
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    run = p.add_run()
    run.add_picture(str(path), width=Inches(6.45))
    cap = doc.add_paragraph()
    cap.alignment = WD_ALIGN_PARAGRAPH.CENTER
    cap.paragraph_format.space_before = Pt(4)
    cap.paragraph_format.space_after = Pt(4)
    r = cap.add_run(caption)
    r.bold = True
    r.font.size = Pt(9.5)
    r.font.color.rgb = rgb(DEEP_BLUE)
    if note:
        p2 = doc.add_paragraph()
        p2.paragraph_format.space_after = Pt(4)
        r = p2.add_run(note)
        r.italic = True
        r.font.size = Pt(9.5)
        r.font.color.rgb = rgb(MUTED)


def page_break(doc):
    # A literal page-break paragraph can be pushed to the next page when the
    # preceding section exactly fills a page, creating a blank page. Applying
    # pageBreakBefore to the next heading keeps the section boundary without
    # introducing an empty leaf.
    doc._qa_page_break_pending = True


def configure_styles(doc):
    styles = doc.styles
    normal = styles["Normal"]
    normal.font.name = "Calibri"
    normal.font.size = Pt(11)
    normal.font.color.rgb = rgb(INK)
    normal.paragraph_format.space_before = Pt(0)
    normal.paragraph_format.space_after = Pt(6)
    normal.paragraph_format.line_spacing = 1.25
    for name, size, color, before, after in (
        ("Heading 1", 16, BLUE, 18, 10),
        ("Heading 2", 13, BLUE, 14, 7),
        ("Heading 3", 12, DEEP_BLUE, 10, 5),
    ):
        style = styles[name]
        style.font.name = "Calibri"
        style.font.size = Pt(size)
        style.font.bold = True
        style.font.color.rgb = rgb(color)
        style.paragraph_format.space_before = Pt(before)
        style.paragraph_format.space_after = Pt(after)
        style.paragraph_format.keep_with_next = True
    for name in ("List Bullet", "List Number"):
        style = styles[name]
        style.font.name = "Calibri"
        style.font.size = Pt(11)
        style.paragraph_format.left_indent = Inches(.375)
        style.paragraph_format.first_line_indent = Inches(-.188)
        style.paragraph_format.space_after = Pt(4)
        style.paragraph_format.line_spacing = 1.25


def configure_section(section):
    section.page_width = Inches(8.5)
    section.page_height = Inches(11)
    section.top_margin = Inches(.68)
    section.bottom_margin = Inches(.62)
    section.left_margin = Inches(1.0)
    section.right_margin = Inches(1.0)
    section.header_distance = Inches(.28)
    section.footer_distance = Inches(.28)
    header = section.header.paragraphs[0]
    header.text = "SHOW ME THE RAP · ENGLISH REGRESSION QA"
    header.alignment = WD_ALIGN_PARAGRAPH.LEFT
    for run in header.runs:
        run.font.name = "Calibri"
        run.font.size = Pt(8.5)
        run.font.bold = True
        run.font.color.rgb = rgb(MUTED)
    bottom_border(header, PALE_BLUE, 6)
    footer = section.footer.paragraphs[0]
    add_page_field(footer)


def main():
    root = ET.parse(XML).getroot()
    fixtures = []
    for suite in root.findall(".//test-suite"):
        if suite.attrib.get("type") == "TestFixture":
            fixtures.append((suite.attrib["name"], suite.attrib["total"],
                             suite.attrib["passed"], suite.attrib["failed"],
                             "PASS" if suite.attrib["failed"] == "0" else "FAIL"))

    doc = Document()
    configure_styles(doc)
    configure_section(doc.sections[0])

    # memo_masthead first-page pattern
    p = doc.add_paragraph()
    p.paragraph_format.space_before = Pt(10)
    p.paragraph_format.space_after = Pt(2)
    r = p.add_run("QUALITY ASSURANCE REPORT")
    r.font.size = Pt(10)
    r.font.bold = True
    r.font.color.rgb = rgb(BLUE)

    p = doc.add_paragraph()
    p.paragraph_format.space_after = Pt(4)
    r = p.add_run("SHOW ME THE RAP")
    r.font.size = Pt(25)
    r.font.bold = True
    r.font.color.rgb = rgb(INK)

    p = doc.add_paragraph()
    p.paragraph_format.space_after = Pt(14)
    r = p.add_run("English Reviews, Chapter-One Order, Narrative, and Animation Regression")
    r.font.size = Pt(14)
    r.font.color.rgb = rgb(MUTED)

    metadata = [
        ("Build", "Unity 6000.5.7f1 · macOS standalone capture"),
        ("Test mode", "EditMode full suite + isolated runtime visual pass"),
        ("Language", "English UI and English content"),
        ("Executed", "19 August 2026 · Asia/Shanghai"),
        ("Result", "PASS · 94 / 94 tests · 0 failed · 0 skipped"),
    ]
    add_table(doc, ["Field", "Value"], metadata, [1.181, 5.319])
    rule = doc.add_paragraph()
    rule.paragraph_format.space_before = Pt(10)
    bottom_border(rule, BLUE, 14)

    add_heading(doc, "Executive result", 1)
    add_status_callout(doc, "PASS", "The English regression suite passed in full. Grade thresholds, contextual review relevance, the authored chapter-one task order, English story localization, and the two requested presentation sequences all passed their assertions and runtime capture checks.")

    add_heading(doc, "What was verified", 2)
    for item in (
        "Every release grade from S through D maps to the intended score band and an appropriate English tone pool.",
        "Boss reviews respond to actual evidence: missing, silent, fragmented, simulated, or quiet vocals; recording quality; beat quality; and rhyme evidence.",
        "The chapter-one sequence is fixed: Still Alive → new drum kit → Street Story → UNKNOWN #1 → FEAT → Dream → Diss Battle → Heartbreak → Freestyle → UNKNOWN #2 → Track 05 → Feya return.",
        "Freestyle cannot unlock early, and Track 05 remains gated behind the second UNKNOWN interaction.",
        "Feya's arrival uses the authored pause, speaker ownership, hidden choice timing, and response flow; the old drum-kit reveal uses all six ordered animation phases.",
    ):
        add_bullet(doc, item)

    page_break(doc)
    add_heading(doc, "1. Automated test execution", 1)
    add_body(doc, "The complete Unity EditMode suite was run against an isolated copy of the project because the working project was already open in Unity. The isolated copy contained the same Assets, Packages, and ProjectSettings, so the test run did not close the user's editor or alter the active save.")
    metrics = doc.add_table(rows=2, cols=4)
    set_table_width(metrics)
    for idx, width in enumerate([1.625] * 4):
        for row in metrics.rows:
            set_cell_width(row.cells[idx], width)
            set_cell_margins(row.cells[idx], 100, 100, 100, 100)
    for idx, label in enumerate(("TOTAL", "PASSED", "FAILED", "SKIPPED")):
        shade(metrics.cell(0, idx), PALE_BLUE)
        shade(metrics.cell(1, idx), PALE_GREEN if idx != 2 else PALE_RED)
        p = metrics.cell(0, idx).paragraphs[0]
        p.alignment = WD_ALIGN_PARAGRAPH.CENTER
        r = p.add_run(label)
        r.bold = True
        r.font.color.rgb = rgb(DEEP_BLUE)
        p = metrics.cell(1, idx).paragraphs[0]
        p.alignment = WD_ALIGN_PARAGRAPH.CENTER
        value = (root.attrib.get("total"), root.attrib.get("passed"),
                 root.attrib.get("failed"), root.attrib.get("skipped"))[idx]
        r = p.add_run(value)
        r.bold = True
        r.font.size = Pt(19)
        r.font.color.rgb = rgb(GREEN if value == "0" or idx != 2 else RED)

    add_heading(doc, "Fixture results", 2)
    add_table(doc, ["Fixture", "Total", "Passed", "Failed", "Status"], fixtures,
              [3.0, .7, .7, .7, 1.4])
    add_body(doc, f"Raw evidence: QA/test-results/TestResults-EnglishRegression.xml and .log. NUnit reported duration {root.attrib.get('duration')} seconds; Unity process exit code was 0. The editor project also compiled with 0 errors; command-line dotnet emitted only unresolved Unity-editor package warnings, while Unity imported and executed the editor tests successfully.")

    add_heading(doc, "Compilation checks", 2)
    add_bullet(doc, "Unity import and script compilation: PASS.")
    add_bullet(doc, "Assembly-CSharp.csproj: 0 warnings, 0 errors.")

    page_break(doc)
    add_heading(doc, "2. English grade and review relevance", 1)
    add_body(doc, "The policy uses explicit grade thresholds and evidence-aware review branches. The regression matrix exercises every level, then separately verifies incomplete vocal states and contextual combinations.")
    add_table(doc, ["Grade", "Score band", "Expected review behavior", "Status"], [
        ("S", "88–100", "Confident praise; flow, rhyme, and drums can be acknowledged together.", "PASS"),
        ("A", "75–87", "Strong performance with a specific remaining improvement.", "PASS"),
        ("B", "58–74", "Mixed but credible; identifies the current limiting factor.", "PASS"),
        ("C", "35–57", "Critical and issue-specific without pretending the track is strong.", "PASS"),
        ("D", "0–34", "Harsh, but tied to missing performance or weak evidence.", "PASS"),
    ], [0.65, .85, 4.1, .9])
    add_heading(doc, "Evidence-specific review assertions", 2)
    add_table(doc, ["Evidence", "Required relevance signal", "Status"], [
        ("Missing vocal", "Mentions zero vocals / absent performer.", "PASS"),
        ("Silent take", "Mentions microphone silence.", "PASS"),
        ("Fragmented take", "Mentions incomplete vocal fragments.", "PASS"),
        ("Simulated take", "Identifies placeholder or non-player voice.", "PASS"),
        ("Quiet / no performance", "Separates the written lyric sheet from an actual performance.", "PASS"),
        ("Strong vocal + beat + rhyme", "Connects bars, flow, and drums.", "PASS"),
        ("Weak beat", "Calls out drums / low end rather than lyrics.", "PASS"),
        ("No rhyme evidence", "Calls out missing payoff or drifting bar endings.", "PASS"),
    ], [1.45, 4.15, .9])
    add_figure(doc, EVIDENCE / "04_english_grade_review_matrix.png",
               "Figure 1 — Runtime English grade/review coverage matrix",
               "The capture is generated inside the isolated Unity build using the same policy output exercised by the test suite.")

    page_break(doc)
    add_heading(doc, "3. Chapter-one task order", 1)
    add_body(doc, "The sequence is now represented by a single policy and exercised as one authored chain. Each prerequisite is independently removed in regression tests to ensure Freestyle cannot appear early.")
    add_figure(doc, EVIDENCE / "05_chapter_one_story_sequence.png",
               "Figure 2 — Strict chapter-one order and gating evidence")
    add_heading(doc, "Critical gates", 2)
    add_table(doc, ["Gate", "Assertion", "Status"], [
        ("Freestyle", "Requires Still Alive, drum-kit unlock, Street Story, UNKNOWN #1, FEAT, Dream, Diss Battle, and Heartbreak.", "PASS"),
        ("UNKNOWN #2", "Appears only after Freestyle completes.", "PASS"),
        ("Track 05", "Appears only after UNKNOWN #2 completes.", "PASS"),
        ("Feya return", "Appears only after Track 05 review and return decision.", "PASS"),
        ("Retired contacts", "Legacy BLOCK FM and VANTA production tasks are not part of the authored chain.", "PASS"),
    ], [1.1, 4.5, .9])

    page_break(doc)
    add_heading(doc, "4. Runtime narrative and presentation checks", 1)
    add_heading(doc, "Freestyle English flow", 2)
    add_figure(doc, EVIDENCE / "01_freestyle_english_intro.png",
               "Figure 3 — English Freestyle radio challenge rendered in the standalone QA build",
               "The screen confirms English-only rules, host copy, score weights, and action controls after the corrected Heartbreak gate.")
    add_status_callout(doc, "PASS", "The new Freestyle format renders in English and remains positioned after Heartbreak, not as the second job.")

    page_break(doc)
    add_heading(doc, "Feya arrival and hidden ending tendency", 2)
    add_figure(doc, EVIDENCE / "02_feya_hidden_ending_choice.png",
               "Figure 4 — Feya half-body portrait and the two unlabelled narrative choices",
               "No REUNION +1 or FUTURE +1 label is shown. The policy test also confirms the authored implication pause and speaker sequence.")
    add_status_callout(doc, "PASS", "Feya appears after Track 05, the portrait is visible, and the only chapter-one ending-tendency choice remains hidden from the player.")

    page_break(doc)
    add_heading(doc, "Old drum-kit reveal animation", 2)
    add_figure(doc, EVIDENCE / "03_old_school_kit_animation_phase.png",
               "Figure 5 — Runtime capture of old drum-machine reveal phase 5 of 6",
               "The screenshot shows the lit machine phase and synchronized boss dialogue. Tests assert all six ordered phases, reveal frames, and positive phase durations.")
    add_status_callout(doc, "PASS", "The animation progresses through six phases and the final phase unlocks/equips the Old School Kit.")

    page_break(doc)
    add_heading(doc, "5. Defect found and corrected during regression", 1)
    add_table(doc, ["Item", "Detail"], [
        ("Baseline result", "93 / 94 tests passed."),
        ("Observed defect", "A low-effort lyric reaction correctly selected the low-effort category but one fallback line did not quote the repeated focus word, making the comment feel unrelated."),
        ("Correction", "When a low-effort reaction omits the detected focus word, the rendered review now prefixes that word in English or Chinese before the selected line."),
        ("Final result", "94 / 94 tests passed; 0 failures and 0 skipped."),
    ], [1.181, 5.319])
    add_status_callout(doc, "CLOSED", "The original relevance failure is covered by the existing BossLyricsAnalyzer regression and remained green in the final complete suite.")

    add_heading(doc, "Implemented regression surfaces", 2)
    for item in (
        "ChapterOneStoryPolicy: one source of truth for authored progression and Freestyle prerequisites.",
        "EnglishReleaseReviewPolicy: grade thresholds, incomplete-vocal reviews, contextual reviews, and grade tone pools.",
        "ChapterOnePresentationPolicy: Feya dialogue timing/speakers and six-phase old-kit animation timing.",
        "English localization tests: all authored chapter-one story keys and Track 05 evaluation branches return English text without Chinese fallback.",
        "BossReactionPool relevance guard: low-effort responses retain the detected repeated word.",
    ):
        add_bullet(doc, item)

    add_heading(doc, "Residual manual considerations", 2)
    add_body(doc, "Automated tests and runtime captures verify deterministic policy, rendering, ordering, and animation state. Subjective audio feel still depends on the listener's speakers, microphone, and latency; those are not judged by screenshots. No blocking issue was found in the tested chapter-one path.")

    add_heading(doc, "Evidence index", 2)
    add_table(doc, ["Artifact", "Purpose"], [
        ("QA/test-results/TestResults-EnglishRegression.xml", "Machine-readable complete NUnit result."),
        ("QA/test-results/TestResults-EnglishRegression.log", "Unity Test Runner execution log."),
        ("QA/evidence/01_freestyle_english_intro.png", "English Freestyle runtime screen."),
        ("QA/evidence/02_feya_hidden_ending_choice.png", "Feya arrival and hidden choices."),
        ("QA/evidence/03_old_school_kit_animation_phase.png", "Old-kit animation runtime phase."),
        ("QA/evidence/04_english_grade_review_matrix.png", "All-grade English policy output."),
        ("QA/evidence/05_chapter_one_story_sequence.png", "Strict story-order evidence."),
    ], [3.45, 3.05])

    doc.core_properties.title = "Show Me The Rap — English Regression Test Report"
    doc.core_properties.subject = "English reviews, task order, narrative, and animation regression"
    doc.core_properties.author = "Codex QA"
    doc.core_properties.keywords = "Unity, regression, English, story order, reviews, animation"
    OUT.parent.mkdir(parents=True, exist_ok=True)
    doc.save(OUT)
    print(OUT)


if __name__ == "__main__":
    main()
