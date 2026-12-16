"""Validate synthetic --preview-completions-report output (requires PyMuPDF)."""
import collections
import re
import sys
from pathlib import Path

import pymupdf

root = Path(sys.argv[1] if len(sys.argv) > 1 else ".azure/completions-proof")
for filename, expected_periods in [("completions-capacity.pdf", ["Fall", "Winter", "Spring"]),
                                  ("completions-single-period.pdf", ["Fall"]),
                                  ("completions-masked.pdf", ["Fall"])]:
    document = pymupdf.open(root / filename)
    names = collections.defaultdict(list)
    long_names = collections.Counter()
    seen_periods = []
    for index, page in enumerate(document):
        text = page.get_text()
        period = next(value for value in expected_periods if value in text)
        if not seen_periods or seen_periods[-1] != period:
            seen_periods.append(period)
        assert (page.rect.width, page.rect.height) == (792, 612), "Letter landscape required"
        assert "Student\n" in text and "PNSA" in text and "Grade " in text, "Continuation headings missing"
        assert f"Page {index + 1}" in text
        if filename == "completions-masked.pdf":
            assert "Example Student" not in text and "Montgomery-Worthington" not in text
            names[period] += re.findall(r"Learner (\d{3})", text)
        else:
            names[period] += re.findall(r"Example Student, (\d{3})", text)
            long_names[period] += text.count("Westhuizen-MacDonald")
        for block in page.get_text("dict")["blocks"]:
            for line in block.get("lines", []):
                for span in line["spans"]:
                    if "✓" in span["text"]:
                        assert span["color"] == 0x13733A
                    if span["text"] == "×":
                        assert span["color"] == 0xBD1823
    assert seen_periods == expected_periods, "Periods must start on separate pages in order"
    for period in expected_periods:
        expected = {f"{value:03}" for value in range(1, 85)}
        if filename != "completions-masked.pdf":
            expected.remove("002")
            assert long_names[period] == 1, "Long name must appear once per period"
        assert set(names[period]) == expected and len(names[period]) == len(expected), "Lost or repeated student"
    print(f"PASS {filename}: {len(document)} landscape pages, all 84 students once per period, repeated headings and icon colours.")
