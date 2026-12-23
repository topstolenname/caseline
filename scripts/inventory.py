"""
REQ-28 (CM-10): the package inventory, generated from the project itself.

    python3 scripts/inventory.py           rewrite docs/package-inventory.md
    python3 scripts/inventory.py --check   fail if that file is out of date, or if a
                                           container image or GitHub Action in use is
                                           missing from docs/dependencies.md (CI runs this)

Packages come from `dotnet list package --include-transitive`, so nothing is typed
by hand. Each licence is read from the package's own .nuspec, as published to
nuget.org, in the local NuGet package folder. Run `dotnet restore` first.
"""
import json
import os
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
INVENTORY = ROOT / "docs" / "package-inventory.md"
DEPENDENCIES = ROOT / "docs" / "dependencies.md"

# The packages the KITS report (2026-12-11) names, with the words it uses.
# Everything else is "Not listed". Checked by reading docs/references/KITS_Report.pdf.
KITS = {
    "NUnit": '8200: "Nunit (unit Test Microsoft)"',
    "Newtonsoft.Json": '8200: "Newtonsoft.Json - JSON framework for .NET"',
    "BouncyCastle.Cryptography": '8200: "Bouncy Castle cryptographic APIs for Java and C#"',
}

# Licences that are not an SPDX expression in the .nuspec, read from the licence
# file inside the package.
LICENCE_FILES = {
    "Microsoft Software License Terms": "Microsoft Software License Terms (proprietary, redistributable)",
}

# npm packages for the accessibility checks (REQ-27), named in KITS 7025's
# approved products: "Axe Accessibility Checker Tool" and "Google Lighthouse".
NPM_LOCKFILE = ROOT / "tests" / "accessibility" / "package-lock.json"
NPM_KITS = {
    "axe-core": '7025: "Axe Accessibility Checker Tool"',
    "@axe-core/playwright": '7025: "Axe Accessibility Checker Tool" (its Playwright adapter)',
    "lighthouse": '7025: "Google Lighthouse"',
}

PROJECT_NAMES = {"Caseline.Web": "web project", "Caseline.Tests": "test project", "Caseline.Domain": "domain project"}


def dotnet(*args):
    return subprocess.run(["dotnet", *args], cwd=ROOT, check=True, capture_output=True, text=True).stdout


def packages():
    """{package id: {"version", "used_by" set, "direct" bool}} for every project."""
    listing = json.loads(dotnet("list", "Caseline.slnx", "package", "--include-transitive", "--format", "json"))
    found = {}
    for project in listing["projects"]:
        used_by = PROJECT_NAMES[Path(project["path"]).stem]
        for framework in project.get("frameworks", []):
            for kind, direct in (("topLevelPackages", True), ("transitivePackages", False)):
                for package in framework.get(kind, []):
                    entry = found.setdefault(package["id"], {"versions": set(), "used_by": set(), "direct": False})
                    entry["versions"].add(package["resolvedVersion"])
                    entry["used_by"].add(used_by)
                    entry["direct"] |= direct
    return found


def package_folder():
    line = dotnet("nuget", "locals", "global-packages", "--list").strip()
    return Path(line.split(":", 1)[1].strip())


def licence(folder, package_id, version):
    package_dir = folder / package_id.lower() / version.lower()
    nuspec = (package_dir / f"{package_id.lower()}.nuspec").read_text(encoding="utf-8-sig")
    expression = re.search(r'<license type="expression">([^<]+)</license>', nuspec)
    if expression:
        return expression.group(1)
    licence_file = re.search(r'<license type="file">([^<]+)</license>', nuspec)
    if licence_file:
        text = (package_dir / licence_file.group(1)).read_text(encoding="utf-8-sig", errors="replace")
        for marker, name in LICENCE_FILES.items():
            if marker.upper() in text.upper():
                return name
        return f"See {licence_file.group(1)} in the package"
    raise SystemExit(f"{package_id} {version}: no licence in its .nuspec. Check it by hand and add it here.")


