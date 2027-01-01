using Chromatics.Enums;
using Chromatics.Views.Dialogs;

namespace Chromatics.Tests.ViewModels;

public class GameVersionNoticeTests
{
    [Fact]
    public void OnlyChineseAndKorean_HaveTheirOwnGameVersion() =>
        Assert.Equal([Language.Korean, Language.Chinese], Enum.GetValues<Language>().Where(GameVersionNotice.IsNeeded));
}
