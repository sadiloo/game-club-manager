#!/usr/bin/env python3
"""Repo-root-portable mutant runner for specs/001-panel-login-lock (r7)."""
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

# r7: remove per-IP decision gate (RF3)
RF3_ORIG = """        var gateRef = _clientIpGates.GetOrAdd(key, static _ => new GateRef());
        try
        {
            await gateRef.Semaphore.WaitAsync(ct).ConfigureAwait(false);
        }
        catch
        {
            TryRemoveIdleClientIpGate(key);
            throw;
        }

        Interlocked.Increment(ref gateRef.HoldCount);
        return new ClientIpGate(this, key, gateRef);"""

RF3_MUT = """        return NullGate.Instance;"""

# r7: reverse IP eviction ordinal tie-break (M28b) — second CompareOrdinal in FindOldestEvictableClientIp
M28B_ORIG = """                if (at < oldestAt
                    || (at == oldestAt
                        && oldestKey is not null
                        && string.CompareOrdinal(candidateKey, oldestKey) < 0)
                    || (at == oldestAt && oldestKey is null))
                {
                    oldestAt = at;
                    oldestKey = candidateKey;
                }"""

M28B_MUT = """                if (at < oldestAt
                    || (at == oldestAt
                        && oldestKey is not null
                        && string.CompareOrdinal(candidateKey, oldestKey) > 0)
                    || (at == oldestAt && oldestKey is null))
                {
                    oldestAt = at;
                    oldestKey = candidateKey;
                }"""

# W1: restore gap rule instead of sliding trim
W1_ORIG = """            entry.FailureTimes ??= new List<DateTimeOffset>();
            TrimClientIpFailureTimes(entry, now, policy);

            entry.FailureTimes.Add(now);
            entry.FailureCount = entry.FailureTimes.Count;"""

W1_MUT = """            if (entry.LastFailureAt != default && now - entry.LastFailureAt >= policy.FailureWindow)
            {
                entry.FailureCount = 0;
                entry.FailureTimes?.Clear();
            }

            entry.FailureTimes ??= new List<DateTimeOffset>();
            entry.FailureTimes.Add(now);
            entry.FailureCount = entry.FailureTimes.Count;"""

# W2: age exactly window still counts (>= becomes >)
W2_ORIG = "            if (now - entry.FailureTimes[i] >= window)"
W2_MUT = "            if (now - entry.FailureTimes[i] > window)"

# W3: age window-1s not counted (flip: treat age > window-1s as aged) — use > (window - 1s)
W3_ORIG = "            if (now - entry.FailureTimes[i] >= window)"
W3_MUT = "            if (now - entry.FailureTimes[i] >= window - TimeSpan.FromSeconds(1))"

# W4: never drop old failures
W4_ORIG = """            if (now - entry.FailureTimes[i] >= window)
            {
                continue;
            }

            entry.FailureTimes[kept++] = entry.FailureTimes[i];"""

W4_MUT = """            entry.FailureTimes[kept++] = entry.FailureTimes[i];"""

# N1 revert: capacity full -> dummy hash + 401
N1_ORIG = """            // Clarification 12: a full username table never blocks a correct PIN and never 500s.
            // Verify without tracking the name; wrong PIN still counts against the client IP.
            if (reservation is LoginAttemptTracker.VerifyReservation.NotTrackableCapacityFull)
            {
                if (user is null)
                {
                    VerifyPinHash(DummyUser, DummyPinHash, pin);
                    await RecordFailuresAfterWrongPinAsync(user, username, remoteIp, now, ct).ConfigureAwait(false);
                    EnsureNotLockedOrThrow(username, remoteIp, now);
                    ThrowInvalidLogin();
                }

                var capacityResult = VerifyPinHash(user, user.PinHash, pin);
                if (capacityResult == PasswordVerificationResult.Failed)
                {
                    await RecordFailuresAfterWrongPinAsync(user, username, remoteIp, now, ct).ConfigureAwait(false);
                    EnsureNotLockedOrThrow(username, remoteIp, now);
                    ThrowInvalidLogin();
                }

                EnsureNotLockedOrThrow(username, remoteIp, now);
                context.UserId = user.Id;
                context.Role = user.Role;
                return user;
            }"""

N1_MUT = """            if (reservation is LoginAttemptTracker.VerifyReservation.NotTrackableCapacityFull)
            {
                VerifyPinHash(DummyUser, DummyPinHash, pin);
                ThrowInvalidLogin();
            }"""

