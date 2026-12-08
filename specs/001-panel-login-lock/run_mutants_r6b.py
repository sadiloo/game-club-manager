#!/usr/bin/env python3
"""Repo-root-portable mutant runner for specs/001-panel-login-lock (r6b)."""
import argparse
import os
import re
import subprocess
import sys
import uuid
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[2]
OP = "src/GameClub.Server/Operator/"
T = OP + "LoginAttemptTracker.cs"
A = OP + "OperatorAuthService.cs"
U = OP + "OperatorLoginUsername.cs"
P = OP + "PanelLoginLockPolicy.cs"
AD = OP + "PanelLoginLockAdminService.cs"
ST = OP + "PanelLoginIpLockSettingsService.cs"

TOPIC_FILTER = "FullyQualifiedName~LoginAttemptTrackerTests|FullyQualifiedName~PanelLoginLockTests"

FIND_SKIP = (
    "                ExpireLockIfNeeded(candidate, now);\n"
    "                if (IsActivelyLocked(candidate, now))\n"
    "                {\n"
    "                    continue;\n"
    "                }"
)
EVICT_LOCK = (
    "                if (IsActivelyLocked(candidate, now))\n"
    "                {\n"
    "                    return false;\n"
    "                }"
)
HELD = "&& (gateRef.HoldCount > 0 || gateRef.Semaphore.CurrentCount == 0))\n            {\n                continue;"
HASH = "Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(NormalizeForLoginLookup(username))))"
ROLE = "context.Role is not UserRole.Manager and not UserRole.Owner"

D4_ORIG = """        if (userOutcome == LoginAttemptTracker.FailureResult.NewlyLocked && user is not null)
        {
            await audit.AppendAsync(
                "user.login_locked",
                new
                {
                    userId = user.Id,
                    username = user.Username,
                    lockedUntilUtc = tracker.GetState(username, now).LockedUntilUtc!.Value.UtcDateTime,
                },
                ct).ConfigureAwait(false);
        }"""

D4_MUT = D4_ORIG + """
        else if (userOutcome == LoginAttemptTracker.FailureResult.NewlyLocked)
        {
            await audit.AppendAsync(
                "user.login_locked",
                new
                {
                    username,
                    lockedUntilUtc = tracker.GetState(username, now).LockedUntilUtc!.Value.UtcDateTime,
                },
                ct).ConfigureAwait(false);
        }"""

B2_ORIG = """        if (!_byClientIp.ContainsKey(key))
        {
            EnsureClientIpMapCapacity(key, now);
            if (_byClientIp.Count >= MaxClientIpEntries && !_byClientIp.ContainsKey(key))
            {
                return FailureResult.NotTrackedCapacityFull;
            }
        }"""

B2_MUT = "        EnsureClientIpMapCapacity(key, now);"

O5A_ORIG = """        await db.SaveChangesAsync(ct);
        policyState.Apply(PanelLoginClientIpThresholds.FromEntity(row));"""

O5A_MUT = """        policyState.Apply(PanelLoginClientIpThresholds.FromEntity(row));
        await db.SaveChangesAsync(ct);"""

O5B_ORIG = """        var before = tracker.GetClientIpState(clientIp, now);

        if (before.IsLocked)"""

O5B_MUT = """        var before = tracker.GetClientIpState(clientIp, now);
        tracker.ClearClientIp(clientIp, now);

        if (before.IsLocked)"""

