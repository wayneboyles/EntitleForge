using System.Text.Json;
using System.Text.Json.Serialization;
using EntitleForge.Checks;

namespace EntitleForge.Serialization;

/// <summary>
/// Source-generated JSON for the license check (web names, camelCase), as EntitleForge.Admin reads and writes it.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(LicenseCheckRequest))]
[JsonSerializable(typeof(LicenseCheckAnswer))]
[JsonSerializable(typeof(SignedLicenseCheck))]
internal sealed partial class LicenseCheckJson : JsonSerializerContext;
