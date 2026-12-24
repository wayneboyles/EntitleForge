using System.Text;
using EntitleForge.Checks;
using EntitleForge.Signing;
using EntitleForge.Testing;

namespace EntitleForge.Tests.Checks;

/// <summary>
/// Tests for <see cref="LicenseCheckSigning"/>: only a genuine, fresh answer to this request is believed.
/// </summary>
public sealed class LicenseCheckSigningTests : IDisposable
{
    private static readonly LicenseCheckRequest Request = new(TestVendor.ProductId, Guid.NewGuid(), "AAAA-BBBB-CCCC-DDDD", LicenseCheckSigning.NewNonce());

    private readonly TestVendor _vendor = new();

    private IReadOnlyDictionary<byte, byte[]> TrustedKeys => _vendor.CreateProduct().TrustedKeys;

    /// <summary>
    /// Disposes the signing key.
    /// </summary>
    public void Dispose() => _vendor.Dispose();

    /// <summary>
    /// A genuine answer is returned as it was signed, whatever the verdict.
    /// </summary>
    /// <param name="verdict">The verdict.</param>
    [Theory]
    [InlineData(LicenseCheckVerdict.Valid)]
    [InlineData(LicenseCheckVerdict.Revoked)]
    [InlineData(LicenseCheckVerdict.Replaced)]
    [InlineData(LicenseCheckVerdict.Unknown)]
    public void A_genuine_answer_is_accepted(LicenseCheckVerdict verdict)
    {
        var answer = AnswerTo(Request) with { Verdict = verdict };

        Assert.Equal(answer, Verify(Sign(answer)));
    }

    /// <summary>
    /// An answer to another request is refused, so an old or redirected "valid" can't be reused.
    /// </summary>
    [Fact]
    public void An_answer_to_another_request_is_refused()
    {
        var answer = AnswerTo(Request);

        Assert.Null(Verify(Sign(answer with { Nonce = LicenseCheckSigning.NewNonce() })));
        Assert.Null(Verify(Sign(answer with { ProductId = 43 })));
        Assert.Null(Verify(Sign(answer with { LicenseId = Guid.NewGuid() })));
        Assert.Null(Verify(Sign(answer with { MachineId = "EEEE-FFFF-GGGG-HHHH" })));
        Assert.Null(Verify(Sign(answer with { MachineId = null })));
    }

    /// <summary>
    /// A signed verdict this build doesn't know is not taken for a yes.
    /// </summary>
    [Fact]
    public void An_undefined_verdict_is_refused()
    {
        Assert.Null(Verify(Sign(AnswerTo(Request) with { Verdict = (LicenseCheckVerdict)99 })));
    }

    /// <summary>
    /// An answer signed by a key the product doesn't trust is refused.
    /// </summary>
    [Fact]
    public void An_answer_signed_by_another_key_is_refused()
    {
        using var attacker = SigningKeyUtil.Generate();

        Assert.Null(Verify(LicenseCheckSigning.Sign(AnswerTo(Request), TestVendor.KeyId, attacker)));
        Assert.Null(Verify(Sign(AnswerTo(Request)) with { KeyId = 2 }));
    }

