using EnglishLearningApp.Domain.Enums;
using Xunit;

namespace EnglishLearningApp.Domain.Tests;

public class ExerciseTypeTests
{
    [Fact]
    public void ExerciseType_HasNineTypes()
    {
        var values = Enum.GetValues<ExerciseType>();

        Assert.Equal(9, values.Length);
    }
}
