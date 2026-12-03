using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Softaculous.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.Softaculous.Infrastructure;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Tests.Infrastructure;

/// <summary>
/// The reading of the NOC API's JSON. The bodies follow the shape described in <c>docs/operator.md</c>, which the public
/// documentation does not show and which has to be confirmed against the NOC API SDK.
/// </summary>
public sealed class SoftaculousWireReaderTests
{
    /// <summary>
    /// Parses a body.
    /// </summary>
    /// <param name="json">The body.</param>
    /// <returns>The root, detached.</returns>
    private static JsonElement Root(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    /// <summary>
    /// A non-empty error member means the call was not carried out; an empty one or none does not.
    /// </summary>
    /// <param name="json">The body.</param>
    /// <param name="expected">Whether the body reports an error.</param>
    [Theory]
    [InlineData("""{"error":["Invalid IP"]}""", true)]
    [InlineData("""{"error":{"lid":"Invalid"}}""", true)]
    [InlineData("""{"error":"Invalid"}""", true)]
    [InlineData("""{"error":[]}""", false)]
    [InlineData("""{"licenses":{}}""", false)]
    public void HasError_ReadsOnlyThePresenceOfAnError(string json, bool expected)
    {
        Assert.Equal(expected, SoftaculousWireReader.HasError(Root(json)));
    }

    /// <summary>
    /// A listing keyed by licence id is read, with the first address of the ip array, the type, the flag, the term and the
    /// notes; a number and a string are read alike.
    /// </summary>
    [Fact]
    public void ReadLicences_KeyedObject_ReadsEveryMember()
    {
        var root = Root("""
            {"licenses":{"50001":{"lid":50001,"license":"SOFT-SAMPLE","ip":["11.44.22.11"],"type":2,"active":"1","expires":"20270102","notes":"service-42"}},"num_results":1}
            """);

        var licence = Assert.Single(SoftaculousWireReader.ReadLicences("list licences", root));

        Assert.Equal("50001", licence.LicenceId);
        Assert.Equal("11.44.22.11", licence.Ip);
        Assert.Equal("2", licence.ServerType);
        Assert.True(licence.Active);
        Assert.Equal(new DateOnly(2027, 1, 2), licence.ExpiresOn);
        Assert.Equal("service-42", licence.Notes);
    }

    /// <summary>
    /// A licence without a lid member takes its key as the id, and a plain ip string is accepted.
    /// </summary>
    [Fact]
    public void ReadLicences_WithoutLid_UsesTheKey()
    {
        var root = Root("""{"licenses":{"77":{"ip":"11.44.22.11","active":0}}}""");

        var licence = Assert.Single(SoftaculousWireReader.ReadLicences("list licences", root));

        Assert.Equal("77", licence.LicenceId);
        Assert.False(licence.Active);
        Assert.Null(licence.ExpiresOn);
    }

    /// <summary>
    /// A listing without licences is empty, and a licence without an address is thrown.
    /// </summary>
    [Fact]
    public void ReadLicences_EmptyOrIncomplete()
    {
        Assert.Empty(SoftaculousWireReader.ReadLicences("list licences", Root("""{"licenses":[]}""")));
        Assert.Empty(SoftaculousWireReader.ReadLicences("list licences", Root("""{"num_results":0}""")));
        Assert.Throws<SoftaculousApiException>(
            () => SoftaculousWireReader.ReadLicences("list licences", Root("""{"licenses":{"1":{"lid":"1"}}}""")));
    }
}
