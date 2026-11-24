using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Finnova.Service.ReceiptAuthorization.Domain;

public static class ReceiptAuthorizationPayloadHasher
{
    public static string Hash<T>(T payload)
    {
        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = false });
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}