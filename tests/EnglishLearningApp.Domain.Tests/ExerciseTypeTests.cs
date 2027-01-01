using EnglishLearningApp.Domain.Enums;
using Xunit;

namespace EnglishLearningApp.Domain.Tests;

public class ExerciseTypeTests
{
    [Fact]
    public void ExerciseType_HasEightTypes()
    {
        var values = Enum.GetValues<ExerciseType>();

        Assert.Equal(8, values.Length);
    }
}
