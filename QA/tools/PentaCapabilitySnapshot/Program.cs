using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

// Pure source metadata from a hash-verified existing API artifact. No host,
// Identity, database, provider, credentials or domain services are instantiated.
if (args.Length != 4 || !DateOnly.TryParseExact(args[3], "yyyy-MM-dd", out var today))
    throw new ArgumentException("Supply API DLL, expected SHA256, output directory and explicit date.");
var apiPath = Path.GetFullPath(args[0]);
var digest = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(apiPath)));
if (args[1] != digest || Path.GetFileName(apiPath) != "AcademyDesk.Api.dll")
    throw new InvalidOperationException("API source artifact identity mismatch.");
var folder = Path.GetFullPath(args[2]);
if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
    throw new InvalidOperationException("Refusing to overwrite an existing snapshot.");
var dependencies = Path.GetDirectoryName(apiPath)!;
AssemblyLoadContext.Default.Resolving += (_, name) =>
{
    var candidate = Path.Combine(dependencies, name.Name + ".dll");
    return File.Exists(candidate) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(candidate) : null;
};
var api = AssemblyLoadContext.Default.LoadFromAssemblyPath(apiPath);
const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
var catalogType = api.GetType("AcademyDesk.Api.Intelligence.Penta.PentaTaskCatalog", true)!;
var keys = (IEnumerable<string>)catalogType.GetProperty("Keys", flags)!.GetValue(null)!;
var access = api.GetType("AcademyDesk.Api.Intelligence.Penta.PentaTaskRuntimeAccess", true)!;
var catalog = access.GetMethod("Describe", flags)!.Invoke(null, [keys.ToHashSet(StringComparer.Ordinal), today]);
var index = api.GetType("AcademyDesk.Api.Intelligence.Penta.PentaManualCapabilityIndex", true)!;
var operations = index.GetMethod("Discover", flags)!.Invoke(null, null);
var options = new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = true
};
var request = JsonSerializer.Serialize(new
{
    contract = "academy-task-dialogue.v1", request_ref = Guid.NewGuid().ToString("D"),
    text = "What can this conversation help with?", catalog, tasks = Array.Empty<object>()
}, options);
var inventory = JsonSerializer.Serialize(new
{
    apiSha256 = digest, snapshotDate = today, authenticated = false,
    permissionDecision = false, domainDispatch = false, productionQualification = false,
    note = "Static metadata only; runtime authority and connected operation availability require separate host proof.",
    operations
}, options);
if (request.Length > 32768 || inventory.Length > 1048576)
    throw new InvalidOperationException("Metadata snapshot exceeds its bound.");
Directory.CreateDirectory(folder);
File.WriteAllText(Path.Combine(folder, "host-request.json"), request);
File.WriteAllText(Path.Combine(folder, "manual-operations.json"), inventory);
Console.WriteLine(JsonSerializer.Serialize(new { apiSha256 = digest, output = folder, domainDispatch = false }));