def npm_rows():
    """One row per package in the accessibility checks' lockfile, which records each licence."""
    lock = json.loads(NPM_LOCKFILE.read_text())
    direct = set(lock["packages"][""].get("devDependencies", {}))
    rows = []
    for path, package in sorted(lock["packages"].items()):
        if not path:
            continue
        name = path.split("node_modules/")[-1]
        rows.append("| {} | {} | {} | {} | {} |".format(
            name, package["version"], "direct" if name in direct else "transitive",
            package.get("license") or "NOT RECORDED: check by hand", NPM_KITS.get(name, "Not listed")))
    return rows


def render(found, folder):
    rows = []
    for package_id in sorted(found, key=str.lower):
        entry = found[package_id]
        versions = sorted(entry["versions"])
        licences = sorted({licence(folder, package_id, v) for v in versions})
        rows.append("| {} | {} | {} | {} | {} | {} |".format(
            package_id,
            ", ".join(versions),
            " and ".join(sorted(entry["used_by"])),
            "direct" if entry["direct"] else "transitive",
            ", ".join(licences),
            KITS.get(package_id, "Not listed"),
        ))
    direct = sum(1 for e in found.values() if e["direct"])
    web = sum(1 for e in found.values() if "web project" in e["used_by"])
    return "\n".join([
        "# Package inventory (generated)",
        "",
        "Generated by `scripts/inventory.py` from `dotnet list package --include-transitive`.",
        "Do not edit by hand: run the script. CI fails if this file is out of date (REQ-28).",
        "Licences are read from each package's own `.nuspec` as published to nuget.org.",
        "Container images, .NET tools and GitHub Actions are in `dependencies.md`.",
        "",
        f"{len(found)} packages: {direct} referenced directly, the rest brought in by those.",
        f"{web} are referenced by the web project. Some of those are design-time only (brought in by",
        "`Microsoft.EntityFrameworkCore.Design`, which is not published with the app). The rest are used",
        "only by the test project and are never shipped.",
        "",
        "| Package | Version | Used by | Reference | Licence | KITS |",
        "|---|---|---|---|---|---|",
        *rows,
        "",
        "## npm packages: accessibility checks (CI only, never shipped)",
        "",
        "From `tests/accessibility/package-lock.json`, which records each package's licence",
        "and integrity hash. Installed with `npm ci --ignore-scripts`. Node.js is listed in KITS 8200.",
        "",
        "| Package | Version | Reference | Licence | KITS |",
        "|---|---|---|---|---|",
        *npm_rows(),
        "",
    ])


def components_in_use():
    """Container images and GitHub Actions named anywhere in the build, run or test setup."""
    names = set()
    names |= set(re.findall(r"^FROM\s+(\S+)", (ROOT / "Dockerfile").read_text(), re.M))
    names |= {n for n in re.findall(r"^\s*image:\s*(\S+)", (ROOT / "compose.yaml").read_text(), re.M)
              if not n.startswith("caseline-")}  # the app's own image, built from the Dockerfile
    for test_file in (ROOT / "tests").rglob("*.cs"):
        if "/obj/" in test_file.as_posix() or "/bin/" in test_file.as_posix():
            continue
        names |= set(re.findall(r'MsSqlBuilder\("([^"]+)"\)', test_file.read_text()))
    for workflow in (ROOT / ".github" / "workflows").glob("*.yml"):
        for action, sha in re.findall(r"uses:\s*([\w.-]+/[\w.-]+)(?:/[\w./-]+)?@([0-9a-f]{40})", workflow.read_text()):
            names |= {action, sha[:7]}
        if re.search(r"uses:\s*[^@\s]+@(?![0-9a-f]{40}\b)", workflow.read_text()):
            raise SystemExit(f"{workflow.name}: every action must be pinned to a full commit SHA.")
    return names


def main():
    check = "--check" in sys.argv[1:]
    text = render(packages(), package_folder())
    missing = sorted(n for n in components_in_use() if n not in DEPENDENCIES.read_text())

    problems = []
    if missing:
        problems.append("docs/dependencies.md does not list: " + ", ".join(missing))
    if check:
        if not INVENTORY.exists() or INVENTORY.read_text() != text:
            problems.append("docs/package-inventory.md is out of date: run python3 scripts/inventory.py")
    else:
        INVENTORY.write_text(text)
        print(f"Wrote {INVENTORY.relative_to(ROOT)}")

    for problem in problems:
        print(problem, file=sys.stderr)
    sys.exit(1 if problems else 0)


if __name__ == "__main__":
    main()
