using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Area.Server.Features.Auth;

public static class SecretTokens
{
	public static string New() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

	public static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

	public static string S256(string verifier) =>
		Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

	public static bool FixedTimeEquals(string a, string b) =>
		CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
}
