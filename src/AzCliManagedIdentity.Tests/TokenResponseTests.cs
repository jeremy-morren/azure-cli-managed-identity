using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using AzCliManagedIdentity.ManagedIdentity;
using Azure.Core;
using Microsoft.IdentityModel.Tokens;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AzCliManagedIdentity.Tests;

[TestClass]
public class TokenResponseTests
{
    [TestMethod]
    public void GetAccessToken()
    {
        var notBefore = DateTimeOffset.Now;
        var issuedAt = notBefore.AddMinutes(-1);
        var expiry = issuedAt.AddMinutes(5);

        var token = CreateAccessToken("Resource", notBefore, issuedAt, expiry);
        var accessToken = new AccessToken(token, expiry, null, tokenType: "Token");
        var response = new MsiTokenResponse(accessToken);

        Assert.AreEqual(response.AccessToken, token);
        Assert.AreEqual(response.Resource, "Resource");
        Assert.AreEqual(response.TokenType, "Token");
        Assert.AreEqual(response.ExpiresOn, expiry.ToUnixTimeSeconds());
        Assert.AreEqual(response.NotBefore, notBefore.ToUnixTimeSeconds());
        Assert.AreEqual(expiry.ToUnixTimeSeconds() - DateTimeOffset.UtcNow.ToUnixTimeSeconds(), response.ExpiresIn, delta: 5);

        // Test serialization
        var json = JsonSerializer.Serialize(response, Api.JsonContext.Default.MsiTokenResponse);
        Assert.IsTrue(json.Contains($"\"access_token\":\"{token}\""));
    }

    /// <summary>
    /// The Azure CLI returns cached tokens, so <c>expires_in</c> must be the time left rather than the token's full lifetime
    /// </summary>
    [TestMethod]
    [DataRow(-30, 30, 30 * 60)]
    [DataRow(-60, -1, 0)]
    public void ExpiresInShouldBeTimeRemaining(int issuedMinutes, int expiryMinutes, int expectedSeconds)
    {
        var now = DateTimeOffset.UtcNow;
        var issuedAt = now.AddMinutes(issuedMinutes);
        var expiry = now.AddMinutes(expiryMinutes);

        var token = CreateAccessToken("Resource", issuedAt, issuedAt, expiry);
        var response = new MsiTokenResponse(new AccessToken(token, expiry));

        Assert.AreEqual(expiry.ToUnixTimeSeconds(), response.ExpiresOn);
        Assert.AreEqual(expectedSeconds, response.ExpiresIn, delta: 5);
    }

    private static string CreateAccessToken(
        string audience,
        DateTimeOffset notBefore,
        DateTimeOffset issuedAt,
        DateTimeOffset expiry)
    {
        var handler = new JwtSecurityTokenHandler();
        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Audience = audience,
            Subject = new ClaimsIdentity(),
            NotBefore = notBefore.UtcDateTime,
            IssuedAt = issuedAt.UtcDateTime,
            Expires = expiry.UtcDateTime,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(new byte[32]), SecurityAlgorithms.HmacSha256)
        };
        var token = handler.CreateToken(tokenDescriptor);
        return handler.WriteToken(token);
    }
}