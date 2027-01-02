using Chromatics.Core;

namespace Chromatics.Tests.Core;

public class RuntimePrerequisiteCheckTests
{
    // A PC that never had the runtime has no value there.
    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    [InlineData(null, false)]
    public void TheVisualCppRuntime_IsReadFromTheRegistry(object? value, bool isInstalled) =>
        Assert.Equal(isInstalled, RuntimePrerequisiteCheck.IsInstalled(value));
}
