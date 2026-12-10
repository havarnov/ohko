using System.Text.Json.Serialization;

namespace Ohko.Core;

/// <summary>
/// Source-generated JSON metadata for the files the game reads (e.g. Content/karate.json).
/// Needed where reflection-based System.Text.Json is disabled or trimmed away (WebAssembly, iOS).
/// </summary>
[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(AsepriteFrameConfigFileDeserializationModel))]
[JsonSerializable(typeof(UserDataValue))]
internal partial class OhkoJsonContext : JsonSerializerContext;
