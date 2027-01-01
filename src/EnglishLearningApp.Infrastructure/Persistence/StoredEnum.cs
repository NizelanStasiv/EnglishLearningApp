namespace EnglishLearningApp.Infrastructure.Persistence;

internal static class StoredEnum
{
    public static bool TryParse<TEnum>(string text, out TEnum value) where TEnum : struct, Enum =>
        // TryParse also accepts numbers and spaces, so the text must be exactly the name of a value.
        Enum.TryParse(text, out value) && Enum.IsDefined(value) && value.ToString() == text;
}
