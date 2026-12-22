using System.Text.Json;
using System.Text.Json.Serialization;

namespace ServiceRequestTracker.Api.Json;

/// <summary>
/// Deserializes enums strictly from named letter-only strings (rejecting numeric tokens
/// and numeric strings such as "1" that System.Text.Json's default converter otherwise accepts).
/// </summary>
public sealed class StrictStringEnumConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) => typeToConvert.IsEnum;

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        var converterType = typeof(StrictStringEnumConverter<>).MakeGenericType(typeToConvert);
        return (JsonConverter)Activator.CreateInstance(converterType)!;
    }

    private sealed class StrictStringEnumConverter<TEnum> : JsonConverter<TEnum>
        where TEnum : struct, Enum
    {
        public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.String)
            {
                throw new JsonException($"Expected a string value for {typeof(TEnum).Name}.");
            }

            var rawValue = reader.GetString();
            if (string.IsNullOrWhiteSpace(rawValue))
            {
                throw new JsonException($"Empty value is not valid for {typeof(TEnum).Name}.");
            }

            var trimmed = rawValue.Trim();
            if (trimmed.Any(c => !char.IsLetter(c)))
            {
                throw new JsonException($"'{rawValue}' is not a valid {typeof(TEnum).Name} value.");
            }

            if (Enum.TryParse<TEnum>(trimmed, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed))
            {
                return parsed;
            }

            throw new JsonException($"'{rawValue}' is not a valid {typeof(TEnum).Name} value.");
        }

        public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value.ToString());
        }
    }
}
