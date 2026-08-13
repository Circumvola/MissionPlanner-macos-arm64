using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace MissionPlanner.Utilities
{
    /// <summary>
    /// macOS helpers for serial/device enumeration (replaces Win32 setupapi/advapi32 paths).
    /// </summary>
    public static class MacOS
    {
        public static bool IsMacOS()
        {
            try
            {
                if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                    return true;
            }
            catch
            {
            }

            var p = (int) Environment.OSVersion.Platform;
            // Mono: MacOSX = 6; some builds report Unix (4) on Darwin
            if (p == 6)
                return true;
            if ((p == 4 || p == 128) && Directory.Exists("/System/Library/CoreServices"))
                return true;

            return false;
        }

        public static List<ArduPilot.DeviceInfo> GetAllCOMPorts()
        {
            var ans = new List<ArduPilot.DeviceInfo>();
            if (!IsMacOS() || !Directory.Exists("/dev/"))
                return ans;

            var names = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                EnrichFromIoreg(names);
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
            }

            try
            {
                foreach (var port in Directory.GetFiles("/dev/", "cu.*"))
                {
                    var baseName = Path.GetFileName(port);
                    if (baseName == "cu.debug-console")
                        continue;

                    string label;
                    if (!names.TryGetValue(port, out label) || string.IsNullOrEmpty(label))
                        label = baseName.StartsWith("cu.") ? baseName.Substring(3) : baseName;

                    var vidpid = TryUsbVidPid(port, label);
                    ans.Add(new ArduPilot.DeviceInfo()
                    {
                        name = port,
                        description = label,
                        board = label,
                        hardwareid = vidpid
                    });
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
            }

            return ans;
        }

        static void EnrichFromIoreg(Dictionary<string, string> names)
        {
            if (!File.Exists("/usr/sbin/ioreg"))
                return;

            var psi = new ProcessStartInfo
            {
                FileName = "/usr/sbin/ioreg",
                Arguments = "-c IOSerialBSDClient -r -l -w 0",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using (var proc = Process.Start(psi))
            {
                if (proc == null)
                    return;
                var output = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit(5000);

                string callout = null;
                string ttyBase = null;
                foreach (var line in output.Split('\n'))
                {
                    var mCall = Regex.Match(line, "\"IOCalloutDevice\"\\s*=\\s*\"([^\"]+)\"");
                    if (mCall.Success)
                        callout = mCall.Groups[1].Value;

                    var mBase = Regex.Match(line, "\"IOTTYBaseName\"\\s*=\\s*\"([^\"]+)\"");
                    if (mBase.Success)
                        ttyBase = mBase.Groups[1].Value;

                    if (callout != null && ttyBase != null && line.Contains("}"))
                    {
                        names[callout] = ttyBase;
                        callout = null;
                        ttyBase = null;
                    }
                }
            }
        }

        static string TryUsbVidPid(string port, string label)
        {
            // Best-effort: usbmodem / usbserial devices often encode useful info in the name.
            // Firmware matching expects Windows-style USB\VID_xxxx&PID_yyyy.
            try
            {
                if (!File.Exists("/usr/sbin/ioreg"))
                    return $"USB\\VID_0000&PID_0000&MAC_{label}";

                var psi = new ProcessStartInfo
                {
                    FileName = "/usr/sbin/ioreg",
                    Arguments = "-p IOUSB -l -w 0",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using (var proc = Process.Start(psi))
                {
                    if (proc == null)
                        return $"USB\\VID_0000&PID_0000&MAC_{label}";

                    var output = proc.StandardOutput.ReadToEnd();
                    proc.WaitForExit(5000);

                    // Prefer blocks that mention this callout / modem name
                    var needle = label;
                    if (port.Contains("usbmodem"))
                        needle = "usbmodem";
                    else if (port.Contains("usbserial"))
                        needle = "usbserial";

                    var blocks = output.Split(new[] {"+-o "}, StringSplitOptions.None);
                    foreach (var block in blocks)
                    {
                        if (needle != null && block.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0 &&
                            block.IndexOf(label, StringComparison.OrdinalIgnoreCase) < 0)
                            continue;

                        var vid = Regex.Match(block, "\"idVendor\"\\s*=\\s*(\\d+)");
                        var pid = Regex.Match(block, "\"idProduct\"\\s*=\\s*(\\d+)");
                        if (vid.Success && pid.Success)
                        {
                            var v = int.Parse(vid.Groups[1].Value);
                            var p = int.Parse(pid.Groups[1].Value);
                            return $"USB\\VID_{v:X4}&PID_{p:X4}";
                        }
                    }
                }
            }
            catch
            {
            }

            return $"USB\\VID_0000&PID_0000&MAC_{label}";
        }
    }
}
