#Requires -Modules Pester
BeforeAll {
    $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "../..")).Path
    . (Join-Path $PSScriptRoot "WinHarnessFinalNewline.ps1")
    . (Join-Path $PSScriptRoot "WinHarnessMergeBase.ps1")
}

Describe "PR diff final newlines (R8)" {
    It "every text file in diff against main ends with newline" {
        { Test-CiHarnessPrDiffPathsEndWithNewline -RepoRoot $repoRoot } | Should -Not -Throw
    }
    It "detects stripped final newline on a temp file" {
        $tmpRoot = if ([string]::IsNullOrWhiteSpace($env:TEMP)) { '/tmp' } else { $env:TEMP }
        $tmp = Join-Path $tmpRoot "win-harness-nl-test.txt"
        Set-Content -LiteralPath $tmp -Value 'x' -NoNewline -Encoding utf8
        Test-CiHarnessTextFileEndsWithNewline -Path $tmp | Should -Be $false
        Remove-Item -LiteralPath $tmp -Force
    }
    It "fails when merge base commit does not resolve" {
        { Test-CiHarnessPrDiffPathsEndWithNewline -RepoRoot $repoRoot -MergeBaseCommit '0000000000000000000000000000000000000000' } |
            Should -Throw '*merge base missing*'
    }
    It "uses the same named merge base in code and tests" {
        Get-CiHarnessPrMergeBaseCommit | Should -Be '0af6267abfe993dccb9369e08ddf2e0fd16df162'
    }
    It "uses full git diff name list without truncation (G11)" {
        $path = Join-Path $PSScriptRoot 'WinHarnessFinalNewline.ps1'
        $text = Get-Content -LiteralPath $path -Raw
        $text | Should -Not -Match 'diff --name-only[^\n]*Select-Object\s+-First'
    }
}

