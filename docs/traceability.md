# Traceability matrix

Maps each requirement in [`requirements.md`](requirements.md) to the control it
comes from, where it is implemented, the test that proves it, and its status.

**Statuses**
- **Implemented:** built, with a passing tagged test or a pointer to the exact
  configuration.
- **Partial:** some of the requirement is built. The note says what is missing.
- **Planned (Mx):** scheduled for a milestone, not yet built.
- **Not implemented:** deliberately not built. The note says why.
- **Not applicable in a demo:** the control only makes sense in a real
  deployment.

Control IDs refer to ENT-201 v5.26.10.30, and KITS references to the KITS report
dated 2026-12-11. The control text in the PDF is re-read before a row is marked
anything other than "Planned".

| REQ | Control | Where implemented | Test | Status | Note |
|---|---|---|---|---|---|
| REQ-01 | IA-2 | | | Planned (M2) | |
| REQ-02 | IA-2(1), IA-2(2) | | | Planned (M2) | |
| REQ-03 | AC-7 | | | Planned (M2) | |
| REQ-04 | AC-8 | | | Planned (M2) | |
| REQ-05 | AC-8 | | | Planned (M3) | |
| REQ-06 | AC-12, SC-10 | | | Planned (M2) | |
| REQ-07 | IA-2 | | | Planned (M2) | |
| REQ-08 | IA-6 | | | Planned (M2) | |
| REQ-09 | AC-3, AC-6, AC-6(10) | | | Planned (M3) | |
| REQ-10 | AC-5 | | | Planned (M3) | |
| REQ-11 | AC-5, AU-9(4) | | | Planned (M2) | |
| REQ-12 | AC-2(4) | | | Planned (M2) | |
| REQ-13 | AC-2(3) | | | Planned (Phase 2) | |
| REQ-14 | IA-4(4) | | | Planned (Phase 2) | |
| REQ-15 | AU-3 | | | Planned (M1) | |
| REQ-16 | AU-8 | | | Planned (M1) | |
| REQ-17 | AU-9 | | | Planned (M1) | |
| REQ-18 | AU-7, AU-7(1) | | | Planned (M4) | |
| REQ-19 | AC-6(9) | | | Planned (Phase 2) | |
| REQ-20 | SI-10 | | | Planned (M3) | |
| REQ-21 | SI-11 | | | Planned (M3) | |
| REQ-22 | SC-8, SC-8(1), KITS 5515 | | | Planned (M2) | |
| REQ-23 | SC-23 | | | Planned (M2) | |
| REQ-24 | SC-28, SC-28(1) | | | Planned (Phase 2) | |
| REQ-25 | RA-2, KITS 4080 | | | Planned (M3) | |
| REQ-26 | KITS 2970 | | | Planned (M3) | |
| REQ-27 | KITS 7025 | | | Planned (Phase 2) | |
| REQ-28 | CM-10 | | | Planned (Phase 2) | |
| REQ-29 | RA-5, SI-2, SA-11 | | | Planned (Phase 2) | |
| REQ-30 | SA-11, CM-3(2) | | | Planned (Phase 2) | |
| REQ-31 | AC-5 (item 1.f), SA-10 | GitHub ruleset "main: pull requests only" (no bypass); `REVIEW.md` | Configuration: repository ruleset on `main` | Partial | PR-only is enforced. Review by someone other than the author is a procedure: the author is the AI agent and the reviewer is the human, and the review is recorded as a PR comment, not an enforced approval. See D-010. |
| REQ-32 | SA-5 | | | Planned (Phase 2) | |
| REQ-33 | SA-22 | | | Planned (Phase 2) | |
| REQ-34 | AC-22 | | | Planned (Phase 2) | |
| REQ-35 | AU-5, AU-9, AU-12 (design choice, stricter than the text) | | | Planned (M1) | |
| REQ-36 | CM-5, CM-6 | | | Planned (M1) | |
| REQ-37 | AU-3, SI-11 | | | Planned (M1) | |
| REQ-38 | AU-11 | | | Planned (M1) | |

## Out of scope: not applicable to an application developer's deliverable

These are infrastructure and organisational controls: physical and
environmental protection (PE), contingency planning sites (CP), personnel
security (PS), media protection (MP), maintenance (MA), and supply chain risk
management (SR). They belong to the hosting organisation, not to the
application, and are left out on purpose.
