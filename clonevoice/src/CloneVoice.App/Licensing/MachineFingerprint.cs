using System.Management;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace CloneVoice.App.Licensing;

/// <summary>
/// Four hashed hardware/OS components: Windows MachineGuid, motherboard, CPU, system disk. The server and the app
/// accept a license when all but one known component match, so a new RAM stick, disk or a Windows reinstall alone
/// does not lock the customer out, while a different computer does. Raw serial numbers never leave the machine.
/// </summary>
internal static class MachineFingerprint
{
    private static readonly string[] Junk =
        ["", "0", "none", "default string", "to be filled by o.e.m.", "to be filled by oem", "system serial number",
         "not applicable", "not specified", "base board serial number", "0123456789", "00000000"];

    public static string[] Current()
    {
        string[] raw = [Safe(MachineGuid), Safe(Board), Safe(Cpu), Safe(SystemDisk)];
        string[] kinds = ["machine-guid", "board", "cpu", "disk"];
        return raw.Select((value, index) => value.Length == 0 ? "" : Hash(kinds[index], value)).ToArray();
    }

    /// <summary>Same rule as the server: compare known components, allow one difference.</summary>
    public static bool SameMachine(IReadOnlyList<string> stored, IReadOnlyList<string> current)
    {
        int present = 0, matches = 0;
        for (var index = 0; index < 4 && index < stored.Count && index < current.Count; index++)
        {
            if (string.IsNullOrEmpty(stored[index]) || string.IsNullOrEmpty(current[index])) continue;
            present++;
            if (stored[index] == current[index]) matches++;
        }
        return present >= 2 && matches >= Math.Max(2, present - 1);
    }

    /// <summary>Short code shown to the customer for support, e.g. "7F3A-91C2".</summary>
    public static string DisplayCode(IReadOnlyList<string> fingerprint)
    {
        var digest = SHA256.HashData(Encoding.ASCII.GetBytes(string.Join("|", fingerprint)));
        var text = Convert.ToHexString(digest)[..8];
        return text[..4] + "-" + text[4..];
    }

    private static string Hash(string kind, string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("clonevoice-fp-v1|" + kind + "|" + value.Trim().ToUpperInvariant())))
            .ToLowerInvariant();

    private static string Safe(Func<string?> read)
    {
        try
        {
            var value = (read() ?? "").Trim();
            return Junk.Contains(value.ToLowerInvariant()) || value.Distinct().Count() < 3 ? "" : value;
        }
        catch (Exception exception) when (exception is ManagementException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException
            or InvalidOperationException or System.Security.SecurityException) { return ""; }
    }

    private static string? MachineGuid()
    {
        using var key = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
        return key?.GetValue("MachineGuid") as string;
    }

    private static string? Board() => First("SELECT Manufacturer, Product, SerialNumber FROM Win32_BaseBoard",
        item => item["SerialNumber"] is string serial && serial.Trim().Length > 0 ? $"{item["Manufacturer"]}|{item["Product"]}|{serial}" : null);

    private static string? Cpu() => First("SELECT ProcessorId, Name FROM Win32_Processor",
        item => item["ProcessorId"] is string id && id.Trim().Length > 0 ? $"{id}|{item["Name"]}" : null);

    private static string? SystemDisk()
    {
        var drive = Path.GetPathRoot(Environment.SystemDirectory)?.TrimEnd('\\') ?? "C:";
        using var partitions = new ManagementObjectSearcher(
            $"ASSOCIATORS OF {{Win32_LogicalDisk.DeviceID='{drive}'}} WHERE AssocClass=Win32_LogicalDiskToPartition");
        foreach (ManagementObject partition in partitions.Get())
        {
            using var disks = new ManagementObjectSearcher(
                $"ASSOCIATORS OF {{Win32_DiskPartition.DeviceID='{partition["DeviceID"]}'}} WHERE AssocClass=Win32_DiskDriveToDiskPartition");
            foreach (ManagementObject disk in disks.Get())
                if (disk["SerialNumber"] is string serial && serial.Trim().Length > 0) return serial + "|" + disk["Model"];
        }
        return null;
    }

    private static string? First(string query, Func<ManagementBaseObject, string?> pick)
    {
        using var searcher = new ManagementObjectSearcher(query);
        foreach (var item in searcher.Get())
            using (item) if (pick(item) is { } value) return value;
        return null;
    }
}
