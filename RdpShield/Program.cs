using System.Reflection;
using Dinja;
using RdpShield.Services;
using Serilog;

if (args.Length == 1 && args[0] == "--apply-rdp-redirection-block")
{
    if (!OperatingSystem.IsWindows())
        throw new PlatformNotSupportedException("RDP redirection policy commands require Windows.");

    RdpRedirectionPolicyService.Apply();
    Console.WriteLine("RDP clipboard, drive, printer, and supported Plug and Play device redirection are blocked by machine policy.");
    return;
}

if (args.Length == 1 && args[0] == "--restore-rdp-redirection-policy")
{
    if (!OperatingSystem.IsWindows())
        throw new PlatformNotSupportedException("RDP redirection policy commands require Windows.");

    RdpRedirectionPolicyService.Restore();
    Console.WriteLine("The saved RDP redirection policy values were restored.");
    return;
}

//Configuring the logger
Log.Logger = new LoggerConfiguration().MinimumLevel.Information()
    .WriteTo.Console()
    .WriteTo.File("logs.txt")
    .CreateLogger();

var registry = new Registry("appsettings.json")
    .AddContainer(Assembly.GetExecutingAssembly());

await registry.AddEntryPointAsync<LogAnalyzerService>(async app => await app.Run());