MUTANTS = [
    ("K2", "hash only when >64 chars", "FullyQualifiedName~LoginAttemptTrackerTests",
     [(U, HASH, "(NormalizeForLoginLookup(username).Length <= 64 ? NormalizeForLoginLookup(username) : " + HASH + ")", 0, 1)]),
    ("E2", "client-IP eviction may evict active lock", "FullyQualifiedName~LoginAttemptTrackerTests",
     [(T, FIND_SKIP, "                ExpireLockIfNeeded(candidate, now);", 1, 2),
      (T, EVICT_LOCK, "                if (candidate is null)\n                {\n                    return false;\n                }", 1, 2)]),
    ("E3", "capacity full -> MayVerify", "FullyQualifiedName~capacity_full_active_locks_real_operator_good_pin_returns_401|FullyQualifiedName~login_uses_connection_remote_ip_not_x_forwarded_for_header",
     [(T, "return VerifyReservation.NotTrackableCapacityFull;", "return VerifyReservation.MayVerify;", 0, 1)]),
    ("M11a", "capacity-full path no dummy hash", "FullyQualifiedName~capacity_full_unknown_user_verifies_exactly_one_dummy_hash",
     [(A, "VerifyPinHash(DummyUser, DummyPinHash, pin);", "/*K*/", 0, 2)]),
    ("E5", "username finder evicts held gates", "FullyQualifiedName~username_eviction_never_evicts_entry_whose_gate_is_held",
     [(T, HELD, "&& gateRef is null)\n            {\n                continue;", 0, 2)]),
    ("D4", "unknown-username lock writes user.login_locked audit row", "FullyQualifiedName~unknown_username_locked_writes_no_user_login_audit_row",
     [(A, D4_ORIG, D4_MUT, 0, 1)]),
    ("R1", "admin svc: Owner dropped", "PanelLoginLock=R6bR4",
     [(AD, ROLE, "context.Role is not UserRole.Manager", 0, 1)]),
    ("R2", "admin svc: Manager dropped", "PanelLoginLock=R6bR4",
     [(AD, ROLE, "context.Role is not UserRole.Owner", 0, 1)]),
    ("R3", "admin svc: Operator allowed (no check)", "PanelLoginLock=R6bR4",
     [(AD, ROLE, "false", 0, 1)]),
    ("R4", "settings svc PUT: Owner dropped", "PanelLoginLock=R6bR4",
     [(ST, ROLE, "context.Role is not UserRole.Manager", 0, 1)]),
    ("R5", "settings svc PUT: Manager dropped", "PanelLoginLock=R6bR4",
     [(ST, ROLE, "context.Role is not UserRole.Owner", 0, 1)]),
    ("R6", "settings svc PUT: Operator allowed", "PanelLoginLock=R6bR4",
     [(ST, ROLE, "false", 0, 1)]),
    ("B2r", "revert R2 client-IP post-eviction capacity check", "FullyQualifiedName~client_ip_cap_full_of_active_locks_returns_not_tracked_capacity_full_and_keeps_oldest_lock",
     [(T, B2_ORIG, B2_MUT, 0, 1)]),
    ("O5a", "revert R5 settings PUT memory-apply before save", "PanelLoginLock=R6bR5",
     [(ST, O5A_ORIG, O5A_MUT, 0, 1)]),
    ("O5b", "revert R5 unlock clear before audit save", "PanelLoginLock=R6bR5",
     [(AD, O5B_ORIG, O5B_MUT, 0, 1)]),
    ("T2", "429 message replaced with English stub", "PanelLoginLock=R6bR8",
     [(P, 'return $"ورود موقتاً امکان‌پذیر نیست. لطفاً {ToPersianDigits(minutes)} دقیقهٔ دیگر دوباره تلاش کنید یا با مدیر تماس بگیرید.";', 'return "Account locked.";', 0, 1)]),
]


