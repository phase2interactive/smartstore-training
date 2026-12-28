#:property PublishAot=false
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Net.Sockets;

const string web = "src/Smartstore.Web";
const string data = web + "/App_Data";
const string tenant = data + "/Tenants/Default";
const string model = data + "/installmodel.json";
const string state = data + "/training-admin.txt";
const string url = "http://127.0.0.1:5080";
const string email = "admin@example.test";
const string dll = "bin/Debug/Smartstore.Web.dll";

try
{
    if (!File.Exists("Smartstore.sln"))
        throw new Exception("Run from the repository root.");
    Console.WriteLine($"{System.Runtime.InteropServices.RuntimeInformation.RuntimeIdentifier} | .NET {Environment.Version}");
    Run("--version");
    var action = args.SingleOrDefault() ?? "setup";
    switch (action)
    {
        case "check": return 0;
        case "test": Run("test Smartstore.sln -m:4"); return 0;
        case "setup":
        case "build":
            Run("build Smartstore.sln -m:4");
            if (action == "build") return 0;
            break;
        case "reset":
        case "run": break;
        default: throw new Exception("Choose check, setup, build, run, test or reset.");
    }

    if (!File.Exists($"{web}/{dll}"))
        throw new Exception("Build first with dotnet run --file training.cs -- build.");
    using var guard = new FileStream(data + "/training.lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    using var port = new TcpListener(System.Net.IPAddress.Loopback, 5080);
    port.Start();
    port.Stop();

    bool Installed() => File.Exists(tenant + "/Settings.txt") && File.Exists(tenant + "/training.db");
    if (action == "reset")
    {
        if (!File.Exists(state) || File.Exists(model) || !Installed())
            throw new Exception("No complete training installation found. Existing data left untouched.");
        var archive = data + "/training-backup-" + Guid.NewGuid().ToString("N");
        Directory.Move(tenant, archive);
        File.Move(state, archive + "/training-admin.txt");
        Console.WriteLine($"Previous tenant saved at {archive}");
    }

    if (File.Exists(model))
        throw new Exception("Existing installer input found. Check App_Data before retrying.");
    if (!Installed())
    {
        if (File.Exists(state) || (Directory.Exists(tenant) && Directory.EnumerateFileSystemEntries(tenant).Any()))
            throw new Exception("Unknown or partial installation. Preserve App_Data and retry in a fresh clone.");
        Console.WriteLine("Installing the SQLite sample store. This may take several minutes.");
        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(18)) + "a!";
        WritePrivate(state, $"{email}\n{password}\n");
        WritePrivate(model, JsonSerializer.Serialize(new {
            AdminEmail = email, AdminPassword = password, DataProvider = "sqlite",
            DbName = "training", PrimaryLanguage = "en-US", MediaStorage = "db",
            CreateDatabase = true, InstallSampleData = true
        }));
        using var installer = StartWeb();
        try
        {
            using var http = new HttpClient(new HttpClientHandler { UseProxy = false });
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(10));
            http.Timeout = Timeout.InfiniteTimeSpan;
            while (!installer.HasExited)
            {
                try
                {
                    using var response = await http.GetAsync(url + "/install", timeout.Token);
                    response.EnsureSuccessStatusCode();
                    using var result = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(timeout.Token));
                    bool Confirmed(string key) => result.RootElement.EnumerateObject().Any(p =>
                        p.Name.Equals(key, StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind == JsonValueKind.True);
                    if (!Confirmed("Success") || !Confirmed("Completed") || !Installed())
                        throw new Exception($"Installation failed (HTTP {(int)response.StatusCode}). Check Smartstore logs.");
                    // Local development installs leave the password-bearing model behind.
                    File.Delete(model);
                    break;
                }
                catch (HttpRequestException ex) when (ex.InnerException is SocketException { SocketErrorCode: SocketError.ConnectionRefused })
                {
                    await Task.Delay(500, timeout.Token);
                }
            }
            await installer.WaitForExitAsync(timeout.Token);
            if (installer.ExitCode != 0 || File.Exists(model) || !Installed())
                throw new Exception("Installation did not complete. Check Smartstore logs.");
        }
        finally
        {
            if (!installer.HasExited) installer.Kill(true);
        }
    }
    if (!File.Exists(state)) throw new Exception("Unrecognized tenant. Use a fresh training clone.");
    Console.WriteLine($"Store {url}/ | Admin {url}/admin | Local login in {state} | Ctrl+C to stop");
    using var server = StartWeb();
    await server.WaitForExitAsync();
    return server.ExitCode;
}
catch (Exception error)
{
    Console.Error.WriteLine($"Training: {error.Message}");
    return 1;
}

static Process StartWeb()
{
    var info = new ProcessStartInfo("dotnet", $"{dll} --urls {url}") { WorkingDirectory = web };
    info.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
    info.Environment["DOTNET_ENVIRONMENT"] = "Development";
    return Process.Start(info)!;
}

static void Run(string command)
{
    Console.WriteLine("dotnet " + command);
    using var process = Process.Start("dotnet", command)!;
    process.WaitForExit();
    if (process.ExitCode != 0) throw new Exception($"dotnet {command} failed. See output above.");
}

static void WritePrivate(string path, string value)
{
    var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
    if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    using var writer = new StreamWriter(new FileStream(path, options));
    writer.Write(value);
}
