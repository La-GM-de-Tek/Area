using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Area.Server.Infra.Crypto;

/// <summary>
/// Encrypts the third-party tokens stored in the database (SEC-CRYPTO).
/// </summary>
public interface ITokenProtector
{
	/// <param name="context">
	/// What the value belongs to, e.g. <c>{userId}:gmail:access</c>. Authenticated but not stored:
	/// a ciphertext copied to another row or column does not decrypt.
	/// </param>
	string Protect(string plaintext, string context);

	/// <exception cref="CryptographicException">Tampered value, wrong context or unknown key version.</exception>
	string Unprotect(string protectedValue, string context);
}

/// <summary>
/// AES-256-GCM. Stored format: <c>v{keyVersion}:{nonce}:{ciphertext}:{tag}</c>, base64url parts.
/// The key comes from <c>TOKEN_ENCRYPTION_KEY</c> (32 bytes, base64), never from the code or the database.
/// The version prefix lets a later key rotation decrypt old values with the old key.
/// </summary>
public sealed class AesGcmTokenProtector : ITokenProtector
{
	public const string KeyVariable = "TOKEN_ENCRYPTION_KEY";

	private const int KeyVersion = 1;
	private const int NonceSize = 12;
	private const int TagSize = 16;

	private readonly byte[] _key;

	public AesGcmTokenProtector(byte[] key)
	{
		if (key.Length != 32)
		{
			throw new ArgumentException("The token encryption key must be 32 bytes.", nameof(key));
		}

		_key = key;
	}

	public static AesGcmTokenProtector FromConfiguration(IConfiguration config)
	{
		string encoded = InfraServiceCollectionExtensions.Required(config, KeyVariable);
		byte[] key;

		try
		{
			key = Convert.FromBase64String(encoded);
		}
		catch (FormatException)
		{
			key = [];
		}

		if (key.Length != 32)
		{
			throw new InvalidOperationException(
				$"{KeyVariable} must be 32 random bytes in base64. Generate one with: openssl rand -base64 32");
		}

		return new AesGcmTokenProtector(key);
	}

	public string Protect(string plaintext, string context)
	{
		byte[] plain = Encoding.UTF8.GetBytes(plaintext);
		byte[] nonce = RandomNumberGenerator.GetBytes(NonceSize);
		byte[] cipher = new byte[plain.Length];
		byte[] tag = new byte[TagSize];

		using AesGcm aes = new AesGcm(_key, TagSize);
		aes.Encrypt(nonce, plain, cipher, tag, Encoding.UTF8.GetBytes(context));

		return string.Join(
			':',
			$"v{KeyVersion}",
			Base64Url.EncodeToString(nonce),
			Base64Url.EncodeToString(cipher),
			Base64Url.EncodeToString(tag));
	}

	public string Unprotect(string protectedValue, string context)
	{
		string[] parts = protectedValue.Split(':');

		if (parts.Length != 4 || parts[0] != $"v{KeyVersion}")
		{
			throw new CryptographicException("Unknown token format or key version.");
		}

		byte[] nonce;
		byte[] cipher;
		byte[] tag;

		try
		{
			nonce = Base64Url.DecodeFromChars(parts[1]);
			cipher = Base64Url.DecodeFromChars(parts[2]);
			tag = Base64Url.DecodeFromChars(parts[3]);
		}
		catch (FormatException e)
		{
			throw new CryptographicException("Malformed protected token.", e);
		}

		if (nonce.Length != NonceSize || tag.Length != TagSize)
		{
			throw new CryptographicException("Malformed protected token.");
		}

		byte[] plain = new byte[cipher.Length];
		using AesGcm aes = new AesGcm(_key, TagSize);
		aes.Decrypt(nonce, cipher, tag, plain, Encoding.UTF8.GetBytes(context));
		return Encoding.UTF8.GetString(plain);
	}
}
