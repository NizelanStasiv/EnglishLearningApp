using EnglishLearningApp.Domain.Enums;
using Xunit;

namespace EnglishLearningApp.Domain.Tests;

public class DifficultyLevelTests
{
    [Fact]
    public void DifficultyLevel_HasSixLevels()
    {
        var values = Enum.GetValues<DifficultyLevel>();

        Assert.Equal(6, values.Length);
    }

    [Theory]
    [InlineData(DifficultyLevel.A1)]
    [InlineData(DifficultyLevel.A2)]
    [InlineData(DifficultyLevel.B1)]
    [InlineData(DifficultyLevel.B2)]
    [InlineData(DifficultyLevel.C1)]
    [InlineData(DifficultyLevel.C2)]
    public void DifficultyLevel_ContainsExpectedValue(DifficultyLevel level)
    {
        Assert.True(Enum.IsDefined(level));
    }
}
