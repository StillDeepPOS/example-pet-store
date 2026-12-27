using StillDeep.Examples.PetStore.Screen;

namespace StillDeep.Examples.PetStore.Tests;

public sealed class LinkNoticesTests
{
    [Theory]
    [InlineData("offline_selling_closed", true)]
    [InlineData("offline_copy_late", true)]
    [InlineData("link_uncertain", true)]
    [InlineData("scan_not_found", false)]
    [InlineData("", false)]
    public void Only_the_notices_about_the_server_link_go_when_it_answers_again(string code, bool goes)
    {
        Assert.Equal(goes, LinkNotices.GoesWhenTheServerAnswers(code));
    }
}
