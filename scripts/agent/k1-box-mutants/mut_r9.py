def r9(S, D, G, W):
    PP = G + 'InternetFirewallProgramPath.cs'
    PH = W + 'tests/GameClub.Kiosk.Core.Tests/DriftCapturePesterHost.cs'
    CI = W + '.github/workflows/ci.yml'
    RL = W + 'tests/GameClub.Kiosk.Core.Tests/InternetFirewallDriftBoxMutantRedLogTests.cs'
    return [
('PP1_no_slash_replace', PP, "        trimmed = trimmed.Replace('/', '\\\\');\n", "\n"),
('PP2_no_dotdot_collapse', PP, "        trimmed = CollapseDotDotSegments(trimmed);\n", "\n"),
('PP3_no_trailing_sep_trim', PP, "        trimmed = TrimTrailingPathSeparators(trimmed);\n", "\n"),
('PP4_no_trailing_dots_spaces', PP, "        trimmed = TrimTrailingDotsAndSpaces(trimmed);\n", "\n"),
('PP5_no_env_expand', PP, "        trimmed = ExpandPercentEnvironment(trimmed);\n", "\n"),
('PP6_getfullpath_back', PP, "        trimmed = TrimTrailingDotsAndSpaces(trimmed);\n        return trimmed;", "        trimmed = TrimTrailingDotsAndSpaces(trimmed);\n        return System.IO.Path.GetFullPath(trimmed);"),
('PP7_dotdot_no_pop', PP, "                    stack.RemoveAt(stack.Count - 1);", "                    ;"),
('PP8_unc_root_dropped', PP, "            root = path.Substring(0, third + 1);", "            root = \"\";"),
('SIM1_tcp_inplace_no_address_filter', S, "        sb.AppendLine(\n            $\"Set-NetFirewallAddressFilter -AssociatedNetFirewallRule $__gcmRule -RemoteAddress {InternetFirewallPowerShellLiteral.RemoteAddressArgument(rule.RemoteAddress)} -ErrorAction Stop\");\n    }\n}", "    }\n}"),
('SIM2_inplace_update_emits_nothing', S, "                foreach (var line in BuildInPlaceRuleUpdateLines(op.Rule))\n                {\n                    AppendLine(line);\n                }", "                AppendLine(\"# in-place skipped\");"),
('SIM3_inplace_set_rule_enabled_false', S, "        var enabled = rule.Enabled ? \"True\" : \"False\";", "        var enabled = \"False\";"),
('SPLIT1_flush_drops_triggering_line', S, "                FlushChunk();\n                EnsureChunkHeader();\n            }\n\n            chunk.AppendLine(line);", "                FlushChunk();\n                EnsureChunkHeader();\n                return;\n            }\n\n            chunk.AppendLine(line);"),
('PROBE1_waitforexit_unchecked', PH, "            if (!p.WaitForExit(15_000))", "            _ = p.WaitForExit(15_000);\n            if (System.Environment.ProcessId < 0)"),
('PROBE2_no_kill_on_timeout', PH, "                    p.Kill(entireProcessTree: true);\n                }\n                catch\n                {\n                    // best effort", "                    _ = p;\n                }\n                catch\n                {\n                    // best effort"),
('PROBE3_no_resolve_cache', PH, "        if (string.IsNullOrWhiteSpace(overridePath) && _resolvedPowerShell is not null)", "        if (false && _resolvedPowerShell is not null)"),
('GUARD1_ci_windows_filter_drops_mutantred', CI, "&FullyQualifiedName!~GameClub.Shell.Windows.IntegrationTests&Category!=MutantRed\"", "&FullyQualifiedName!~GameClub.Shell.Windows.IntegrationTests\""),
('GUARD2_ci_ubuntu_filter_drops_mutantred', CI, "--filter \"Category=PcInternetFirewall&Category!=MutantRed\"", "--filter \"Category=PcInternetFirewall\""),
('GUARD3_redlog_class_pcinternet_trait_back', RL, "[Trait(\"Category\", \"MutantRed\")]\n[Collection", "[Trait(\"Category\", \"PcInternetFirewall\")]\n[Trait(\"Category\", \"MutantRed\")]\n[Collection"),
    ]
