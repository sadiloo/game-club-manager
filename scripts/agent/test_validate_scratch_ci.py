#!/usr/bin/env python3
"""Unit tests for validate-scratch-ci.py — real validator via subprocess (AC-8)."""
from __future__ import annotations

import os
import re
import shutil
import subprocess
import sys
import tempfile
import textwrap
import unittest
from pathlib import Path

# ADJ-1: CI step requires Ran N with N >= EXPECTED_MIN_TESTS.
# Count is locked to the cases below (control + negatives). Keep in sync with ci.yml.
EXPECTED_MIN_TESTS = 20

REPO = Path(__file__).resolve().parents[2]
VALIDATOR = REPO / "scripts" / "agent" / "validate-scratch-ci.py"
REAL_SCRATCH = REPO / ".github" / "workflows" / "scratch-ci.yml"
REAL_CI = REPO / ".github" / "workflows" / "ci.yml"


def run_validator(root: Path, *extra: str) -> subprocess.CompletedProcess[str]:
    cmd = [sys.executable, str(VALIDATOR), "--root", str(root), *extra]
    return subprocess.run(cmd, capture_output=True, text=True, check=False)


def make_tree(scratch_text: str | None = None, ci_text: str | None = None) -> Path:
    """Build a temp repo tree with workflows (+ minimal windows filter step in ci)."""
    td = Path(tempfile.mkdtemp(prefix="scratch-ci-val-"))
    wf = td / ".github" / "workflows"
    wf.mkdir(parents=True)
    (wf / "scratch-ci.yml").write_text(
        scratch_text if scratch_text is not None else REAL_SCRATCH.read_text(encoding="utf-8"),
        encoding="utf-8",
    )
    (wf / "ci.yml").write_text(
        ci_text if ci_text is not None else REAL_CI.read_text(encoding="utf-8"),
        encoding="utf-8",
    )
    return td


def mutate_scratch(mutator) -> Path:
    text = REAL_SCRATCH.read_text(encoding="utf-8")
    return make_tree(scratch_text=mutator(text))


