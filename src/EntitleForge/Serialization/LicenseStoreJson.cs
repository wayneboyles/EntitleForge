using System.Text.Json.Serialization;
using EntitleForge.Hosting.Storage;

namespace EntitleForge.Serialization;

/// <summary>
/// Source-generated JSON for the license file, so it works in trimmed and native AOT apps too.
/// Default (PascalCase) names: the same as the files written before this existed.
/// </summary>
[JsonSerializable(typeof(StoredLicense))]
internal sealed partial class LicenseStoreJson : JsonSerializerContext;
