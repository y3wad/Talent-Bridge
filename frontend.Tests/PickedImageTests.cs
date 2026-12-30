using System.Text;
using TalentBridge.Data;

namespace frontend.Tests;

/// <summary>Which files count as a picture of an ID (D53): the first bytes decide, not the name.</summary>
public class PickedImageTests
{
    [Theory]
    [InlineData("\u00FF\u00D8\u00FF\u00E1Exif", "image/jpeg")]
    [InlineData("\u0089PNG\r\n\u001A\n....", "image/png")]
    [InlineData("RIFF\u0010\0\0\0WEBPVP8 ", "image/webp")]
    [InlineData("RIFF\u0010\0\0\0WAVEfmt ", null)] // sound in the same container
    [InlineData("RIFF\u0010\0\0\0WEB", null)]
    [InlineData("\0\0\0\u0018ftypheic", null)]
    [InlineData("%PDF-1.7", null)]
    [InlineData("GIF89a......", null)]
    [InlineData("\u00FF\u00D8", null)]
    [InlineData("", null)]
    public void The_first_bytes_decide(string start, string? type) =>
        Assert.Equal(type, PickedImage.TypeOf(Encoding.Latin1.GetBytes(start)));

    [Theory]
    [InlineData("image/png", true)]
    [InlineData("IMAGE/JPEG", true)]
    [InlineData("image", false)]
    [InlineData("image/heic", false)]
    [InlineData("", false)]
    public void The_type_the_browser_names_must_be_one_of_the_three(string type, bool accepted) =>
        Assert.Equal(accepted, PickedImage.IsAcceptedType(type));
}
