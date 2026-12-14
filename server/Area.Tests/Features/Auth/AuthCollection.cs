namespace Area.Tests.Features.Auth;

[CollectionDefinition(Name)]
public sealed class AuthCollection : ICollectionFixture<AuthApiFactory>
{
	public const string Name = "Auth";
}
