#!/usr/bin/env python3
"""Enforce strictly greater than 85% aggregate line coverage using exact counts."""
import sys
import subprocess
import tempfile
import xml.etree.ElementTree as ET
from pathlib import Path


def enforce(covered, total):
    if total <= 0 or covered * 100 <= total * 85:
        raise ValueError(f"Aggregate line coverage must exceed 85%: {covered}/{total}")
    return covered / total * 100


def check(path):
    if path.suffix == ".xml":
        root = ET.parse(path).getroot()
        covered, total = int(root.attrib["lines-covered"]), int(root.attrib["lines-valid"])
        print(f"Backend branches: {root.attrib['branches-covered']}/{root.attrib['branches-valid']}")
    else:
        lines = path.read_text().splitlines()
        covered = sum(int(line[3:]) for line in lines if line.startswith("LH:"))
        total = sum(int(line[3:]) for line in lines if line.startswith("LF:"))
    print(f"{path}: {enforce(covered, total):.4f}% aggregate lines ({covered}/{total})")


def self_test():
    for covered, total in [(0, 0), (84, 100), (85, 100), (8500, 10000)]:
        try:
            enforce(covered, total)
        except ValueError:
            continue
        raise AssertionError(f"Gate accepted {covered}/{total}")
    assert enforce(8501, 10000) > 85
    assert enforce(86, 100) == 86
    with tempfile.TemporaryDirectory() as directory:
        for suffix in (".xml", ".info"):
            report = Path(directory) / ("coverage" + suffix)
            for covered, total, expected in [(85, 100, 1), (8501, 10000, 0)]:
                report.write_text(
                    f'<coverage lines-covered="{covered}" lines-valid="{total}" branches-covered="0" branches-valid="0"/>'
                    if suffix == ".xml" else f"SF:example.ts\nLH:{covered}\nLF:{total}\nend_of_record\n")
                result = subprocess.run([sys.executable, __file__, str(report)], capture_output=True)
                assert result.returncode == expected, result.stderr.decode()
        # A low-coverage file must not fail a passing aggregate.
        report.write_text("SF:low.ts\nLH:10\nLF:100\nend_of_record\nSF:high.ts\nLH:990\nLF:1000\nend_of_record\n")
        assert subprocess.run([sys.executable, __file__, str(report)], capture_output=True).returncode == 0
    print("Coverage gate self-test passed: CLI rejects 85%, accepts >85%, and enforces aggregates.")


if __name__ == "__main__":
    try:
        if sys.argv[1:] == ["--self-test"]:
            self_test()
        else:
            paths = [Path(arg) for arg in sys.argv[1:]]
            if not paths:
                raise ValueError("No coverage reports supplied.")
            for path in paths:
                check(path)
    except (ValueError, OSError, KeyError, ET.ParseError) as error:
        sys.exit(str(error))
