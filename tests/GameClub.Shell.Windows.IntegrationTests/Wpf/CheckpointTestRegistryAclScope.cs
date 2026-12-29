#if NET48
using System;
using System.Security.AccessControl;
using System.Security.Principal;
using GameClub.Shell.Shell;
using Microsoft.Win32;

namespace GameClub.Shell.Windows.IntegrationTests.Wpf;

internal sealed class CheckpointTestRegistryAclScope : IDisposable
{
    private readonly string _parentPath;

    public string RunSubKeyPath { get; }

    public CheckpointTestRegistryAclScope(bool denyWrite, bool denyRead)
    {
        var id = Guid.NewGuid().ToString("N");
        _parentPath = @"Software\CheckpointTest\" + id;
        RunSubKeyPath = _parentPath + @"\Run";
        Registry.CurrentUser.CreateSubKey(RunSubKeyPath);
        if (denyWrite || denyRead)
        {
            ApplyDeny(denyWrite, denyRead);
        }
    }

    private void ApplyDeny(bool denyWrite, bool denyRead)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunSubKeyPath, true)
                      ?? throw new InvalidOperationException("test run key missing");
        var sid = WindowsIdentity.GetCurrent().User
                  ?? throw new InvalidOperationException("no current user sid");
        var rights = RegistryRights.FullControl;
        if (denyWrite && !denyRead)
        {
            rights = RegistryRights.WriteKey | RegistryRights.SetValue | RegistryRights.CreateSubKey;
        }
        else if (denyRead && !denyWrite)
        {
            rights = RegistryRights.ReadKey | RegistryRights.QueryValues | RegistryRights.EnumerateSubKeys;
        }

        var security = key.GetAccessControl();
        security.AddAccessRule(new RegistryAccessRule(sid, rights, AccessControlType.Deny));
        key.SetAccessControl(security);
    }

    public void Dispose()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunSubKeyPath, true);
            if (key is not null)
            {
                var security = key.GetAccessControl();
                var sid = WindowsIdentity.GetCurrent().User!;
                var rules = security.GetAccessRules(true, true, typeof(SecurityIdentifier));
                foreach (RegistryAccessRule rule in rules)
                {
                    if (rule.IdentityReference.Equals(sid))
                    {
                        security.RemoveAccessRule(rule);
                    }
                }

                key.SetAccessControl(security);
            }
        }
        catch
        {
        }

        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(_parentPath, throwOnMissingSubKey: false);
        }
        catch
        {
        }

        AutostartRegistry.RegistryAutostartStore.RunSubKeyPath = AutostartRegistry.DefaultRunSubKeyPath;
        AutostartRegistry.ResetStoreForTests();
    }
}
#endif