class ValidateScratchCiTests(unittest.TestCase):
    def tearDown(self) -> None:
        # Best-effort cleanup of trees created via make_tree / mutate_scratch
        # (tests store path on self._td when needed).
        td = getattr(self, "_td", None)
        if td and Path(td).is_dir():
            shutil.rmtree(td, ignore_errors=True)

    def _ok(self, root: Path) -> None:
        self._td = root
        cp = run_validator(root)
        self.assertEqual(cp.returncode, 0, msg=cp.stderr + cp.stdout)
        self.assertIn("SCRATCH_CI_VALIDATE OK", cp.stdout)

    def _fail(self, root: Path, substr: str) -> None:
        self._td = root
        cp = run_validator(root)
        self.assertEqual(cp.returncode, 1, msg=cp.stdout + cp.stderr)
        self.assertIn("SCRATCH_CI_VALIDATE FAIL:", cp.stderr)
        self.assertIn(substr, cp.stderr)
        self.assertNotIn("Traceback", cp.stderr)
        self.assertNotIn("Traceback", cp.stdout)

    # --- control / AC-6 ---

    def test_control_clean_tree_ok(self) -> None:
        """R-6 / AC-6: unmodified workflows → OK (also proves ADJ-2 on: key)."""
        self._ok(make_tree())

    def test_ci_missing_branches_ignore_fails(self) -> None:
        ci = REAL_CI.read_text(encoding="utf-8")
        ci = ci.replace(
            "  push:\n    branches-ignore:\n      - 'agent/scratch/**'\n",
            "  push:\n",
        )
        self._fail(make_tree(ci_text=ci), "branches-ignore")

    # --- AC-1 triggers ---

    def test_forbidden_trigger_pull_request_target(self) -> None:
        def mut(t: str) -> str:
            return t.replace(
                "  workflow_dispatch:\n",
                "  workflow_dispatch:\n  pull_request_target:\n",
            )

        self._fail(mutate_scratch(mut), "pull_request_target")

    def test_forbidden_trigger_workflow_run(self) -> None:
        def mut(t: str) -> str:
            return t.replace(
                "  workflow_dispatch:\n",
                "  workflow_dispatch:\n  workflow_run:\n",
            )

        self._fail(mutate_scratch(mut), "workflow_run")

    def test_forbidden_trigger_release(self) -> None:
        def mut(t: str) -> str:
            return t.replace(
                "  workflow_dispatch:\n",
                "  workflow_dispatch:\n  release:\n",
            )

        self._fail(mutate_scratch(mut), "release")

    # --- AC-2 / AC-3 / AC-4 ---

    def test_continue_on_error_on_job(self) -> None:
        def mut(t: str) -> str:
            return t.replace(
                "  fast:\n    name: windows-2022 fast\n    runs-on: windows-2022\n",
                "  fast:\n    name: windows-2022 fast\n    continue-on-error: true\n"
                "    runs-on: windows-2022\n",
            )

        self._fail(mutate_scratch(mut), "continue-on-error")

    def test_continue_on_error_on_step(self) -> None:
        """ADJ-3: step-level continue-on-error must fail."""

        def mut(t: str) -> str:
            return t.replace(
                "      - name: test every target framework except server and windows kiosk integration\n"
                "        run:",
                "      - name: test every target framework except server and windows kiosk integration\n"
                "        continue-on-error: true\n"
                "        run:",
            )

        self._fail(mutate_scratch(mut), "continue-on-error")

    def test_id_token_write_on_fast(self) -> None:
        def mut(t: str) -> str:
            return t.replace(
                "  fast:\n    name: windows-2022 fast\n    runs-on: windows-2022\n",
                "  fast:\n    name: windows-2022 fast\n"
                "    permissions:\n      contents: read\n      id-token: write\n"
                "    runs-on: windows-2022\n",
            )

        self._fail(mutate_scratch(mut), "permissions")

    def test_secrets_dot_form(self) -> None:
        def mut(t: str) -> str:
            return t.replace(
                "          GH_TOKEN: ${{ github.token }}\n",
                "          GH_TOKEN: ${{ secrets.DEPLOY_TOKEN }}\n",
            )

        self._fail(mutate_scratch(mut), "secrets")

    def test_secrets_bracket_form(self) -> None:
        """ADJ-4: secrets['X'] must fail."""

        def mut(t: str) -> str:
            return t.replace(
                "          GH_TOKEN: ${{ github.token }}\n",
                "          GH_TOKEN: ${{ secrets['DEPLOY_TOKEN'] }}\n",
            )

        self._fail(mutate_scratch(mut), "secrets")

    def test_or_true_in_run(self) -> None:
        def mut(t: str) -> str:
            return t.replace(
                "          echo \"SCRATCH_FAST_RESULT=${result}\"\n",
                "          echo \"SCRATCH_FAST_RESULT=${result}\" || true\n",
            )

        self._fail(mutate_scratch(mut), "error-swallowing")

    def test_or_quoted_double_true(self) -> None:
        """B-1: || \"true\" must fail."""

        def mut(t: str) -> str:
            return t.replace(
                "          echo \"SCRATCH_FAST_RESULT=${result}\"\n",
                "          echo \"SCRATCH_FAST_RESULT=${result}\" || \"true\"\n",
            )

        self._fail(mutate_scratch(mut), "error-swallowing")

    def test_or_quoted_single_true(self) -> None:
        """B-1: || 'true' must fail."""

        def mut(t: str) -> str:
            return t.replace(
                "          echo \"SCRATCH_FAST_RESULT=${result}\"\n",
                "          echo \"SCRATCH_FAST_RESULT=${result}\" || 'true'\n",
            )

        self._fail(mutate_scratch(mut), "error-swallowing")

    def test_or_backslash_true(self) -> None:
        """B-1: || \\true must fail."""

        def mut(t: str) -> str:
            return t.replace(
                "          echo \"SCRATCH_FAST_RESULT=${result}\"\n",
                "          echo \"SCRATCH_FAST_RESULT=${result}\" || \\true\n",
            )

        self._fail(mutate_scratch(mut), "error-swallowing")

    def test_or_command_true(self) -> None:
        """B-1: || command true must fail."""

        def mut(t: str) -> str:
            return t.replace(
                "          echo \"SCRATCH_FAST_RESULT=${result}\"\n",
                "          echo \"SCRATCH_FAST_RESULT=${result}\" || command true\n",
            )

        self._fail(mutate_scratch(mut), "error-swallowing")

    def test_or_quoted_colon(self) -> None:
        """B-1: || \":\" must fail."""

        def mut(t: str) -> str:
            return t.replace(
                "          echo \"SCRATCH_FAST_RESULT=${result}\"\n",
                "          echo \"SCRATCH_FAST_RESULT=${result}\" || \":\"\n",
            )

        self._fail(mutate_scratch(mut), "error-swallowing")

    # --- AC-5 cleanup ---

    def test_cleanup_if_always_only(self) -> None:
        def mut(t: str) -> str:
            return t.replace(
                "    if: always() && !cancelled()\n",
                "    if: always()\n",
            )

        self._fail(mutate_scratch(mut), "cleanup.if")

    def test_cleanup_needs_removed(self) -> None:
        def mut(t: str) -> str:
            return t.replace("    needs: fast\n", "")

        self._fail(mutate_scratch(mut), "cleanup.needs")

    def test_tip_comparison_if_false(self) -> None:
        def mut(t: str) -> str:
            return t.replace(
                '          if [[ "${tip}" != "${sha}" ]]; then\n',
                "          if false; then\n",
            )

        self._fail(mutate_scratch(mut), "tip")

    def test_tip_comparison_commented_out(self) -> None:
        def mut(t: str) -> str:
            return t.replace(
                '          if [[ "${tip}" != "${sha}" ]]; then\n'
                '            echo "SCRATCH_CLEANUP_SKIP tip!=sha (newer push survives) tip=${tip} sha=${sha}"\n'
                '            echo "SCRATCH_CLEANUP_SKIP tip_mismatch" >> "$GITHUB_STEP_SUMMARY"\n'
                "            exit 0\n"
                "          fi\n",
                '          # if [[ "${tip}" != "${sha}" ]]; then\n'
                '          #   echo "SCRATCH_CLEANUP_SKIP tip!=sha tip=${tip} sha=${sha}"\n'
                "          #   exit 0\n"
                "          # fi\n",
            )

        self._fail(mutate_scratch(mut), "tip")

    def test_tip_comparison_inverted(self) -> None:
        """ADJ-5: inverted == must fail."""

        def mut(t: str) -> str:
            return t.replace(
                '          if [[ "${tip}" != "${sha}" ]]; then\n',
                '          if [[ "${tip}" == "${sha}" ]]; then\n',
            )

        self._fail(mutate_scratch(mut), "tip")

    def test_tip_mismatch_exit_0_removed(self) -> None:
        """ADJ-5: mismatch branch without exit 0 must fail."""

        def mut(t: str) -> str:
            return t.replace(
                '            echo "SCRATCH_CLEANUP_SKIP tip_mismatch" >> "$GITHUB_STEP_SUMMARY"\n'
                "            exit 0\n"
                "          fi\n",
                '            echo "SCRATCH_CLEANUP_SKIP tip_mismatch" >> "$GITHUB_STEP_SUMMARY"\n'
                "          fi\n",
            )

        self._fail(mutate_scratch(mut), "exit 0")

    def test_tip_reassigned_from_sha(self) -> None:
        """B-2: tip=\"${sha}\" between gh api fetch and tip!=sha must fail."""

        def mut(t: str) -> str:
            return t.replace(
                '          echo "SCRATCH_CLEANUP tip=${tip}"\n\n'
                '          if [[ "${tip}" != "${sha}" ]]; then\n',
                '          echo "SCRATCH_CLEANUP tip=${tip}"\n'
                '          tip="${sha}"\n\n'
                '          if [[ "${tip}" != "${sha}" ]]; then\n',
            )

        self._fail(mutate_scratch(mut), "tip")

    # --- AC-7 clean failures ---

    def test_malformed_yaml(self) -> None:
        root = make_tree(scratch_text="name: scratch-ci\njobs: [\n")
        self._td = root
        cp = run_validator(root)
        self.assertEqual(cp.returncode, 1)
        self.assertIn("SCRATCH_CI_VALIDATE FAIL:", cp.stderr)
        self.assertNotIn("Traceback", cp.stderr)

    def test_missing_scratch_file(self) -> None:
        root = make_tree()
        (root / ".github" / "workflows" / "scratch-ci.yml").unlink()
        self._fail(root, "missing file")

    def test_missing_root_dir(self) -> None:
        """ADJ-6: --root pointing at missing directory."""
        missing = Path(tempfile.mkdtemp()) / "does-not-exist"
        cp = run_validator(missing)
        self.assertEqual(cp.returncode, 1)
        self.assertIn("SCRATCH_CI_VALIDATE FAIL:", cp.stderr)
        self.assertNotIn("Traceback", cp.stderr)

    def test_wrong_type_root(self) -> None:
        """ADJ-6: YAML root wrong type → FAIL, no traceback."""
        root = make_tree(scratch_text="- just\n- a\n- list\n")
        self._fail(root, "expected mapping")


def expected_min_tests() -> int:
    return EXPECTED_MIN_TESTS


if __name__ == "__main__":
    # Sanity: fail loud if suite shrinks below the CI floor.
    loader = unittest.defaultTestLoader
    suite = loader.loadTestsFromModule(sys.modules[__name__])
    count = suite.countTestCases()
    if count < EXPECTED_MIN_TESTS:
        print(
            f"EXPECTED_MIN_TESTS={EXPECTED_MIN_TESTS} but discovered {count}",
            file=sys.stderr,
        )
        raise SystemExit(2)
    raise SystemExit(unittest.main())