def run_cmd(cmd, log_path, extra_env=None):
    env = dict(os.environ)
    env["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1"
    if extra_env:
        env.update(extra_env)
    proc = subprocess.run(cmd, cwd=REPO_ROOT, env=env, capture_output=True, text=True)
    Path(log_path).write_text((proc.stdout or "") + (proc.stderr or ""), encoding="utf-8")
    return proc.returncode


def psql(sql):
    env = dict(os.environ, PGPASSWORD="gameclub")
    subprocess.run(
        ["psql", "-h", "127.0.0.1", "-p", "55432", "-U", "gameclub", "-d", "postgres", "-tAc", sql],
        env=env,
        capture_output=True,
        text=True,
        check=False,
    )


def build_tests(log_path):
    return run_cmd(
        ["dotnet", "build", "tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj", "-c", "Release", "-f", "net10.0", "-nologo", "-v", "q"],
        log_path,
    )


def run_tests(flt, log_path):
    db = f"gameclub_test_mut_{uuid.uuid4().hex[:10]}"
    psql(f"CREATE DATABASE {db};")
    conn = f"Host=localhost;Port=55432;Database={db};Username=gameclub;Password=gameclub"
    assert "Port=55432" in conn
    try:
        return run_cmd(
            ["dotnet", "test", "tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj", "-c", "Release", "-f", "net10.0", "--no-build", "--nologo", "--filter", flt],
            log_path,
            extra_env={"GAMECLUB_TEST_DATABASE": conn},
        )
    finally:
        psql(f"DROP DATABASE IF EXISTS {db} WITH (FORCE);")


def parse_failures(log_path):
    text = Path(log_path).read_text(encoding="utf-8")
    failed = sorted(set(re.findall(r"^\s*Failed (GameClub\.Server\.Tests\.\S+)", text, re.M)))
    summ = [line.strip() for line in text.splitlines() if line.strip().startswith(("Passed!", "Failed!"))]
    return failed, (summ[-1] if summ else "NO SUMMARY")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--log-dir", default="/tmp/panellock-ab-mutants")
    parser.add_argument("only", nargs="*")
    args = parser.parse_args()

    log_dir = Path(args.log_dir)
    log_dir.mkdir(parents=True, exist_ok=True)
    summary_path = log_dir / "summary.txt"

    files_all = (T, A, U, P, AD, ST)
    orig = {f: (REPO_ROOT / f).read_text(encoding="utf-8") for f in files_all}

    # Baseline GREEN build + run
    if build_tests(log_dir / "GREEN-build.log") != 0:
        print("Baseline build failed", file=sys.stderr)
        return 1
    green_rc = run_tests(TOPIC_FILTER, log_dir / "GREEN-topic.log")
    _, green_summ = parse_failures(log_dir / "GREEN-topic.log")
    lines = [f"GREEN rc={green_rc} :: {green_summ}"]
    print(lines[-1], flush=True)
    if green_rc != 0:
        summary_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
        return 1

    all_killed = True
    for mid, desc, flt, edits in MUTANTS:
        if args.only and mid not in args.only:
            continue
        mutated = dict(orig)
        inject_err = None
        for rel, old, new, nth, cnt in edits:
            actual = mutated[rel].count(old)
            if actual != cnt:
                inject_err = f"{mid} INJECT_FAIL {rel} count={actual} expected={cnt}"
                break
            idx = -1
            for _ in range(nth + 1):
                idx = mutated[rel].index(old, idx + 1)
            mutated[rel] = mutated[rel][:idx] + new + mutated[rel][idx + len(old):]
        if inject_err:
            lines.append(inject_err)
            print(inject_err, flush=True)
            all_killed = False
            continue

        try:
            for rel, content in mutated.items():
                (REPO_ROOT / rel).write_text(content, encoding="utf-8")
            brc = build_tests(log_dir / f"{mid}-build.log")
            if brc != 0:
                lines.append(f"{mid} BUILD_FAIL ({desc})")
                print(lines[-1], flush=True)
                all_killed = False
                continue
            trc = run_tests(flt, log_dir / f"{mid}-RED.log")
            failed, summ = parse_failures(log_dir / f"{mid}-RED.log")
            verdict = "KILLED" if (trc != 0 and failed) else "SURVIVED"
            if verdict != "KILLED":
                all_killed = False
            short_failed = [f.split(".")[-1] for f in failed[:4]]
            line = f"{mid} {verdict} rc={trc} ({desc}) :: {summ} | killed_by={short_failed}"
            lines.append(line)
            print(line, flush=True)
        finally:
            for rel, content in orig.items():
                (REPO_ROOT / rel).write_text(content, encoding="utf-8")

    # Restore clean build after mutations
    build_tests(log_dir / "FINAL-build.log")
    summary_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return 0 if all_killed else 2


if __name__ == "__main__":
    sys.exit(main())