# N1b: wrong PIN at capacity not counted against IP (skip RecordFailures in capacity path)
N1B_ORIG = """                if (capacityResult == PasswordVerificationResult.Failed)
                {
                    await RecordFailuresAfterWrongPinAsync(user, username, remoteIp, now, ct).ConfigureAwait(false);
                    EnsureNotLockedOrThrow(username, remoteIp, now);
                    ThrowInvalidLogin();
                }"""

N1B_MUT = """                if (capacityResult == PasswordVerificationResult.Failed)
                {
                    ThrowInvalidLogin();
                }"""

# O3 mapping removed
O3_ORIG = """        if (address.IsIPv4MappedToIPv6)
        {
            return address.MapToIPv4().ToString();
        }

        return address.ToString();"""

O3_MUT = """        return address.ToString();"""

# G1: isCurrentClient always false
ICC_ORIG = """                IsCurrentClient = callerKey.Length > 0
                    && string.Equals(r.ClientIp, callerKey, StringComparison.Ordinal),"""
ICC_MUT = """                IsCurrentClient = false,"""

# R7/R8 re-add members
R7_ORIG = "    public const int MaxEntries = PanelLoginLockPolicy.MaxTrackerEntries;\n"
R7_MUT = "    public const int MaxEntries = PanelLoginLockPolicy.MaxTrackerEntries;\n    public const int MaxTrackableUsernameLength = 64;\n"

R8_ORIG = "    public static int RetryAfterSeconds(DateTimeOffset now, DateTimeOffset lockedUntilUtc)\n"
R8_MUT = """    public void RegisterClientIpSuccess(IPAddress? clientIp, DateTimeOffset now)
    {
        if (!IsTrackableClientIp(clientIp))
        {
            return;
        }

        var key = NormalizeClientIp(clientIp);
        if (_byClientIp.TryGetValue(key, out var entry))
        {
            lock (entry)
            {
                ExpireLockIfNeeded(entry, now);
                if (IsActivelyLocked(entry, now))
                {
                    return;
                }

                entry.FailureCount = 0;
                entry.LastFailureAt = default;
                entry.LockedUntilUtc = null;
                entry.FailureTimes?.Clear();
            }
        }
    }

    public static int RetryAfterSeconds(DateTimeOffset now, DateTimeOffset lockedUntilUtc)
"""

