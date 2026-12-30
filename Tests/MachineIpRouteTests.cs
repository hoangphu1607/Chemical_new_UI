using System;
using System.Linq;
using System.Net;
using System.Reflection;

internal static class MachineIpRouteTests
{
    private static Type target;
    private static int checks;
    private static void Check(bool value, string name) { if (!value) throw new Exception(name); checks++; }
    private static object Call(string method, params object[] args)
    {
        return target.GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, args);
    }
    private static IPAddress[] Ips(params string[] addresses) { return addresses.Select(IPAddress.Parse).ToArray(); }
    private static void Reject(string[] routed, string[] assigned, string label)
    {
        try { Call("SelectRoutedMachineIpv4", Ips(routed), Ips(assigned)); }
        catch (TargetInvocationException e) { Check(e.InnerException is InvalidOperationException, label); return; }
        throw new Exception("Expected rejection: " + label);
    }
    public static int Main(string[] args)
    {
        try
        {
            var assembly = args.Length > 0 ? Assembly.LoadFrom(args[0]) : Assembly.GetExecutingAssembly();
            target = assembly.GetType("Weigh_Chemical_LVL.Cls.ClsExecuteSQL", true);
            Check((string)Call("SqlRouteHost", "tcp:192.168.60.15,1433") == "192.168.60.15", "Explicit TCP port");
            Check((string)Call("SqlRouteHost", @"SQL-HOST\INSTANCE") == "SQL-HOST", "Named instance");
            Check((string)Call("SqlRouteHost", @"tcp:SQL-HOST\INSTANCE,1444") == "SQL-HOST", "Named instance with port");
            Check((string)Call("SqlRouteHost", @".\SQLEXPRESS") == ".", "Local named instance");
            foreach (string invalid in new[] { "", "   ", @"np:\\SQL\pipe\sql", "::1" })
            {
                try { Call("SqlRouteHost", invalid); throw new Exception("Unexpected endpoint accepted"); }
                catch (TargetInvocationException e) { Check(e.InnerException is InvalidOperationException, "Invalid endpoint rejected"); }
            }
            var assigned = Ips("172.20.128.1", "192.168.61.106", "169.254.1.2", "127.0.0.1");
            Check((string)Call("SelectRoutedMachineIpv4", Ips("192.168.61.106"), assigned) == "192.168.61.106", "Route wins over first Hyper-V adapter");
            Check((string)Call("SelectRoutedMachineIpv4", Ips("192.168.61.106", "192.168.61.106"), assigned) == "192.168.61.106", "Multiple DNS addresses using same interface are unambiguous");
            Check((string)Call("SelectRoutedMachineIpv4", Ips("10.9.0.2"), Ips("192.168.61.106", "10.9.0.2")) == "10.9.0.2", "Actual VPN route is honored");
            Reject(new string[0], new[] { "172.20.128.1", "192.168.61.106" }, "No route cannot silently choose first adapter");
            Reject(new[] { "127.0.0.1", "169.254.1.2", "0.0.0.0" }, new[] { "127.0.0.1", "169.254.1.2", "0.0.0.0" }, "Invalid source addresses rejected");
            Reject(new[] { "192.168.61.99" }, new[] { "192.168.61.106" }, "Address must belong to this machine");
            Reject(new[] { "172.20.128.1", "192.168.61.106" }, new[] { "172.20.128.1", "192.168.61.106" }, "Ambiguous routes are not guessed");
            Reject(new[] { "::1" }, new[] { "::1" }, "IPv6 does not become a machine IPv4");
            if (args.Length >= 3)
            {
                var instance = Activator.CreateInstance(target, true);
                string actual = (string)target.GetMethod("IP_PC", new[] { typeof(string) }).Invoke(instance, new object[] { args[1] });
                Check(actual == args[2], "Live Windows LAN route chooses physical Ethernet");
                Console.WriteLine("Live route source IPv4: " + actual + " (no SQL login or payload).");
            }
            Console.WriteLine("PASS: " + checks + " SQL-route IPv4 checks."); return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}