Describe "PR diff final newlines end-to-end on real git repo (R9-3)" {
    BeforeAll {
        function New-CiNewlineTestRepo {
            param([string]$Root)
            New-Item -ItemType Directory -Path $Root -Force | Out-Null
            & git -C $Root init -q
            if ($LASTEXITCODE -ne 0) { throw "git init failed" }
            [System.IO.File]::WriteAllBytes((Join-Path $Root 'base.txt'), [System.Text.Encoding]::UTF8.GetBytes("base`n"))
            & git -C $Root add base.txt
            & git -C $Root -c user.name=t -c user.email=t@t commit -q -m "base"
            if ($LASTEXITCODE -ne 0) { throw "git base commit failed" }
            $baseSha = (& git -C $Root rev-parse HEAD).Trim()
            return $baseSha
        }
    }

    It "throws on diffed file without final newline and passes when newline is present" {
        $repo = Join-Path $TestDrive 'nl-single'
        $base = New-CiNewlineTestRepo -Root $repo
        [System.IO.File]::WriteAllBytes((Join-Path $repo 'a.txt'), [System.Text.Encoding]::UTF8.GetBytes("ok`n"))
        & git -C $repo add a.txt
        & git -C $repo -c user.name=t -c user.email=t@t commit -q -m "with newline"
        { Test-CiHarnessPrDiffPathsEndWithNewline -RepoRoot $repo -MergeBaseCommit $base } | Should -Not -Throw

        [System.IO.File]::WriteAllBytes((Join-Path $repo 'b.txt'), [System.Text.Encoding]::UTF8.GetBytes("no-nl"))
        & git -C $repo add b.txt
        & git -C $repo -c user.name=t -c user.email=t@t commit -q -m "missing newline"
        { Test-CiHarnessPrDiffPathsEndWithNewline -RepoRoot $repo -MergeBaseCommit $base } |
            Should -Throw '*CI_FINAL_NEWLINE missing*'
    }

    It "throws when only the last of 5 diffed files lacks a final newline (G24)" {
        $repo = Join-Path $TestDrive 'nl-five'
        $base = New-CiNewlineTestRepo -Root $repo
        foreach ($name in @('01.txt', '02.txt', '03.txt', '04.txt')) {
            [System.IO.File]::WriteAllBytes((Join-Path $repo $name), [System.Text.Encoding]::UTF8.GetBytes("ok`n"))
        }
        [System.IO.File]::WriteAllBytes((Join-Path $repo '05.txt'), [System.Text.Encoding]::UTF8.GetBytes("missing"))
        & git -C $repo add 01.txt 02.txt 03.txt 04.txt 05.txt
        & git -C $repo -c user.name=t -c user.email=t@t commit -q -m "five files"
        { Test-CiHarnessPrDiffPathsEndWithNewline -RepoRoot $repo -MergeBaseCommit $base } |
            Should -Throw '*CI_FINAL_NEWLINE missing*05.txt*'
    }

    It "throws on a diffed text file missing newline among passing files (G25)" {
        $repo = Join-Path $TestDrive 'nl-mixed'
        $base = New-CiNewlineTestRepo -Root $repo
        [System.IO.File]::WriteAllBytes((Join-Path $repo 'p1.txt'), [System.Text.Encoding]::UTF8.GetBytes("line1`n"))
        [System.IO.File]::WriteAllBytes((Join-Path $repo 'bad.txt'), [System.Text.Encoding]::UTF8.GetBytes("broken"))
        [System.IO.File]::WriteAllBytes((Join-Path $repo 'p2.txt'), [System.Text.Encoding]::UTF8.GetBytes("line2`n"))
        & git -C $repo add p1.txt bad.txt p2.txt
        & git -C $repo -c user.name=t -c user.email=t@t commit -q -m "mixed"
        { Test-CiHarnessPrDiffPathsEndWithNewline -RepoRoot $repo -MergeBaseCommit $base } |
            Should -Throw '*CI_FINAL_NEWLINE missing*bad.txt*'
    }

    It "enforces final newline check when file is otherwise valid (G26)" {
        $repo = Join-Path $TestDrive 'nl-enforce'
        $base = New-CiNewlineTestRepo -Root $repo
        [System.IO.File]::WriteAllBytes((Join-Path $repo 'only.txt'), [System.Text.Encoding]::UTF8.GetBytes("valid-text-no-eol"))
        & git -C $repo add only.txt
        & git -C $repo -c user.name=t -c user.email=t@t commit -q -m "only"
        { Test-CiHarnessPrDiffPathsEndWithNewline -RepoRoot $repo -MergeBaseCommit $base } |
            Should -Throw '*CI_FINAL_NEWLINE missing*only.txt*'
    }

    It "throws on empty diff when HEAD equals merge base" {
        $repo = Join-Path $TestDrive 'nl-empty'
        $base = New-CiNewlineTestRepo -Root $repo
        { Test-CiHarnessPrDiffPathsEndWithNewline -RepoRoot $repo -MergeBaseCommit $base } |
            Should -Throw '*empty diff*'
    }

    It "throws when RepoRoot is not a git repository" {
        $notRepo = Join-Path $TestDrive 'nl-not-a-repo'
        New-Item -ItemType Directory -Path $notRepo -Force | Out-Null
        { Test-CiHarnessPrDiffPathsEndWithNewline -RepoRoot $notRepo -MergeBaseCommit '0af6267abfe993dccb9369e08ddf2e0fd16df162' } |
            Should -Throw '*CI_FINAL_NEWLINE*'
    }

    It "throws exact message when git diff fails after merge base resolves (R10-3, B3, GM03)" {
        $repo = Join-Path $TestDrive 'nl-diff-fail'
        $base = New-CiNewlineTestRepo -Root $repo
        [System.IO.File]::WriteAllBytes((Join-Path $repo 'f.txt'), [System.Text.Encoding]::UTF8.GetBytes("ok`n"))
        & git -C $repo add f.txt
        & git -C $repo -c user.name=t -c user.email=t@t commit -q -m "f"

        $bin = Join-Path $TestDrive 'git-bin'
        New-Item -ItemType Directory -Path $bin -Force | Out-Null
        $realGit = (Get-Command git -CommandType Application | Select-Object -First 1).Source
        $wrapper = Join-Path $bin 'git'
        $wrapperBody = @"
#!/usr/bin/env bash
REAL='$realGit'
for a in "`$@"; do
  if [[ "`$a" == "--name-only" ]]; then
    echo "forced git diff failure" >&2
    exit 17
  fi
done
exec "`$REAL" "`$@"
"@
        Set-Content -LiteralPath $wrapper -Value $wrapperBody -Encoding utf8NoBOM
        & chmod +x $wrapper

        $oldPath = $env:PATH
        try {
            $env:PATH = "$bin$([System.IO.Path]::PathSeparator)$oldPath"
            $null = & $wrapper -C $repo diff --name-only --diff-filter=d "${base}...HEAD" 2>&1
            $rc = $LASTEXITCODE
            $rc | Should -Be 17
            $expected = "CI_FINAL_NEWLINE git diff failed rc=$rc"
            { Test-CiHarnessPrDiffPathsEndWithNewline -RepoRoot $repo -MergeBaseCommit $base } |
                Should -Throw -ExpectedMessage $expected
        }
        finally {
            $env:PATH = $oldPath
        }
    }

    It "skips binary files without a final newline" {
        $repo = Join-Path $TestDrive 'nl-binary'
        $base = New-CiNewlineTestRepo -Root $repo
        [byte[]]$binBytes = @(0x89, 0x50, 0x4E, 0x47, 0x00, 0x01, 0x02, 0xFF)
        [System.IO.File]::WriteAllBytes((Join-Path $repo 'img.bin'), $binBytes)
        & git -C $repo add img.bin
        & git -C $repo -c user.name=t -c user.email=t@t commit -q -m "binary"
        { Test-CiHarnessPrDiffPathsEndWithNewline -RepoRoot $repo -MergeBaseCommit $base } | Should -Not -Throw
    }
}
