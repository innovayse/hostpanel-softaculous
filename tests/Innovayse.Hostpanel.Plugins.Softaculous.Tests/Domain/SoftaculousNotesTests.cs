using Innovayse.Hostpanel.Plugins.Softaculous.Domain;

namespace Innovayse.Hostpanel.Plugins.Softaculous.Tests.Domain;

/// <summary>
/// The notes that carry the host's reference on a licence.
/// </summary>
public sealed class SoftaculousNotesTests
{
    /// <summary>
    /// A short, plain reference is written as it is.
    /// </summary>
    [Fact]
    public void For_PlainReference_IsTheReference()
    {
        Assert.Equal("service-42", SoftaculousNotes.For("service-42"));
    }

    /// <summary>
    /// A long reference, or one with other characters, is written as its SHA-256, always the same and never longer than
    /// the limit.
    /// </summary>
    /// <param name="reference">The reference.</param>
    [Theory]
    [InlineData("a reference with spaces")]
    [InlineData("0123456789012345678901234567890123456789012345678901234567890123456789")]
    [InlineData("service/42&x=1")]
    public void For_OtherReference_IsAStableHash(string reference)
    {
        var notes = SoftaculousNotes.For(reference);

        Assert.Equal(SoftaculousNotes.MaxLength, notes.Length);
        Assert.Matches("^[0-9a-f]+$", notes);
        Assert.Equal(notes, SoftaculousNotes.For(reference));
    }

    /// <summary>
    /// An empty reference is refused.
    /// </summary>
    [Fact]
    public void For_Empty_Throws()
    {
        Assert.Throws<ArgumentException>(() => SoftaculousNotes.For(" "));
    }
}
