#if NET10_0_OR_GREATER
using System.Diagnostics;

namespace GameClub.Kiosk.Windows.IntegrationTests.Server;

/// <summary>Fails assembly teardown when a test-started live server is still running.</summary>
public sealed class KioskLiveServerAssemblyFixture : IDisposable
{
    public void Dispose()
    {
        // Last-chance kill before leftover DB gate: an orphan TestHost holding the minted
        // GAMECLUB_TEST_DATABASE can Migrator.Create the DB after factory DROP.
        foreach (var pid in KioskLiveServerRegistry.GetTrackedProcessIds())
        {
            try
            {
                var proc = Process.GetProcessById(pid);
                if (!proc.HasExited)
                {
                    KioskLiveServerRegistry.LogServerKill(pid, "assembly_fixture_teardown");
                    proc.Kill(entireProcessTree: true);
                    proc.WaitForExit(15_000);
                }
            }
            catch (ArgumentException)
            {
            }
            catch (InvalidOperationException)
            {
            }
            finally
            {
                try
                {
                    var proc = Process.GetProcessById(pid);
                    if (proc.HasExited)
                    {
                        KioskLiveServerRegistry.Unregister(pid);
                    }
                }
                catch (ArgumentException)
                {
                    KioskLiveServerRegistry.Unregister(pid);
                }
            }
        }

        KioskLiveServerRegistry.AssertNoTrackedServersAlive();
    }
}
#endif
