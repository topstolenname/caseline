"""Write a short Markdown summary of the security reports for the run page (REQ-29)."""
import json
import sys
from collections import Counter
from pathlib import Path

SEVERITIES = ["CRITICAL", "HIGH", "MEDIUM", "LOW", "UNKNOWN"]


def trivy_counts(path):
    report = json.loads(path.read_text())
    counts = Counter()
    for result in report.get("Results") or []:
        for finding in (result.get("Vulnerabilities") or []) + (result.get("Misconfigurations") or []) \
                + (result.get("Secrets") or []):
            counts[finding.get("Severity", "UNKNOWN")] += 1
    return counts


def dependency_check_counts(path):
    report = json.loads(path.read_text())
    counts = Counter()
    for dependency in report.get("dependencies") or []:
        for finding in dependency.get("vulnerabilities") or []:
            counts[str(finding.get("severity", "UNKNOWN")).upper()] += 1
    return counts


def main():
    reports = Path(sys.argv[1])
    scans = [
        ("Trivy: app image", reports / "trivy-app-image.json", trivy_counts),
        ("Trivy: repository configuration and secrets", reports / "trivy-repo.json", trivy_counts),
        ("Trivy: SQL Server image (report only)", reports / "trivy-sqlserver-image.json", trivy_counts),
        ("OWASP Dependency-Check: published app", reports / "dependency-check" / "dependency-check-report.json",
         dependency_check_counts),
    ]
    print("## Security scans\n")
    print("| Scan | " + " | ".join(s.title() for s in SEVERITIES) + " |")
    print("|---|" + "---|" * len(SEVERITIES))
    for name, path, count in scans:
        if not path.exists():
            print(f"| {name} | " + " | ".join("not run" for _ in SEVERITIES) + " |")
            continue
        counts = count(path)
        print(f"| {name} | " + " | ".join(str(counts.get(s, 0)) for s in SEVERITIES) + " |")
    nuget = reports / "nuget-vulnerable.txt"
    if nuget.exists():
        vulnerable = "has the following vulnerable packages" in nuget.read_text()
        print(f"\nNuGet packages with known vulnerabilities: {'**yes, see nuget-vulnerable.txt**' if vulnerable else 'none'}.")
    print("\nFull reports are in the `security-reports` artifact. What was done about each finding is in "
          "`docs/security-findings.md`.")
    print("\nThis product uses the NVD API but is not endorsed or certified by the NVD.")


if __name__ == "__main__":
    main()
