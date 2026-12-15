def extra(S, D, G):
    return [
('P2a_server_no_program_clear',S,'            "Set-NetFirewallApplicationFilter -AssociatedNetFirewallRule $__gcmRule -Program Any -ErrorAction Stop");','            "# removed");'),
('P2b_tcp_no_localport',S,'$"Set-NetFirewallPortFilter -AssociatedNetFirewallRule $__gcmRule -Protocol TCP -LocalPort {localPortTcp} -RemotePort {remotePortTcp} -ErrorAction Stop");','$"Set-NetFirewallPortFilter -AssociatedNetFirewallRule $__gcmRule -Protocol TCP -RemotePort {remotePortTcp} -ErrorAction Stop");'),
('P2c_dhcp_no_address_reset',S,'-LocalPort {localPort} -RemotePort {remotePort} -ErrorAction Stop");\n            sb.AppendLine(\n                $"Set-NetFirewallAddressFilter','-LocalPort {localPort} -RemotePort {remotePort} -ErrorAction Stop");\n            if (System.Environment.ProcessId < 0) sb.AppendLine(\n                $"Set-NetFirewallAddressFilter'),
('P2d_program_no_port_reset',S,'"Set-NetFirewallPortFilter -AssociatedNetFirewallRule $__gcmRule -Protocol Any -LocalPort Any -RemotePort Any -ErrorAction Stop");','"# removed");'),
('P2e_program_no_address_reset',S,'$"Set-NetFirewallAddressFilter -AssociatedNetFirewallRule $__gcmRule -RemoteAddress {InternetFirewallPowerShellLiteral.RemoteAddressArgument("Any")} -ErrorAction Stop");','"# removed");'),
('P2f_new_tcp_no_localport',S,'-Protocol TCP -LocalPort {localPortTcp} -RemoteAddress','-Protocol TCP -RemoteAddress'),
('P4a_dedup_case_sensitive',D,'var seenPrograms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);','var seenPrograms = new HashSet<string>(StringComparer.Ordinal);'),
('P4b_no_trailing_trim',G+'InternetFirewallProgramPath.cs','        while (trimmed.Length > 1\n','        while (false && trimmed.Length > 1\n'),
('P4c_no_dedup',D,'if (string.IsNullOrEmpty(program) || !seenPrograms.Add(program))','if (string.IsNullOrEmpty(program) || (seenPrograms.Add(program) && false))'),
('P4d_no_fullpath',G+'InternetFirewallProgramPath.cs','            return Path.GetFullPath(trimmed);','            return trimmed;'),
('RAm_array_as_scalar',G+'InternetFirewallPowerShellLiteral.cs','return "@(" + string.Join(",", Array.ConvertAll(parts, SingleQuoted)) + ")";','return SingleQuoted(string.Join(",", parts));'),
    ]
