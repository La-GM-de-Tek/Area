using System.Security.Cryptography;
using Area.Server.Infra.Crypto;
using Microsoft.Extensions.Configuration;

namespace Area.Tests.Infra;

public class TokenProtectorTests
{
    private const string Context = "user:gmail:access";

    private readonly AesGcmTokenProtector _protector = new(RandomNumberGenerator.GetBytes(32));

    [Fact]
    public void Decrypts_what_it_encrypted()
    {
        var protectedValue = _protector.Protect("ya29.secret-token", Context);

        Assert.Equal("ya29.secret-token", _protector.Unprotect(protectedValue, Context));
    }

    [Fact]
    public void Stores_a_versioned_value_that_does_not_contain_the_token()
    {
        var protectedValue = _protector.Protect("ya29.secret-token", Context);

        Assert.StartsWith("v1:", protectedValue);
        Assert.Equal(4, protectedValue.Split(':').Length);
        Assert.DoesNotContain("secret", protectedValue);
    }

    [Fact]
    public void Encrypting_twice_gives_two_different_values()
    {
        Assert.NotEqual(_protector.Protect("same", Context), _protector.Protect("same", Context));
    }

    [Fact]
    public void A_value_moved_to_another_context_does_not_decrypt()
    {
        var protectedValue = _protector.Protect("ya29.secret-token", "alice:gmail:access");

        Assert.ThrowsAny<CryptographicException>(() => _protector.Unprotect(protectedValue, "bob:gmail:access"));
    }

    [Fact]
    public void A_tampered_value_does_not_decrypt()
    {
        var parts = _protector.Protect("ya29.secret-token", Context).Split(':');
        var cipher = parts[2].ToCharArray();
        cipher[0] = cipher[0] == 'A' ? 'B' : 'A';
        parts[2] = new string(cipher);

        Assert.ThrowsAny<CryptographicException>(() => _protector.Unprotect(string.Join(':', parts), Context));
    }

    [Fact]
    public void Another_key_does_not_decrypt()
    {
        var protectedValue = _protector.Protect("ya29.secret-token", Context);

        var other = new AesGcmTokenProtector(RandomNumberGenerator.GetBytes(32));
        Assert.ThrowsAny<CryptographicException>(() => other.Unprotect(protectedValue, Context));
    }

    [Theory]
    [InlineData("change-me-base64-32-bytes")]
    [InlineData("c2hvcnQ=")]
    public void Refuses_a_key_that_is_not_32_bytes_of_base64(string key)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [AesGcmTokenProtector.KeyVariable] = key })
            .Build();

        var error = Assert.Throws<InvalidOperationException>(() => AesGcmTokenProtector.FromConfiguration(config));
        Assert.Contains("openssl rand -base64 32", error.Message);
    }
}
