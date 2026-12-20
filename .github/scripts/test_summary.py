"""Writes a Markdown summary of a TRX test results file: totals, then any failed tests by name."""
import sys
import xml.etree.ElementTree as ET

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}

try:
    root = ET.parse(sys.argv[1]).getroot()
except (OSError, ET.ParseError) as error:
    print(f"## Test results\n\nNo results file could be read ({error}). The test step did not finish.")
    sys.exit(0)

summary = root.find("t:ResultSummary/t:Counters", NS)
if summary is None:
    print("## Test results\n\nThe results file has no totals: the test run stopped before it finished.")
    sys.exit(0)

counters = summary.attrib
print("## Test results\n")
print("| Total | Passed | Failed | Not run |")
print("|---|---|---|---|")
print(f"| {counters['total']} | {counters['passed']} | {counters['failed']} | {counters['notExecuted']} |")

failed = [r.attrib["testName"] for r in root.iterfind("t:Results/t:UnitTestResult", NS) if r.attrib.get("outcome") == "Failed"]
if failed:
    print("\n### Failed\n")
    for name in failed:
        print(f"- `{name}`")