MUTANTS = [
    ("RF3", "per-IP decision gate removed", "FullyQualifiedName~parallel_distinct_usernames_one_ip_allows_at_most_ip_wrong_limit_hash_verifies",
     [(T, RF3_ORIG, RF3_MUT, 0, 1)]),
    ("M28b", "IP eviction tie-break reversed", "FullyQualifiedName~client_ip_eviction_equal_last_failure_evicts_ordinal_smallest_unlocked_key",
     [(T, M28B_ORIG, M28B_MUT, 1, 2)]),
    ("W1", "gap rule restored for IP", "PanelLoginLock=R7N7",
     [(T, W1_ORIG, W1_MUT, 0, 1)]),
    ("W2", "age exactly window still counts", "FullyQualifiedName~client_ip_sliding_19_at_t0_plus_one_at_exactly_15m00_does_not_lock|FullyQualifiedName~http_client_ip_sliding_19_at_t0_plus_one_at_15m00_returns_401",
     [(T, W2_ORIG, W2_MUT, 0, 1)]),
    ("W3", "age window-1s not counted", "FullyQualifiedName~client_ip_sliding_19_at_t0_plus_one_at_14m59s_locks|FullyQualifiedName~http_client_ip_sliding_19_at_t0_plus_one_at_14m59s_returns_429",
     [(T, W3_ORIG, W3_MUT, 0, 1)]),
    ("W4", "never drop old IP failures", "FullyQualifiedName~client_ip_sliding_20_failures_spaced_10_minutes_never_locks|FullyQualifiedName~http_client_ip_sliding_20_failures_spaced_10_minutes_never_locks",
     [(T, W4_ORIG, W4_MUT, 0, 1)]),
    ("N1", "capacity-full blocks correct PIN again", "FullyQualifiedName~capacity_full_active_locks_real_operator_good_pin_returns_200|FullyQualifiedName~capacity_full_correct_pin_issues_session_and_does_not_track_username",
     [(A, N1_ORIG, N1_MUT, 0, 1)]),
    ("N1b", "wrong PIN at capacity not counted against IP", "FullyQualifiedName~capacity_full_active_locks_real_operator_wrong_pin_returns_401_and_counts_ip",
     [(A, N1B_ORIG, N1B_MUT, 0, 1)]),
    ("O3", "IPv4-mapped normalisation removed", "PanelLoginLock=R7O3",
     [(T, O3_ORIG, O3_MUT, 0, 1)]),
    ("ICC", "isCurrentClient always false", "FullyQualifiedName~list_locked_client_ips_marks_is_current_client_for_caller_ip_only",
     [(AD, ICC_ORIG, ICC_MUT, 0, 1)]),
    ("R7", "re-add MaxTrackableUsernameLength", "FullyQualifiedName~tracker_has_no_public_max_trackable_username_length_or_register_client_ip_success",
     [(T, R7_ORIG, R7_MUT, 0, 1)]),
    ("R8", "re-add RegisterClientIpSuccess", "FullyQualifiedName~tracker_has_no_public_max_trackable_username_length_or_register_client_ip_success",
     [(T, R8_ORIG, R8_MUT, 0, 1)]),
    # keep r6b killers that still apply
    ("K2", "hash only when >64 chars", "FullyQualifiedName~LoginAttemptTrackerTests",
     [(U, HASH, "(NormalizeForLoginLookup(username).Length <= 64 ? NormalizeForLoginLookup(username) : " + HASH + ")", 0, 1)]),
    ("E2", "client-IP eviction may evict active lock", "FullyQualifiedName~LoginAttemptTrackerTests",
     [(T, FIND_SKIP, "                ExpireLockIfNeeded(candidate, now);", 1, 2),
      (T, EVICT_LOCK, "                if (candidate is null)\n                {\n                    return false;\n                }", 1, 2)]),
    ("E3", "capacity full -> MayVerify", "FullyQualifiedName~capacity_full_active_locks_real_operator_good_pin_returns_200|FullyQualifiedName~login_uses_connection_remote_ip_not_x_forwarded_for_header",
     [(T, "return VerifyReservation.NotTrackableCapacityFull;", "return VerifyReservation.MayVerify;", 0, 1)]),
    ("M11a", "capacity-full path no dummy hash", "FullyQualifiedName~capacity_full_unknown_user_verifies_exactly_one_dummy_hash",
     [(A, "VerifyPinHash(DummyUser, DummyPinHash, pin);", "/*K*/", 0, 2)]),
    ("E5", "username finder evicts held gates", "FullyQualifiedName~username_eviction_never_evicts_entry_whose_gate_is_held",
     [(T, HELD, "&& gateRef is null)\n            {\n                continue;", 0, 2)]),
    ("D4", "unknown-username lock writes user.login_locked audit row", "FullyQualifiedName~unknown_username_locked_writes_no_user_login_audit_row",
     [(A, D4_ORIG, D4_MUT, 0, 1)]),
    ("B2r", "revert client-IP post-eviction capacity check", "FullyQualifiedName~client_ip_cap_full_of_active_locks_returns_not_tracked_capacity_full_and_keeps_oldest_lock",
     [(T, B2_ORIG, B2_MUT, 0, 1)]),
    ("O5a", "settings PUT memory-apply before save", "PanelLoginLock=R6bR5",
     [(ST, O5A_ORIG, O5A_MUT, 0, 1)]),
    ("O5b", "unlock clear before audit save", "PanelLoginLock=R6bR5",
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
    psql(f'CREATE DATABASE "{db}";')
    conn = f"Host=localhost;Port=55432;Database={db};Username=gameclub;Password=gameclub"
    assert "Port=55432" in conn
    try:
        return run_cmd(
            ["dotnet", "test", "tests/GameClub.Server.Tests/GameClub.Server.Tests.csproj", "-c", "Release", "-f", "net10.0", "--no-build", "--nologo", "--filter", flt],
            log_path,
            extra_env={"GAMECLUB_TEST_DATABASE": conn},
        )
    finally:
        psql(f'DROP DATABASE IF EXISTS "{db}" WITH (FORCE);')


def parse_failures(log_path):
    text = Path(log_path).read_text(encoding="utf-8")
    failed = sorted(set(re.findall(r"^\s*Failed (GameClub\.Server\.Tests\.\S+)", text, re.M)))
    summ = [line.strip() for line in text.splitlines() if line.strip().startswith(("Passed!", "Failed!"))]
    return failed, (summ[-1] if summ else "NO SUMMARY")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--log-dir", default="/tmp/panellock-r7-mutants")
    parser.add_argument("only", nargs="*")
    args = parser.parse_args()

    log_dir = Path(args.log_dir)
    log_dir.mkdir(parents=True, exist_ok=True)
    summary_path = log_dir / "summary.txt"

    files_all = (T, A, U, P, AD, ST)
    orig = {f: (REPO_ROOT / f).read_text(encoding="utf-8") for f in files_all}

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
                inject_err = f"{mid} INJECT_FAIL {rel} count={actual} expected={cnt} ({desc})"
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

    build_tests(log_dir / "FINAL-build.log")
    summary_path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return 0 if all_killed else 2


if __name__ == "__main__":
    sys.exit(main())
