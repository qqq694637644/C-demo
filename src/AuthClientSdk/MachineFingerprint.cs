using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace Cdemo.AuthClientSdk;

public static class MachineFingerprint
{
    public static string GetHardwareId()
    {
        string seed = TryGetWindowsMachineGuid() ?? GetOrCreateFallbackMachineId();
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string? TryGetWindowsMachineGuid()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

#pragma warning disable CA1416
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography", writable: false);
        string? machineGuid = key?.GetValue("MachineGuid") as string;
#pragma warning restore CA1416

        if (string.IsNullOrWhiteSpace(machineGuid))
        {
            return null;
        }

        return "windows-machine-guid:" + machineGuid.Trim().ToUpperInvariant();
    }

    private static string GetOrCreateFallbackMachineId()
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string directory = Path.Combine(root, "Cdemo", "AuthClient");
        string path = Path.Combine(directory, "machine.id");

        if (File.Exists(path))
        {
            string existing = File.ReadAllText(path).Trim();
            if (!string.IsNullOrWhiteSpace(existing))
            {
                return "fallback-machine-id:" + existing;
            }
        }

        Directory.CreateDirectory(directory);
        string generated = Guid.NewGuid().ToString("N");
        File.WriteAllText(path, generated, Encoding.UTF8);
        return "fallback-machine-id:" + generated;
    }
}