    /// <summary>
    /// Changing "Revoked" to "Valid" on the way breaks the signature.
    /// </summary>
    [Fact]
    public void An_altered_answer_is_refused()
    {
        var response = Sign(AnswerTo(Request) with { Verdict = LicenseCheckVerdict.Revoked });
        var json = Encoding.UTF8.GetString(Convert.FromBase64String(response.Payload));
        var altered = json.Replace("Revoked", "Valid", StringComparison.Ordinal);
        Assert.NotEqual(json, altered);

        Assert.Null(Verify(response with { Payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(altered)) }));
    }

    /// <summary>
    /// The answer is signed with a prefix of its own, so a bare signature over the same JSON (made for another purpose) is refused.
    /// </summary>
    [Fact]
    public void A_signature_without_the_domain_prefix_is_refused()
    {
        var response = Sign(AnswerTo(Request));
        var signature = _vendor.SigningKey.SignData(Convert.FromBase64String(response.Payload), System.Security.Cryptography.HashAlgorithmName.SHA256);

        Assert.Null(Verify(response with { Signature = Convert.ToBase64String(signature) }));
    }

    /// <summary>
    /// A garbled response is refused without an exception.
    /// </summary>
    [Fact]
    public void A_garbled_response_is_refused()
    {
        var response = Sign(AnswerTo(Request));

        Assert.Null(Verify(null));
        Assert.Null(Verify(response with { Payload = null! }));
        Assert.Null(Verify(response with { Payload = "" }));
        Assert.Null(Verify(response with { Payload = "not base64!" }));
        Assert.Null(Verify(response with { Payload = new string('A', 5000) }));
        Assert.Null(Verify(response with { Signature = "" }));
        Assert.Null(Verify(response with { Signature = "AAAA" }));
    }

    /// <summary>
    /// An answer signed by a 0.5.1 server is still accepted. If this fails, shipped apps can no longer check their
    /// licenses: don't update the expected values.
    /// </summary>
    [Fact]
    public void An_answer_from_version_0_5_1_is_still_accepted()
    {
        var request = new LicenseCheckRequest(0x1234, Guid.Parse("00112233-4455-6677-8899-aabbccddeeff"), "ARV4-ELOJ-76VH-3NHU", "AAECAwQFBgcICQoLDA0ODw==");
        const string payload = """{"productId":4660,"licenseId":"00112233-4455-6677-8899-aabbccddeeff","verdict":"Valid","nonce":"AAECAwQFBgcICQoLDA0ODw==","serverTimeUtc":"2026-01-02T03:04:05+00:00","machineId":"ARV4-ELOJ-76VH-3NHU"}""";
        var response = new SignedLicenseCheck(7, Convert.ToBase64String(Encoding.UTF8.GetBytes(payload)),
            "tOzLIwQoKBIlqpSEYDWv5B5Y9DlNva7Nsh940biCEhhWUAys/G5cMqFys+upKojqOXr5AqbHrgQ724WFCTX4OQ==");
        var trustedKeys = new Dictionary<byte, byte[]>
        {
            [7] = Convert.FromBase64String("MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEDhD7qNjrsBMtDAfSgE9yJJ/8//OuQewA+a7LZ0+TBz9F2LRE0gQsf369BMnpMkxAnvFVqI1u0J5rKGfuLfXAfA=="),
        };

        var answer = LicenseCheckSigning.Verify(response, request, trustedKeys);

        Assert.NotNull(answer);
        Assert.Equal(LicenseCheckVerdict.Valid, answer.Verdict);
        Assert.Equal(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), answer.ServerTimeUtc);
    }

    /// <summary>
    /// Nonces are 16 bytes and differ every time.
    /// </summary>
    [Fact]
    public void NewNonce_is_random()
    {
        var nonces = Enumerable.Range(0, 100).Select(_ => LicenseCheckSigning.NewNonce()).ToList();

        Assert.All(nonces, nonce => Assert.Equal(16, Convert.FromBase64String(nonce).Length));
        Assert.Equal(nonces.Count, nonces.Distinct().Count());
    }

    private static LicenseCheckAnswer AnswerTo(LicenseCheckRequest request) =>
        new(request.ProductId, request.LicenseId, LicenseCheckVerdict.Valid, request.Nonce, FakeTime.Start, request.MachineId);

    private SignedLicenseCheck Sign(LicenseCheckAnswer answer) => LicenseCheckSigning.Sign(answer, TestVendor.KeyId, _vendor.SigningKey);

    private LicenseCheckAnswer? Verify(SignedLicenseCheck? response) => LicenseCheckSigning.Verify(response, Request, TrustedKeys);
}
